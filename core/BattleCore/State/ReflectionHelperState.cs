using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.State;

/// <summary>One anchored sensor per root. A consumed ID switches to the return clock.
/// Time zero on that clock is the only pending spawn, including after rollback.</summary>
public sealed record ReflectionHelperState(
    int Owner, string SourceMoveId, int MoveStartedFrame, FixedPoint X, FixedPoint Y,
    Facing Facing, int Time, int? ConsumedProjectileId = null)
{
    public bool Returning => ConsumedProjectileId.HasValue;

    internal void Validate(int seat, int frame, int nextId, HashSet<int> live)
    {
        if (Owner != seat || string.IsNullOrWhiteSpace(SourceMoveId) ||
            MoveStartedFrame < 0 || MoveStartedFrame >= frame ||
            Facing is not (Facing.Left or Facing.Right) || Time < 0 ||
            Time > frame - MoveStartedFrame || Time > ProjectileDefinition.MaxLifetimeFrames || (!Returning && Time == 0) ||
            ConsumedProjectileId is int id && (id < 1 || id >= nextId || live.Contains(id)))
            throw new ArgumentException("Invalid reflection helper snapshot.");
    }
}

/// <summary>Return collision has begun hitshake. Life and meter settle on the next unpaused tick.</summary>
public sealed record PendingReturnDamage(int Owner, int ProjectileId, string MoveId, int Damage)
{
    internal void Validate(int target, int nextId, HashSet<int> live)
    {
        if (Owner != 1 - target || ProjectileId < 1 || ProjectileId >= nextId ||
            live.Contains(ProjectileId) || string.IsNullOrWhiteSpace(MoveId) || Damage < 0)
            throw new ArgumentException("Invalid pending return hit.");
    }
}
