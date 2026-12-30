using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

// One row per participating seat for a trade, one for the new owner on
// reflection. IDs are local to the round. Null PointsAfter means cancelled.
public sealed record PriorityFact(int Frame, int EventId, BattleEventType Type, int Seat,
    int ProjectileId, int? OtherProjectileId, int DefinitionSeat, int PreviousOwner,
    int PointsBefore, int? PointsAfter);

internal sealed partial class CreditRound
{
    private readonly bool _priority;
    private readonly List<PriorityFact> _priorityFacts = [];
    internal IReadOnlyList<PriorityFact> PriorityFacts => _priorityFacts;

    internal CreditRound(RecordingProfile profile) : this(profile.Roster, reflections: true) =>
        _priority = profile.UsesPriority;

    private ProjectileDefinition Orb(int seat) =>
        _roster.Fighter(seat).FindMoveById("Cast")!.Projectiles.Single();

    private int Balance(ProjectileState p) => p.RemainingClashHits ?? Orb(p.DefinitionOwner).SourcePriorityPoints!.Value;

    private static FixedRect World(ProjectileState p, FixedRect local)
    {
        bool right = p.SpawnFacing == Facing.Right;
        return new(p.PositionX + (right ? local.MinX : -local.MaxX),
            p.PositionX + (right ? local.MaxX : -local.MinX),
            p.PositionY + local.MinY, p.PositionY + local.MaxY);
    }

    // Only the bound single-span Orb profile. Reconstruct the two possible
    // births in controller order, including a wave absent from BOTH snapshots.
    // The same-ID gate reads incoming owners before turns and expiry.
    private void BindPriorityBirths(BattleState before, BattleState after, Dictionary<int, ProjectileState> active)
    {
        int next = before.NextProjectileId;
        for (int seat = 0; seat < 2; seat++)
        {
            var actor = after.Fighter(seat);
            var prior = before.Fighter(seat);
            if (actor.MoveId != "Cast" || actor.ProjectileSpawnMask != 1 ||
                (prior.MoveStartedFrame == actor.MoveStartedFrame && prior.ProjectileSpawnMask != 0) ||
                before.Projectiles.Any(p => p.OwnerFighterId == seat)) continue;
            var key = new MoveKey(seat, actor.MoveStartedFrame, "Cast");
            if (next >= after.NextProjectileId || prior.MoveId != "Cast" ||
                prior.MoveStartedFrame != actor.MoveStartedFrame || prior.HitstopRemainingFrames != 0 ||
                actor.LogicState != FighterLogicState.Active || !_moves.TryGetValue(key, out var origin))
                throw new InvalidDataException("Unproven Orb controller.");
            var d = Orb(seat);
            var face = actor.Facing == Facing.Right ? FixedPoint.One : -FixedPoint.One;
            var p = new ProjectileState(next, seat, d.ProjectileTypeId, key.Id,
                actor.PositionX + face * (d.Hit.OffsetForward + d.SpeedX),
                actor.PositionY + d.Hit.OffsetUp + d.SpeedY, face * d.SpeedX, d.SpeedY, d.LifetimeFrames, actor.Facing);
            active.Add(next, p);
            _shots.Add(next, new(origin, p.TypeId, before.Frame, p));
            Seats[seat].Births++;
            Seats[seat].BoundBirths++;
            next++;
        }
        if (next != after.NextProjectileId) throw new InvalidDataException("Unbound Orb allocation.");
    }

