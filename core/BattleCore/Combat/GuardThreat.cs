using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>The authored automatic guard-entry threat, shared by motion and visual projection.</summary>
public static class GuardThreat
{
    public static bool FromMove(FixedPoint defenderX, FighterState attacker, FighterDefinition definition) =>
        definition.ForwardGuardDistance is { } range && attacker.MoveId is { } id &&
        definition.FindMoveById(id) is { GuardThreatFrames: { } end } move && attacker.MoveElapsedFrames < end &&
        move.SourceProgram?.SuppressesForwardGuard(attacker)!=true &&
        Ahead(defenderX, attacker.PositionX, attacker.Facing, range);

    public static bool FromProjectile(FixedPoint defenderX, ProjectileState entity,
        ProjectileDefinition definition, FixedPoint range) =>
        entity.SpawnFacing is { } facing && definition.Timeline?.GuardThreatFrames is { } end &&
        definition.LifetimeFrames - entity.RemainingLifetime < end &&
        Ahead(defenderX, entity.PositionX, facing, range);

    private static bool Ahead(FixedPoint defenderX, FixedPoint sourceX, Facing facing, FixedPoint range)
    {
        Int128 distance = (Int128)defenderX.RawValue - sourceX.RawValue;
        if (facing == Facing.Left) distance = -distance;
        return distance > 0 && distance < range.RawValue;
    }
}
