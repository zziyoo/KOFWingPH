using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

internal readonly record struct ReturnDebit(int Entity, MoveKey Cast, MoveKey Response, int Turns, int Amount, int? Consumed = null);

internal sealed partial class CreditRound
{
    // Physical provenance only. A return may not be carried into a policy update.
    private readonly List<ReturnDebit> _returns = [];
    internal IReadOnlyList<ReturnDebit> Returns => _returns;
    internal int ConfirmedTurns { get; private set; }

    private static bool TrackableShot(ProjectileState p, FighterState owner, MoveDefinition? move) =>
        p.SpawnFacing == owner.Facing && Ordinary(p with { SpawnFacing = null }) &&
        p.DefinitionOwnerFighterId == null && p.DynamicDamagePayload == null &&
        p.ReflectionDamageUnits == null && move?.Projectiles.Count == 1 &&
        move.Projectiles[0] is { Timeline: null, ReflectionHelper: null,
            Interaction: { Reflectable: true, ClashHits: 1 } };

    private bool ContactFits(ProjectileState incoming, AttackContactBox contact)
    {
        var definition = _roster.Fighter(incoming.DefinitionOwner).FindMoveById(incoming.SourceMoveId)!.Projectiles[0];
        // Single-contact timelines keep the consumed entity in this tick's
        // snapshot. Its committed position already includes movement.
        if (_priority)
            return incoming.HasContact &&
                BattleSimulation.ProjectileHitboxForDisplay(incoming with { HasContact = false }, definition) == contact.Box;
        var moved = incoming with
        {
            PositionX = incoming.PositionX + incoming.VelocityX,
            PositionY = incoming.PositionY + incoming.VelocityY,
            RemainingLifetime = incoming.RemainingLifetime - 1
        };
        return BattleSimulation.ProjectileHitboxForDisplay(moved, definition) == contact.Box;
    }

    private bool ContinueShot(BattleState before, BattleStepResult step, ProjectileState p,
        Dictionary<int, ProjectileState> live, Shot shot)
    {
        if (shot.Verified != p) return false;
        var turns = step.Events.Where(e => e.Type == BattleEventType.ProjectileReflected &&
            e.ProjectileId == p.ProjectileId).ToArray();
        if (!live.TryGetValue(p.ProjectileId, out var after))
            return turns.Length == 0 || turns.Length == 1 && QueueReturn(before, step, p, shot, turns[0]);
        var moved = p with
        {
            PositionX = p.PositionX + p.VelocityX, PositionY = p.PositionY + p.VelocityY,
            RemainingLifetime = p.RemainingLifetime - 1
        };
        if (turns.Length == 0)
        {
            if (moved != after) return false;
            _shots[p.ProjectileId] = shot with { Verified = after };
            return true;
        }

        int seat = 1 - p.OwnerFighterId;
        var actor = step.State.Fighter(seat);
        if (p.IsHelperReturn || turns.Length != 1 || turns[0].SourceFighterId != seat || turns[0].TargetFighterId != p.OwnerFighterId ||
            turns[0].MoveId != p.TypeId || turns[0].Amount != 0 || turns[0].SourceObjectId != null ||
            !actor.IsInMove || actor.MoveId == null || actor.ReflectionHelper != null ||
            before.Fighter(seat).MoveStartedFrame != actor.MoveStartedFrame ||
            before.Fighter(seat).MoveId != actor.MoveId || before.Fighter(seat).HitstopRemainingFrames > 0 ||
            !_moves.TryGetValue(new(seat, actor.MoveStartedFrame, actor.MoveId), out var response) ||
            response.Button == null || shot.Origin.Button == null) return false;

        var definition = _roster.Fighter(p.DefinitionOwner).FindMoveById(p.SourceMoveId)!.Projectiles[0];
        var policy = definition.Interaction!;
        if (policy.MaxReflections is int limit && p.ReflectionCount >= limit) return false;
        // Recompute contact against the moved incoming box, before its facing is reversed.
        if (policy.ClashHitbox is not { } local) return false;
        bool right = p.SpawnFacing == Facing.Right;
        var world = World(moved, local);
        var candidate = new ProjectileReversalCandidate(p.ProjectileId, world);
        var move = _roster.Fighter(seat).FindMoveById(actor.MoveId)!;
        var matches = move.Reversals.Where(w => w.ProjectileResponse == ProjectileResponse.Reflect &&
            MoveReversalResolver.DetectProjectile(actor, [w], [candidate]) != null).ToArray();
        if (matches.Length != 1 || matches[0].TargetHitstop != 0 || matches[0].SourceHitstop != 0) return false;

        // The public window uses a decimal scale. The checkpoint stores millionths,
        // with the neutral multiplier normalized to null. Never infer HP from this scale.
        decimal factor = matches[0].ReflectionDamageMultiplier;
        var expected = moved with
        {
            OwnerFighterId = seat, DefinitionOwnerFighterId = p.DefinitionOwner,
            SpawnFacing = right ? Facing.Left : Facing.Right, VelocityX = -p.VelocityX,
            ReflectionCount = p.ReflectionCount + 1,
            ReflectionDamageUnits = factor == 1m ? null : checked((int)(factor * 1_000_000m))
        };
        // Priority contact can settle immediately AFTER this response.
        // AuditPriority checks its unique box, event order and owner separately.
        if (_priority && after.HasContact) expected = expected with { HasContact = true };
        if (after != expected) return false;
        ConfirmedTurns++;
        Seats[seat].OwnershipChanges++;
        _shots[p.ProjectileId] = shot with { Verified = after, LastReflect = response };
        return true;
    }
}
