using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

/// <summary>
/// Authoritative state of a committed throw timeline. Immutable and carried by
/// <see cref="BattleState"/>; damage application is one-shot via <see cref="DamageMask"/>.
/// </summary>
public sealed record ThrowLock(
    int Thrower,
    int Target,
    int AttackStartFrame,
    string MoveId,
    int StartedFrame,
    int Tick,
    int DamageMask,
    ThrowTimeline Timeline)
{
    public bool HasAppliedDamage(int damageIndex) => (DamageMask & (1 << damageIndex)) != 0;

    public ThrowLock WithAppliedDamage(int damageIndex) =>
        this with { DamageMask = DamageMask | (1 << damageIndex) };

    public void Validate(int frame)
    {
        if (Thrower is < 0 or > 1 || Target != 1 - Thrower || AttackStartFrame < 0 ||
            StartedFrame < AttackStartFrame || StartedFrame >= frame ||
            string.IsNullOrWhiteSpace(MoveId) || Timeline is null)
            throw new InvalidOperationException("Invalid throw lock.");
        if (Tick < 0 || Tick >= Timeline.CaptureTicks)
            throw new InvalidOperationException($"Throw lock tick {Tick} is outside 0..{Timeline.CaptureTicks - 1}.");
        if (DamageMask < 0 || DamageMask >= 1 << Timeline.DamageEvents.Count)
            throw new InvalidOperationException($"Throw lock damage mask {DamageMask} is outside the event set.");
    }
}
