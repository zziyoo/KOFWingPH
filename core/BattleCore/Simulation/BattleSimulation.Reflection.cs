using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    // The pinned return uses the same base in both counter states. Verify the
    // amount without discarding the independent legacy counter latch.
    private int MeasuredReturnPayload(int seat, StrikeSequenceProfile linked)
    {
        var rule = ReturnDefinition(seat, linked.MoveId).Timeline!.HitSpans[0].DynamicDamage!;
        if (rule.NormalBase != rule.CounterBase || rule.UseVariance || rule.UseContactDivisor)
            throw new InvalidOperationException("Unverified return expression.");
        return checked((int)_roster.Fighter(seat).DamageRules!.EvaluatePayload(rule, default));
    }

    private ProjectileDefinition ReturnDefinition(int seat, string moveId)
    {
        var move = _roster.Fighter(seat).FindMoveById(moveId);
        if (move?.Projectiles.Count != 1 || move.Projectiles[0].ReflectionHelper is null)
            throw new InvalidOperationException("Missing reflection helper definition.");
        return move.Projectiles[0];
    }

    // The helper has zero pause movement budget, independent of the parent's allowance.
    // Scripted world freezes already bypass the projectile phase altogether.
    private void StepReflectionHelpers(BattleState before, FighterState[] fighters,
        List<ProjectileState> alive, List<ProjectileDefinition> definitions, bool[] destroyed,
        HashSet<int> frozen, List<ProjectileEvent> events)
    {
        if (before.SuperPause.IsActive)
            return;

        for (int seat = 0; seat < fighters.Length; seat++)
        {
            var parent = before.Fighter(seat);
            if (parent.ReflectionHelper is not { } helper)
                continue;
            var profile = ReturnDefinition(seat, helper.SourceMoveId).ReflectionHelper!;
            ReflectionHelperState? next;
            if (helper.Returning)
            {
                next = helper.Time == profile.ReturnFrames ? null : helper with { Time = helper.Time + 1 };
            }
            else if (helper.Time >= profile.ListeningFrames || parent.MoveId != helper.SourceMoveId ||
                parent.MoveStartedFrame != helper.MoveStartedFrame)
                next = null;
            else
            {
                next = helper with { Time = helper.Time + 1 };
                var box = profile.SensorAt(helper.Time);
                bool right = helper.Facing == Facing.Right;
                var sensor = new FixedRect(helper.X + (right ? box.MinX : -box.MaxX),
                    helper.X + (right ? box.MaxX : -box.MinX), helper.Y + box.MinY, helper.Y + box.MaxY);
                int selected = -1;
                for (int i = 0; i < alive.Count; i++)
                {
                    var p = alive[i];
                    var def = definitions[i];
                    // Only a fresh, explicitly reflectable horizontal projectile. Timelines can
                    // represent Helper HitDefs and are never evidence of an incoming projectile.
                    if (destroyed[i] || frozen.Contains(p.ProjectileId) || p.OwnerFighterId == seat ||
                        p.ReflectionCount != 0 || p.DefinitionOwnerFighterId.HasValue ||
                        p.RemainingClashHits.HasValue || def.Timeline is not null ||
                        def.Interaction is not { Reflectable: true, DestructibleByStrikes: false, ClashHits: 1, Priority: 0 } ||
                        p.VelocityY != FixedPoint.Zero || p.VelocityX == FixedPoint.Zero ||
                        p.SpawnFacing != (right ? Facing.Left : Facing.Right) ||
                        p.VelocityX != (right ? -def.SpeedX : def.SpeedX) ||
                        !InteractionBoxes(p, def, reflect: true).Intersects(sensor, touch: false))
                        continue;
                    if (selected < 0 || p.ProjectileId < alive[selected].ProjectileId)
                        selected = i;
                }
                if (selected >= 0)
                {
                    var incoming = alive[selected];
                    destroyed[selected] = true;
                    next = helper with { ConsumedProjectileId = incoming.ProjectileId, Time = 0 };
                    events.Add(new ProjectileEvent(BattleEventType.ProjectileReflected, seat,
                        incoming.OwnerFighterId, incoming.TypeId, 0, ProjectileId: incoming.ProjectileId));
                }
            }
            fighters[seat] = fighters[seat] with { ReflectionHelper = next };
        }
    }

    private void SpawnReturn(FighterState owner, ReflectionHelperState helper,
        List<ProjectileState> survivors, ref int nextId)
    {
        var definition = ReturnDefinition(owner.Id, helper.SourceMoveId);
        if (CountAlive(survivors, owner.Id, definition.ProjectileTypeId) >= definition.MaxAlive)
            return;
        var span = definition.Timeline!.HitSpans[0];
        long? payload = span.DynamicDamage is { } rule
            ? _roster.Fighter(owner.Id).DamageRules!.EvaluatePayload(rule, owner.DamageScript)
            : null;
        var sign = helper.Facing == Facing.Right ? FixedPoint.One : -FixedPoint.One;
        var vx = sign * definition.SpeedX;
        int id = nextId;
        nextId = checked(id + 1);
        survivors.Add(new ProjectileState(id, owner.Id, definition.ProjectileTypeId, helper.SourceMoveId,
            helper.X + sign * definition.Hit.OffsetForward + vx, helper.Y + definition.Hit.OffsetUp,
            vx, FixedPoint.Zero, definition.LifetimeFrames, helper.Facing,
            DynamicDamagePayload: payload, DynamicCounterHit: payload.HasValue && owner.DamageScript.CounterAge > 0,
            DefinitionOwnerFighterId: owner.Id, ReflectionCount: 1) { IsHelperReturn = true });
    }

    private void SettleReturnHits(FighterState[] fighters)
    {
        for (int target = 0; target < fighters.Length; target++)
        {
            var defender = fighters[target];
            if (defender.PendingReturn is not { } pending)
                continue;
            var hit = ReturnDefinition(pending.Owner, pending.MoveId).Timeline!.HitSpans[0].Hit;
            fighters[pending.Owner] = GrantPower(fighters[pending.Owner], hit.GetPowerHit);
            fighters[target] = GrantPower(defender with
            {
                Health = Math.Max(0, defender.Health - pending.Damage),
                PendingReturn = null,
            }, hit.GivePowerHit);
        }
    }
}
