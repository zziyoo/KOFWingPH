using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>World-space guard-entry geometry. Legacy attack.dist has no vertical extent or limit.</summary>
public readonly record struct GuardThreatArea(FixedPoint X, FixedPoint Y, Facing Facing,
    FixedPoint Distance, FixedRect? Box)
{
    internal bool ContainsX(FixedPoint defenderX)
    {
        Int128 distance = (Int128)defenderX.RawValue - X.RawValue;
        if (Facing == Facing.Left) distance = -distance;
        return Box is null && distance > 0 && distance < Distance.RawValue;
    }

    public bool Covers(FighterState defender, FighterDefinition? definition)
    {
        if (Box is not { } box)
            return ContainsX(defender.PositionX);
        if (definition is null)
            return box.Overlaps(FighterBoxes.GetHurtbox(defender));
        foreach (FixedRect hurtbox in FighterBoxes.GetHurtboxes(defender, definition))
            if (box.Overlaps(hurtbox))
                return true;
        return false;
    }
}

/// <summary>The authored automatic guard-entry threat, shared by motion and visual projection.</summary>
public static class GuardThreat
{
    internal static FixedRect? ValidateBox(FixedRect? guardThreatBox, int? guardThreatFrames)
    {
        if (guardThreatBox is not { } box)
            return null;
        if (!guardThreatFrames.HasValue)
            throw new ArgumentException("guardThreatBox requires guardThreatFrames.", nameof(guardThreatBox));
        return GroundHurtboxes.CopyLocalBoxes([box], nameof(guardThreatBox))[0];
    }

    // The original X-only queries cannot test an explicit two-dimensional area.
    public static bool FromMove(FixedPoint defenderX, FighterState attacker, FighterDefinition definition) =>
        ForMove(attacker, definition)?.ContainsX(defenderX) == true;

    public static bool FromProjectile(FixedPoint defenderX, ProjectileState entity,
        ProjectileDefinition definition, FixedPoint range) =>
        ForProjectile(entity, definition, range)?.ContainsX(defenderX) == true;

    public static GuardThreatArea? ForMove(FighterState attacker, FighterDefinition definition)
    {
        if (attacker.MoveId is not { } id ||
            definition.FindMoveById(id) is not { GuardThreatFrames: { } end } move ||
            attacker.MoveElapsedFrames >= end || move.SourceProgram?.SuppressesForwardGuard(attacker) == true)
            return null;
        return Project(attacker.PositionX, attacker.PositionY, attacker.Facing,
            definition.ForwardGuardDistance, move.GuardThreatBox);
    }

    public static GuardThreatArea? ForProjectile(ProjectileState entity, ProjectileDefinition definition,
        FixedPoint? range)
    {
        if (entity.SpawnFacing is not { } facing ||
            definition.Timeline is not { GuardThreatFrames: { } end } timeline ||
            definition.LifetimeFrames - entity.RemainingLifetime >= end)
            return null;
        return Project(entity.PositionX, entity.PositionY, facing, range, timeline.GuardThreatBox);
    }

    private static GuardThreatArea? Project(FixedPoint x, FixedPoint y, Facing facing,
        FixedPoint? range, FixedRect? local)
    {
        if (local is { } box)
            return new GuardThreatArea(x, y, facing, FixedPoint.Zero, box.ToWorld(x, y, facing));
        return range is { } distance ? new GuardThreatArea(x, y, facing, distance, null) : null;
    }

    /// <summary>Read the same pre-step state for backward motion and the resulting stance.</summary>
    internal static bool IsThreatened(FighterState defender, FighterDefinition? defenderDefinition,
        FighterState attacker, FighterDefinition attackerDefinition, FixedPoint? projectileRange,
        IReadOnlyList<ProjectileState> projectiles, Func<ProjectileState, ProjectileDefinition?>? resolveProjectile)
    {
        if (ForMove(attacker, attackerDefinition)?.Covers(defender, defenderDefinition) == true)
            return true;
        foreach (ProjectileState entity in projectiles)
        {
            if (entity.OwnerFighterId != attacker.Id || entity.SpawnFacing is null)
                continue;
            var projectile = resolveProjectile is not null ? resolveProjectile(entity)
                : attackerDefinition.FindMoveById(entity.SourceMoveId)?.Projectiles
                    .FirstOrDefault(p => p.ProjectileTypeId == entity.TypeId);
            if (projectile is not null &&
                ForProjectile(entity, projectile, projectileRange)?.Covers(defender, defenderDefinition) == true)
                return true;
        }
        return false;
    }
}
