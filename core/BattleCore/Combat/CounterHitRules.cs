using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

/// <summary>The interrupted phase at contact. Recovery and non-move states return None.</summary>
public enum CounterHitPhase { None, Startup, Active }

public static class CounterHitRules
{
    // Use the pose after motion, before the victim is interrupted. AirAttack has one
    // state for all three phases. Gaps between hitboxes do not split the active phase.
    public static CounterHitPhase Sample(FighterState target, FighterDefinition definition)
    {
        var phase = MovePhase(target, definition);
        // A pure MAX activation still has Active ticks after the screen thaws.
        // Interrupting that animation is not interrupting an attack. Inspect the
        // whole move, not the current box (multi-hit gaps and projectiles count).
        if (phase != CounterHitPhase.None && definition.FindMoveByIdOrNull(target.MoveId) is
            { MaxMode: not null, Attacks.Count: 0, Projectiles.Count: 0, Throws.Count: 0 })
            return CounterHitPhase.None;
        return phase;
    }

    private static CounterHitPhase MovePhase(FighterState target, FighterDefinition definition)
    {
        if (target.LogicState == FighterLogicState.Startup) return CounterHitPhase.Startup;
        if (target.LogicState == FighterLogicState.Active) return CounterHitPhase.Active;
        if (target.LogicState != FighterLogicState.AirAttack || target.MoveId is not { } id ||
            definition.FindMoveById(id) is not { } move)
            return CounterHitPhase.None;
        if (target.MoveElapsedFrames < move.StartupFrames) return CounterHitPhase.Startup;
        return target.MoveElapsedFrames < move.StartupFrames + move.ActiveFrames
            ? CounterHitPhase.Active : CounterHitPhase.None;
    }

    // Legacy static damage, script clocks and native launch permissions retain their
    // original move clock (including MAX) and air opt-in. The script can also
    // remember an earlier sample. Never feed the live HUD/bonus filter back here.
    internal static bool LegacyAttack(FighterState target, FighterDefinition definition) =>
        target.SourceAction is { } source && source.MoveId == target.MoveId && source.StartedFrame == target.MoveStartedFrame
            ? source.MoveType == "A" && target.IsInMove
            : (target.LogicState != FighterLogicState.AirAttack || definition.DamageRules?.CounterAirAttacks == true) &&
              MovePhase(target, definition) != CounterHitPhase.None;
}

/// <summary>Optional additions on live contact, after the original damage expression and before roster scaling.</summary>
public sealed record CounterHitBonus
{
    public int ExtraDamage { get; }
    public int ExtraHitstunFrames { get; }
    public int ExtraHitstopFrames { get; }
    public CounterLaunch? Launch { get; }

    public CounterHitBonus(int extraDamage = 0, int extraHitstunFrames = 0,
        int extraHitstopFrames = 0, CounterLaunch? launch = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(extraDamage);
        ArgumentOutOfRangeException.ThrowIfNegative(extraHitstunFrames);
        ArgumentOutOfRangeException.ThrowIfNegative(extraHitstopFrames);
        ExtraDamage = extraDamage;
        ExtraHitstunFrames = extraHitstunFrames;
        ExtraHitstopFrames = extraHitstopFrames;
        Launch = launch;
    }

    internal void Validate(AttackDefinition hit)
    {
        HitstopPair stop = hit.ResolveMeleeHitstop(blocked: false);
        if (ExtraHitstopFrames > AttackDefinition.MaxHitstopFrames - Math.Max(stop.AttackerFrames, stop.DefenderFrames))
            throw new ArgumentOutOfRangeException(nameof(ExtraHitstopFrames));
        if (ExtraHitstunFrames > int.MaxValue - hit.HitstunFrames)
            throw new ArgumentOutOfRangeException(nameof(ExtraHitstunFrames));
    }

    internal int ApplyDamage(int damage) => (int)Math.Min(int.MaxValue, (long)damage + ExtraDamage);
}

/// <summary>Replace the normal reaction with an ordinary ballistic launch using the victim's gravity.</summary>
public sealed record CounterLaunch
{
    public FixedPoint VelocityX { get; }
    public FixedPoint VelocityY { get; }
    public int KnockdownFrames { get; }
    public int WakeupFrames { get; }

    public CounterLaunch(FixedPoint velocityX, FixedPoint velocityY, int knockdownFrames, int wakeupFrames = 0)
    {
        if (velocityX < FixedPoint.Zero || velocityX > AttackDefinition.MaxLaunchUnits)
            throw new ArgumentOutOfRangeException(nameof(velocityX));
        if (velocityY <= FixedPoint.Zero || velocityY > AttackDefinition.MaxLaunchUnits)
            throw new ArgumentOutOfRangeException(nameof(velocityY));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(knockdownFrames);
        ArgumentOutOfRangeException.ThrowIfNegative(wakeupFrames);
        VelocityX = velocityX;
        VelocityY = velocityY;
        KnockdownFrames = knockdownFrames;
        WakeupFrames = wakeupFrames;
    }
}
