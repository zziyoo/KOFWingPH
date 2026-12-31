using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed partial class BattleSimulation
{
    // Validate while the original owner and responder definitions are both available,
    // before any early-out for pause, contact or expiration.
    private void ValidateProjectilePolicy(ProjectileState entity, ProjectileDefinition definition)
    {
        if (entity.RemainingLifetime > definition.LifetimeFrames)
            throw new InvalidOperationException("Projectile lifetime exceeds its definition.");
        if (_hasReflection || entity.IsHelperReturn) return; // Separate, closed sensor protocol (v43).
        if (entity.SpawnFacing.HasValue && !definition.NeedsFlightFacing)
            throw new InvalidOperationException($"实体 {entity.ProjectileId} 携带未声明的飞行朝向。");
        if (definition.Timeline is null && (entity.HasContact || entity.Reversed || entity.DynamicDamagePayload.HasValue))
            throw new InvalidOperationException("An ordinary shot cannot carry a timeline's spent state or damage script.");
        var policy = definition.Interaction;
        if (entity.RemainingClashHits is { } hits && (policy is not { ClashesWithProjectiles: true } || hits > policy.ClashHits) ||
            entity.ReflectionCount > 0 && (policy?.Reflectable != true || entity.ReflectionCount > policy.MaxReflections))
            throw new InvalidOperationException("Clash budget or transfer count disagrees with the projectile definition.");
        if (entity.ReflectedBy is { } receipt)
        {
            var responder = _roster.Fighter(entity.OwnerFighterId).FindMoveById(receipt.MoveId);
            var window = responder?.Reversals.FirstOrDefault(r => r.FirstFrame == receipt.FirstFrame);
            if (window?.ProjectileResponse != ProjectileResponse.Reflect ||
                window.ReflectionDamageUnits != entity.ReflectionDamageUnits ||
                window.ReflectionFixedDamage != entity.ReflectionFixedDamage ||
                entity.ReflectionCount > definition.LifetimeFrames - entity.RemainingLifetime + 1 ||
                entity.SpawnFacing != ReturnFacing(window, receipt.IncomingFacing, receipt.ResponderFacing))
                throw new InvalidOperationException("Restored projectile disagrees with the last reflection window.");
        }
        else if (entity.ReflectionDamageUnits.HasValue && !_roster.Fighter(entity.OwnerFighterId).Moves
            .Any(m => m.Reversals.Any(r => r.ReflectionDamageUnits == entity.ReflectionDamageUnits)))
            throw new InvalidOperationException("No matching reflector for the captured projectile multiplier.");
        if (entity.IsUnscaledEntitySample &&
            (definition.Timeline is not { LatchesDynamicDamageAtSpawn: false } || ActiveSpan(entity, definition)?.DynamicDamage is null))
            throw new InvalidOperationException("Unscaled reflection sample requires an active dynamic entity HitDef.");
    }

    private static Facing ReturnFacing(MoveReversal window, Facing incoming, Facing responder) =>
        window.ReflectionDirection == ProjectileReflectionDirection.ResponderFacing ? responder
            : incoming == Facing.Left ? Facing.Right : Facing.Left;

    private ProjectileState ReflectProjectile(BattleState before, ProjectileState entity,
        ProjectileDefinition definition, FighterState actor, MoveReversal response)
    {
        long? payload = entity.DynamicDamagePayload;
        bool counter = entity.DynamicCounterHit;
        bool unscaled = entity.IsUnscaledEntitySample;
        int origin = entity.DefinitionOwner;
        if (payload is null && ActiveSpan(entity, definition)?.DynamicDamage is { } dynamic)
        {
            var rules = _roster.Fighter(origin).DamageRules!;
            var script = before.Fighter(origin).DamageScript;
            // HitDef floors after both source factors. Keep spawn latches and historical
            // already-scaled payloads intact. A non-positive native sample pays zero.
            unscaled = !definition.Timeline!.LatchesDynamicDamageAtSpawn &&
                (rules.BaseScale.Denominator != 1 || rules.AttackMultiplier.Denominator != 1);
            payload = unscaled ? Math.Max(0, DynamicDamageRules.SampleEntity(dynamic, script))
                : Math.Max(0, rules.EvaluatePayload(dynamic, script));
            counter = script.CounterAge > 0;
        }

        Facing incoming = FlightFacing(entity);
        Facing direction = ReturnFacing(response, incoming, actor.Facing);
        FixedPoint speed = entity.VelocityX < FixedPoint.Zero ? -entity.VelocityX : entity.VelocityX;
        // Each transfer replaces the previous reward. No compounding, new identity,
        // lifetime reset or reassignment of the original move/animation definition.
        return entity with
        {
            OwnerFighterId = actor.Id,
            DefinitionOwnerFighterId = origin,
            VelocityX = direction == Facing.Right ? speed : -speed,
            SpawnFacing = direction,
            ReflectionCount = checked(entity.ReflectionCount + 1),
            ReflectionDamageUnits = response.ReflectionDamageUnits,
            ReflectionFixedDamage = response.ReflectionFixedDamage,
            ReflectedBy = new ProjectileReflectionSource(actor.MoveId!, response.FirstFrame, actor.Facing, incoming),
            DynamicDamagePayload = payload,
            DynamicCounterHit = counter,
            IsUnscaledEntitySample = unscaled,
            EntityHitstopRemainingFrames = response.TargetHitstop,
        };
    }
}
