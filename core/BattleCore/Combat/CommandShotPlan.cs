using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// A reviewed, human-only launch projection. This is not an installed AttackDefinition.
// The live damage, meter and hit response programs remain outside this domain.
internal sealed class CommandShotPlan
{
    private sealed record Operands(int SchemaVersion, string PrefixSha256, string CounterSha256,
        int State, int Element, int Offset, int[] StartupTicks, int TriggerTime,
        int SoundGroup, int SoundNumber, int SoundChannel, int ProjectileId, int ProjectileAnim,
        int HitAnim, int ProjectileX, int ProjectileY, int VelocityX, int Priority,
        int[] EffectAnchor, int EffectAnim, int EffectX, int EffectY, int EffectPriority, bool OwnPal,
        int[] HitBox, int[][] PeerNeutralBoxes, bool DependencyClosed, bool FinalLinked);

    private readonly Operands _op;
    internal string Program { get; }
    internal int Trigger { get; }

    internal CommandShotPlan(ReadOnlySpan<byte> json, CommandBirthSlice birth)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var tree = JsonNode.Parse(json) as JsonObject ?? throw new JsonException();
        var op = tree.Deserialize<Operands>(options) ?? throw new JsonException();
        if (!JsonNode.DeepEquals(tree, JsonSerializer.SerializeToNode(op, options)) ||
            op.PrefixSha256 != birth.PrefixSha256 || op.State != birth.TargetState ||
            op.CounterSha256 != "f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2" ||
            op is not { SchemaVersion: 1, DependencyClosed: false, FinalLinked: false,
                Element: 7, Offset: 1, StartupTicks: [1, 2, 3, 2, 2, 2, 2],
                SoundGroup: 4, SoundNumber: 5, SoundChannel: -1, ProjectileId: 1100,
                ProjectileAnim: 8110, HitAnim: 8111, ProjectileX: 60, ProjectileY: 1,
                VelocityX: 4, Priority: 10, EffectAnim: 8109, EffectPriority: 5,
                OwnPal: true, EffectAnchor: [0, 3], EffectX: 27, EffectY: 4, HitBox: [-24, -39, -1, -2],
                PeerNeutralBoxes: [[-5, -112, 7, -96], [-12, -96, 16, -39], [-21, -39, 23, 0]] })
            throw new ArgumentException("Unreviewed launch operands, geometry or opponent.");
        Trigger = op.StartupTicks.Take(op.Element - 1).Sum() + op.Offset;
        if (Trigger != op.TriggerTime || Trigger != birth.BodyStopTime)
            throw new ArgumentException("Inconsistent boundary or AIR cursor.");
        _op = op;
        Program = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(op, options)));
    }

    internal RootSoundRequest Sound(int seat) =>
        new(seat, _op.State, 2, _op.SoundGroup, _op.SoundNumber, _op.SoundChannel);

    // Only an external, zero-movetime stop at the launch boundary. The peer
    // controller that issued it is not installed by the archive importer.
    internal void RequireStop(BattleState state, int seat)
    {
        var root = state.Fighter(seat).RootReversal!;
        var cmd = root.SourceCommands ?? throw new ArgumentException("Stop requires the source command domain.");
        var pause = state.ScriptedPause;
        var super = state.SuperPause;
        var expected = 7 - (cmd.LaunchHold?.Spent ?? 0);
        if (root.Number != _op.State || root.Time != Trigger || cmd.Launch != null ||
            expected <= 0 || cmd.CommandRemaining != 0 || cmd.Parent(seat) != 0 ||
            state.Fighters.Any(f => f.Health == 0 || f.HitstopRemainingFrames != 0 || f.IsInMove || f.IsAirborne) ||
            (super.IsActive
                ? cmd.LaunchHold is { Super: false } || pause != default || super.Initiator != 1-seat ||
                  super.RemainingFrames != expected || super.EndCommandBufferFrames != 2
                : cmd.LaunchHold is { Super: true } || super != default || !pause.IsActive ||
                  pause.ForSeat(seat) != 0 || pause.ForSeat(1-seat) != expected))
            throw new NotSupportedException("Unproved stop, issuer or launch phase.");
    }

    internal LaunchProjectile Projectile(RootReversalState root, FighterState actor, int frame)
    {
        if (root.Pending || root.Number != _op.State || root.Animation != _op.State ||
            root.CodeOwner != root.Seat || root.AnimationOwner != root.Seat ||
            root.SourceCommands is not { Launch: null } || root.Contact.MoveContact != 0 ||
            actor.Id != root.Seat || actor.IsAirborne || actor.PositionY != 0 || actor.Health == 0)
            throw new NotSupportedException("Unproved projectile source or competing launch.");
        return new(root.Seat, frame, actor.Facing, _op.ProjectileId, _op.ProjectileAnim,
            actor.PositionX + (int)actor.Facing * _op.ProjectileX, _op.ProjectileY, _op.Priority, 1);
    }

    internal CommandLaunchState WithEffect(LaunchProjectile projectile, FighterState actor) =>
        new(projectile, new(actor.Id, 0, _op.EffectAnim, actor.PositionX + _op.EffectAnchor[0],
            _op.EffectAnchor[1], (int)actor.Facing * _op.EffectX, _op.EffectY, _op.EffectPriority, _op.OwnPal), 0, null);

    // Already in world units. Both AIR sets have unit scale, no pivot or flip.
    // The zero-angle native test includes edge contact.
    internal bool Overlaps(LaunchProjectile p, FighterState peer)
        => Intersects(_op.HitBox, p.X, p.Y, p.Facing, peer);

    // The authored melee detector still has to award the hit. Require the
    // checked native jab against the same neutral target independently.
    internal bool JabOverlaps(FighterState actor, FighterState peer)
        => Intersects([36, -86, 99, -55], actor.PositionX, 0, actor.Facing, peer);

    private static readonly int[][] TrainingBoxes = [[-13, -85, 13, 0]];
    private static readonly int[][] GuardBoxes = [[-4, -106, 8, -92], [-21, -93, 24, 0]];

    internal bool JabOverlaps(FighterState actor, FighterState peer, CommandBranch? branch)
        => branch == null ? JabOverlaps(actor, peer) :
            Intersects(branch == CommandBranch.Near ? [28, -108, 59, -61] : [36, -86, 99, -55],
                actor.PositionX, 0, actor.Facing, peer, branch == CommandBranch.Training ? TrainingBoxes : null);

    internal bool BranchOverlap(LaunchProjectile p, FighterState peer, CommandBranch branch, bool guarding)
        => Intersects(_op.HitBox, p.X, p.Y, p.Facing, peer,
            guarding ? GuardBoxes : branch == CommandBranch.Training ? TrainingBoxes : null);

    private bool Intersects(ReadOnlySpan<int> box, FixedPoint x, int y, Facing facing, FighterState peer,
        int[][]? boxes = null)
    {
        var left = x + (facing == Facing.Right ? box[0] : -box[2]);
        var right = x + (facing == Facing.Right ? box[2] : -box[0]);
        foreach (var hurt in boxes ?? _op.PeerNeutralBoxes)
        {
            var x1 = peer.PositionX + (peer.Facing == Facing.Right ? hurt[0] : -hurt[2]);
            var x2 = peer.PositionX + (peer.Facing == Facing.Right ? hurt[2] : -hurt[0]);
            if (right >= x1 && left <= x2 && box[1] + y <= hurt[3] && box[3] + y >= hurt[1])
                return true;
        }
        return false;
    }

    internal void RequireHistory(CommandLaunchState state, FighterState peer)
    {
        // A restore must not skip the first overlap by moving on before checking
        // the stored position. Only the admitted stationary neutral may be used.
        var p = state.Projectile;
        int checkedAge = state.Age;
        if (p.RemainingHits == 0)
        {
            if (!Overlaps(p, peer)) throw new ArgumentException("Spent projectile without contact.");
            p = p with { X = p.X - (int)p.Facing * _op.VelocityX };
            checkedAge = CommandLaunchState.Limit;
        }
        for (int i = 0; i < checkedAge; ++i)
        {
            if (Overlaps(p, peer)) throw new ArgumentException("Launch checkpoint already intersected the opponent.");
            p = p with { X = p.X - (int)p.Facing * _op.VelocityX };
        }
    }

    internal CommandLaunchState Advance(CommandLaunchState state, FighterState actor,
        FighterState peer, out CommandLaunchCheck check)
    {
        var p = state.Projectile;
        if (peer.LogicState != FighterLogicState.Standing || peer.IsInMove || peer.IsAirborne ||
            peer.PositionY != 0 || peer.Health == 0 || peer.HitstopRemainingFrames != 0 ||
            state.CheckedPeerX is {} lastX && lastX != peer.PositionX ||
            actor.Facing != p.Facing || actor.IsAirborne || actor.PositionY != 0 ||
            actor.PositionX != state.Effect.X ||
            peer.Facing == p.Facing || (peer.PositionX - actor.PositionX) * (int)p.Facing <= 0)
            throw new NotSupportedException("Only the measured standing geometry is available.");
        // Update precedes the first eligible collision, even on the birth tick.
        p = p with { X = p.X + (int)p.Facing * _op.VelocityX };
        check = new(peer.Id, p.X, Overlaps(p, peer));
        if (check.Overlap && actor.RootReversal?.SourceCommands?.Impact != null &&
            state.Age == CommandLaunchState.Limit)
            return state with { Projectile = p with { RemainingHits = 0 }, Age = state.Age + 1 };
        if (check.Overlap)
            throw new NotSupportedException("Contact requires live damage, meter and the opponent's hit program.");
        if (state.Age >= CommandLaunchState.Limit)
            throw new NotSupportedException("Outside the audited flight window.");
        return state with { Projectile = p, Age = state.Age + 1, CheckedPeerX = peer.PositionX };
    }
}
