using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.AiPolicies;

internal sealed partial class CreditRound
{
    private static readonly StageDefinition Stage = StageDefinition.CreateDefault();

    private static bool Ordinary(ProjectileState p) =>
        p.OwnerFighterId == p.DefinitionOwner && p.ReflectionCount == 0 && !p.IsHelperReturn &&
        !p.Reversed && !p.HasContact && p.SpawnFacing == null && p.RemainingClashHits == null &&
        p.EntityHitstopRemainingFrames == 0;

    private static bool Same(ProjectileState p, Shot shot) => Ordinary(p) &&
        p.OwnerFighterId == shot.Origin.Move.Seat && p.TypeId == shot.Type &&
        p.SourceMoveId == shot.Origin.Move.Id;

    private void RetireAndBind(BattleState before, BattleStepResult step)
    {
        var after = step.State;
        var prior = before.Projectiles.ToDictionary(p => p.ProjectileId);
        var live = after.Projectiles.ToDictionary(p => p.ProjectileId);
        var retired = new HashSet<int>();
        foreach (var e in step.Events)
        {
            if (e.Type == BattleEventType.ProjectileClash)
            {
                var anchors = step.EventAnchors.Where(a => a.EventId == e.EventId).ToArray();
                if (anchors.Length != 1 || anchors[0].ProjectileId is not int a ||
                    anchors[0].OtherProjectileId is not int b || a == b ||
                    !prior.TryGetValue(a, out var p) || !prior.TryGetValue(b, out var q))
                {
                    Flag("missingClashPair");
                    _shots.Clear();
                    continue;
                }
                retired.Add(a);
                retired.Add(b);
                // Turns precede clashes. Old owners alone cannot prove opposing ownership
                // and a vanished entity has no committed post-turn snapshot.
                if (_reflections && step.Events.Any(turn => turn.Type == BattleEventType.ProjectileReflected &&
                    (turn.ProjectileId == a || turn.ProjectileId == b)))
                {
                    Flag("turnAndClashSameTick");
                    continue;
                }
                if (p.OwnerFighterId == q.OwnerFighterId)
                {
                    Flag("missingClashPair");
                    _shots.Clear();
                    continue;
                }
                if (_reflections && (live.ContainsKey(a) || live.ContainsKey(b))) Flag("clashSurvivor");
                Clashes++;
            }
            if (_reflections && e.Type == BattleEventType.ProjectileReflected &&
                e.ProjectileId is int incoming && prior.ContainsKey(incoming) &&
                _shots.GetValueOrDefault(incoming)?.Verified != null)
                continue; // Validate the event and both snapshots together below.
            if (e.Type is BattleEventType.ProjectileReflected or BattleEventType.ProjectileReversed
                or BattleEventType.ProjectileDestroyed)
            {
                Flag(e.Type.ToString());
                if (e.ProjectileId is int id && prior.ContainsKey(id)) retired.Add(id);
                else _shots.Clear();
            }
        }
        foreach (int id in retired) _shots.Remove(id);
        foreach (var p in prior.Values)
        {
            int id = p.ProjectileId;
            if (retired.Contains(id)) continue;
            if (_reflections && _shots.TryGetValue(id, out var tracked) && tracked.Verified.HasValue)
            {
                if (!ContinueShot(before, step, p, live, tracked))
                {
                    _shots.Remove(id);
                    Flag("unprovenFlight");
                    continue;
                }
            }
            else if (!_shots.TryGetValue(id, out var shot) || !Same(p, shot) ||
                live.TryGetValue(id, out var next) && !Same(next, shot))
            {
                _shots.Remove(id);
                Flag("untrustedEntity");
                continue;
            }
            if (live.ContainsKey(id)) continue;
            // Ordinary v1 shots expire or leave the stage before contact.
            if (p.RemainingLifetime == 1)
            {
                Seats[p.OwnerFighterId].Expired++;
                _shots.Remove(id);
            }
            else if (p.PositionX + p.VelocityX < Stage.MinX || p.PositionX + p.VelocityX > Stage.MaxX ||
                p.PositionY + p.VelocityY < FixedPoint.Zero)
            {
                Seats[p.OwnerFighterId].OutOfBounds++;
                _shots.Remove(id);
            }
        }

        int births = 0;
        foreach (var p in live.Values.Where(p => !prior.ContainsKey(p.ProjectileId)))
        {
            int id = p.ProjectileId;
            int seat = p.OwnerFighterId;
            Seats[seat].Births++;
            births++;
            if (prior.Values.Any(old => old.OwnerFighterId == seat && !live.ContainsKey(old.ProjectileId)))
                Replacements++;
            if (_reflections && p.IsHelperReturn)
            {
                if (!BindReturn(before, after, p)) Flag("unprovenHelperBirth");
                continue;
            }
            var fighter = after.Fighter(seat);
            var origin = new MoveKey(seat, fighter.MoveStartedFrame, p.SourceMoveId);
            // An attempted launch can set the mask even if MaxAlive prevented it.
            var def = _roster.Fighter(seat).FindMoveById(p.SourceMoveId);
            bool tracked = _reflections && TrackableShot(p, fighter, def);
            if (id < before.NextProjectileId || id >= after.NextProjectileId || (!Ordinary(p) && !tracked) ||
                def?.Projectiles.Count != 1 || def.Projectiles[0].Timeline != null ||
                def.Projectiles[0].ProjectileTypeId != p.TypeId ||
                def.Projectiles[0].LifetimeFrames != p.RemainingLifetime ||
                fighter.MoveId != p.SourceMoveId || fighter.ProjectileSpawnMask != 1 ||
                !_moves.TryGetValue(origin, out var started))
            {
                Flag("unprovenBirth");
                continue;
            }
            _shots.Add(id, new(started, p.TypeId, before.Frame, tracked ? p : null));
            Seats[seat].BoundBirths++;
        }
        if (after.NextProjectileId - before.NextProjectileId != births) Flag("invisibleBirth");
        if (step.Events.Any(e => e.Type == BattleEventType.RoundEnded))
            foreach (var p in live.Values) Seats[p.OwnerFighterId].LiveAtEnd++;
    }

