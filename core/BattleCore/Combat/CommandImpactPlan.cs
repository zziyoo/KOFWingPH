using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// One reviewed, grounded human exchange, not an importer or selectable move.
// Admission, arithmetic and queueing never read a native capture.
internal sealed partial class CommandImpactPlan
{
    private sealed record Operands(int SchemaVersion, string ShotSha256, string CommonSha256, int State,
        int ActorLife, int PeerLife, int PowerCap, int PassiveGain, int JabBase, int[] JabBox, int JabMeterGain,
        int JabMeterGiven, int JabHitTime, int JabPause, int JabReaction, int JabSlideTime, int JabVelocity,
        int StandFrictionPct, int LateSlidePct, int DamageBase, int HitDivisor, int GuardDivisor, int MeterGain,
        int MeterGiven, int HitPause, int GuardPause, int HitTime, int GuardHitTime, int HitReaction, int GuardReaction,
        int HitSpark, int GuardSpark, int SparkX, int SparkY, int[] HitSound, int[] GuardSound, bool RemoveOnContact,
        int HitAnim, int[] HitAnimTicks, bool DependencyClosed, bool FinalLinked);

    internal string Program { get; }

    internal CommandImpactPlan(byte[] json, byte[] launch, CommandBranch? branch)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var tree = JsonNode.Parse(json) as JsonObject ?? throw new JsonException();
        var op = tree.Deserialize<Operands>(options) ?? throw new JsonException();
        var normalized = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(launch).Replace("\r\n", "\n"));
        if (!JsonNode.DeepEquals(tree, JsonSerializer.SerializeToNode(op, options)) ||
            !string.Equals(op.ShotSha256, Convert.ToHexString(SHA256.HashData(normalized)), StringComparison.OrdinalIgnoreCase) ||
            op is not { SchemaVersion: 1, State: 1100, ActorLife: 1000, PeerLife: 1200, PowerCap: 3000,
                PassiveGain: 2, JabBase: 78, JabBox: [36,-86,99,-55], JabMeterGain: 59, JabMeterGiven: 15,
                JabHitTime: 9, JabPause: 11, JabReaction: 5010, JabSlideTime: 9, JabVelocity: 5,
                StandFrictionPct: 85, LateSlidePct: 60, DamageBase: 112, HitDivisor: 100, GuardDivisor: 1000,
                MeterGain: 100, MeterGiven: 15, HitPause: 12, GuardPause: 10, HitTime: 20, GuardHitTime: 17,
                HitReaction: 5012, GuardReaction: 150, HitSpark: 8003, GuardSpark: 8052, SparkX: 15, SparkY: -20,
                HitSound: [5,1], GuardSound: [6,1], RemoveOnContact: true, HitAnim: 8111,
                HitAnimTicks: [1,2,2,3,3,7,10], DependencyClosed: false, FinalLinked: false,
                CommonSha256: "d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0" })
            throw new ArgumentException("Unreviewed launch, hit expression, receiver or common.");
        if (branch.HasValue && !Enum.IsDefined(branch.Value)) throw new ArgumentException("Unknown contact branch.");
        Branch = branch;
        Program = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(op, options)));
        if (branch.HasValue) Program += "/" + branch.Value;
    }

    internal void Bind(FighterDefinition fighter, int palette)
    {
        if (palette != 1 || (Branch == CommandBranch.Near
            ? fighter.Moves is not [{ StartupFrames: 3, ActiveFrames: 1, RecoveryFrames: 11 }]
            : fighter.Moves is not [{ StartupFrames: 6, ActiveFrames: 1, RecoveryFrames: 13 }]) ||
            fighter.Moves is not [{
                Attacks: [{ Damage: 78, HitstopFrames: 10 }] }])
            throw new NotSupportedException("Unproved opponent or ordinary strike.");
    }

    internal void RequireRound(BattleState state, int seat)
    {
        if (Branch is {} branch) { RequireBranch(state, seat, branch); return; }
        if (state.Round.IsFinished || state.SuperPause != default || state.ScriptedPause != default ||
            state.Frame > CommandImpactState.Opening + 61)
            throw new NotSupportedException("Outside first settlement or frozen human duel.");
        if (state.Frame == 0 && (state.Fighter(0) != FighterState.Create(0, seat == 0 ? 1000 : 1200, -60, Facing.Right) ||
            state.Fighter(1) != FighterState.Create(1, seat == 1 ? 1000 : 1200, 20, Facing.Left)))
            throw new NotSupportedException("Only the reviewed neutral spacing and fresh meters are linked.");
    }

    internal static int Passive(int frame, bool stopped) =>
        frame >= CommandImpactState.Opening && !stopped && (frame + 2) % 2 == 1 ? 2 : 0;

    internal CommandImpactState Begin(BattleState state, FrameInput input, int seat, int phase)
    {
        // Bound the command alphabet and times. The gate never selects a move,
        // creates contact, assigns a command cell or advances a random cursor.
        int t = state.Frame - CommandImpactState.Opening;
        var forward = seat == 0 ? InputBits.Right : InputBits.Left;
        var expected = t switch {
            8 or 18 => InputBits.LightPunch, 15 => InputBits.Down,
            16 => InputBits.Down | forward, 17 => forward, _ => InputBits.None
        };
        if (input.ForPlayer(seat) != expected) throw new NotSupportedException("Unproved human motion.");
        if (Branch is {} branch) return BeginBranch(state, input, seat, phase, branch);
        if (input.ForPlayer(1-seat) != (t == 15 ? InputBits.HeavyKick : 0))
            throw new NotSupportedException("Unproved AI edge, guard, jump or command continuation.");
        var owner = state.Fighter(seat);
        var prior = owner.RootReversal?.SourceCommands?.Impact;
        var random = CommandImpactRandom.Begin(state, input, seat, phase, prior?.Random,
            prior?.Reaction is { Pending: true, Shot: true });
        return new(random, Passive(state.Frame, owner.HitstopRemainingFrames > 0),
            prior?.Payload, prior?.Reaction, prior?.Receipt);
    }

    // Zero v52, no previous target multiplier, unit attack and defence.
    // Both integer divisions happen before the final unit float scaling.
    internal static CommandPayload Latch(int ratio) => new(ratio, 112 * ratio / 100, 112 * ratio / 1000, 100, 15, 12, 10);
    internal static CommandReaction Jab(int frame, int ratio) => new(frame, false, 78 * ratio / 100, 59, 15, 11, 9 + 1, true, default);
    internal static CommandReaction Shot(int frame, CommandPayload p) => new(frame, true, p.Hit, p.Get, p.Give, p.Shake, 20 + 1, true, default);
}