    // No general timeline inference. Only one trade per tick, constant velocity,
    // no entity freeze and a single active clash box throughout the lifetime.
    private void AuditPriority(BattleState before, BattleStepResult step)
    {
        _priorityFacts.Clear();
        var after = step.State;
        if (before.Projectiles.Count == 0 && after.Projectiles.Count == 0 &&
            before.NextProjectileId == after.NextProjectileId && step.EventAnchors.Count == 0 &&
            !step.Events.Any(e => e.Type is BattleEventType.ProjectileReflected or BattleEventType.ProjectileClash
                or BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked))
            return;
        var live = after.Projectiles.ToDictionary(p => p.ProjectileId);
        var active = new Dictionary<int, ProjectileState>();
        foreach (var p in before.Projectiles)
        {
            int id = p.ProjectileId;
            if (p.HasContact && !_shots.ContainsKey(id)) continue; // Consumed on the preceding tick.
            if (!_shots.TryGetValue(id, out var shot) || shot.Verified != p ||
                before.ScriptedPause.IsActive || before.SuperPause.IsActive || p.EntityHitstopRemainingFrames != 0)
                throw new InvalidDataException("Unbound or paused Orb.");
            if (p.HasContact || p.RemainingLifetime == 1)
            {
                _shots.Remove(id);
                if (!p.HasContact) Seats[p.OwnerFighterId].Expired++;
                continue;
            }
            active.Add(id, p with { PositionX = p.PositionX + p.VelocityX,
                PositionY = p.PositionY + p.VelocityY, RemainingLifetime = p.RemainingLifetime - 1 });
        }
        BindPriorityBirths(before, after, active);

        foreach (var e in step.Events.Where(e => e.Type == BattleEventType.ProjectileReflected))
        {
            if (e.ProjectileId is not int id || !active.TryGetValue(id, out var moved) ||
                id >= before.NextProjectileId || !live.TryGetValue(id, out var turned) ||
                step.EventAnchors.Any(a => a.ProjectileId == id || a.OtherProjectileId == id) ||
                !ContinueShot(before, step, _shots[id].Verified!.Value, live, _shots[id]))
                throw new InvalidDataException("Ambiguous Orb response.");
            active[id] = turned with { HasContact = false };
            _priorityFacts.Add(new(e.Frame, e.EventId, e.Type, turned.OwnerFighterId, id, null,
                turned.DefinitionOwner, moved.OwnerFighterId, Balance(moved), Balance(turned)));
        }
        var trades = step.Events.Where(e => e.Type == BattleEventType.ProjectileClash).ToArray();
        if (trades.Length > 1 || trades.Length != step.EventAnchors.Count)
            throw new InvalidDataException("Unsupported Orb pairing.");
        if (trades.Length == 1) Trade(trades[0], step.EventAnchors[0], active);

        CheckPriorityContacts(step, live);
        // BattleSimulation drops all facing-bearing entities on the terminal
        // snapshot. A missing turn or contact witness still fails above.
        if (after.Round.IsFinished && live.Count == 0 && step.Events.Any(e => e.Type == BattleEventType.RoundEnded))
        {
            foreach (int id in active.Keys) _shots.Remove(id);
            return;
        }
        if (live.Count != active.Count) throw new InvalidDataException("Unexplained Orb count.");
        foreach (var (id, expected) in active)
        {
            if (!live.TryGetValue(id, out var actual) || (actual with { HasContact = false }) != expected ||
                actual.HasContact != step.ContactBoxes.Any(c => c.ProjectileId == id))
                throw new InvalidDataException("Orb state or contact divergence.");
            _shots[id] = _shots[id] with { Verified = actual };
        }
    }

    // Hit/guard events need not carry an entity ID. Use the unique box and
    // the committed contact latch, never list order or the original caster.
    private void CheckPriorityContacts(BattleStepResult step, Dictionary<int, ProjectileState> live)
    {
        var hits = step.Events.Where(e => e.Type is BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked).ToArray();
        if (hits.Length != live.Values.Count(p => p.HasContact) ||
            hits.Length != step.ContactBoxes.Count(c => c.ProjectileId.HasValue))
            throw new InvalidDataException("Unmatched Orb contact.");
        foreach (var hit in hits)
        {
            var boxes = step.ContactBoxes.Where(c => c.ProjectileId.HasValue && c.AttackerSeat == hit.SourceFighterId).ToArray();
            if (boxes.Length != 1 || boxes[0].ProjectileId is not int id ||
                !live.TryGetValue(id, out var p) || p.OwnerFighterId != hit.SourceFighterId ||
                hit.TargetFighterId != 1 - p.OwnerFighterId || hit.MoveId != p.TypeId ||
                hit.ProjectileId is int named && named != id || hit.SourceObjectId != null ||
                boxes[0].SourceObjectId != null || boxes[0].MoveId != p.SourceMoveId ||
                boxes[0].Blocked != (hit.Type == BattleEventType.ProjectileBlocked) ||
                !ContactFits(p, boxes[0]) || step.Events.Any(e => e.Type == BattleEventType.ProjectileReflected &&
                    e.ProjectileId == id && e.EventId >= hit.EventId))
                throw new InvalidDataException("Ambiguous Orb contact.");
        }
    }

    private void Trade(BattleEvent e, EventAnchor anchor, Dictionary<int, ProjectileState> active)
    {
        FixedRect Box(ProjectileState p) => World(p, Orb(p.DefinitionOwner).Timeline!.HitSpans.Single().ClashHitbox!.Value);
        if (anchor.EventId != e.EventId || anchor.SourceObjectId != null || e.Amount != 0 ||
            e.SourceFighterId != 0 || e.TargetFighterId != 1 || e.MoveId != null ||
            anchor.ProjectileId is not int first || anchor.OtherProjectileId is not int second ||
            !active.TryGetValue(first, out var left) || !active.TryGetValue(second, out var right) ||
            left.OwnerFighterId != 0 || right.OwnerFighterId != 1 || !Box(left).IntersectsOrTouches(Box(right)) ||
            anchor.X != (left.PositionX + right.PositionX) / 2 || anchor.Y != (left.PositionY + right.PositionY) / 2)
            throw new InvalidDataException("Unproven Orb pair.");
        Settle(left, right);
        Settle(right, left);
        Clashes++;

        void Settle(ProjectileState p, ProjectileState opponent)
        {
            int points = Balance(p);
            int? remaining = points > Balance(opponent) ? points - 1 : null;
            if (remaining.HasValue) active[p.ProjectileId] = p with { RemainingClashHits = remaining };
            else
            {
                active.Remove(p.ProjectileId);
                _shots.Remove(p.ProjectileId);
            }
            _priorityFacts.Add(new(e.Frame, e.EventId, e.Type, p.OwnerFighterId, p.ProjectileId,
                opponent.ProjectileId, p.DefinitionOwner, p.OwnerFighterId, points, remaining));
        }
    }
}