    private Origin? Projectile(BattleStepResult step, BattleEvent hit)
    {
        bool guarded = hit.Type == BattleEventType.ProjectileBlocked;
        // One projectile contact per target for ordinary v1 shots. Never pair by
        // list order. Event.MoveId is the type, box.MoveId is the source move.
        var boxes = step.ContactBoxes.Where(b => b.ProjectileId != null &&
            b.AttackerSeat == hit.SourceFighterId && b.Blocked == guarded).ToArray();
        if (boxes.Length != 1 || boxes[0].ProjectileId is not int id ||
            step.ContactBoxes.Count(b => b.ProjectileId == id) != 1 ||
            boxes[0].SourceObjectId != null || hit.ProjectileId is int explicitId && explicitId != id ||
            !_shots.TryGetValue(id, out var shot) || shot.Born >= hit.Frame ||
            step.State.Projectiles.Any(p => p.ProjectileId == id) != _priority ||
            shot.Consumed != null || (shot.LastReflect ?? shot.Origin).Move.Seat != hit.SourceFighterId || shot.Type != hit.MoveId ||
            shot.Origin.Move.Id != boxes[0].MoveId ||
            shot.Verified is { } incoming && !ContactFits(incoming, boxes[0]))
        {
            Flag("unprovenProjectileContact");
            return null;
        }
        _shots.Remove(id);
        if (shot.LastReflect is not { } reflector) return shot.Origin;
        if (!guarded && hit.Amount > 0)
            _returns.Add(new(id, shot.Origin.Move, reflector.Move, shot.Verified!.Value.ReflectionCount, hit.Amount));
        return reflector;
    }
}
