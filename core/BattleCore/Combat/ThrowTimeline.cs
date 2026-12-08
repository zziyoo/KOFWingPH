using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>One contiguous capture interval with a bind offset relative to the thrower's axis.</summary>
public sealed class ThrowBindSegment
{
    public ThrowBindSegment(int firstTick, int lastTick, FixedPoint offsetX, FixedPoint offsetY)
    {
        if (firstTick < 0)
            throw new ArgumentOutOfRangeException(nameof(firstTick), firstTick, "Bind tick cannot be negative.");
        if (lastTick < firstTick)
            throw new ArgumentException($"Bind interval is inverted (first={firstTick} > last={lastTick}).", nameof(lastTick));
        if (offsetX < -FixedPoint.FromInt(300) || offsetX > FixedPoint.FromInt(300))
            throw new ArgumentOutOfRangeException(nameof(offsetX), offsetX, "Bind X offset must be within +/-300.");
        if (offsetY < FixedPoint.Zero || offsetY > FixedPoint.FromInt(300))
            throw new ArgumentOutOfRangeException(nameof(offsetY), offsetY, "Bind Y offset must be 0..300 above ground.");

        FirstTick = firstTick;
        LastTick = lastTick;
        OffsetX = offsetX;
        OffsetY = offsetY;
    }

    /// <summary>First captured tick (0 = grab tick), inclusive.</summary>
    public int FirstTick { get; }

    /// <summary>Last captured tick, inclusive.</summary>
    public int LastTick { get; }

    /// <summary>Horizontal offset toward the thrower's facing direction.</summary>
    public FixedPoint OffsetX { get; }

    /// <summary>Vertical offset above the ground (world Y is up).</summary>
    public FixedPoint OffsetY { get; }
}

/// <summary>A scheduled throw damage event evaluated from the thrower's damage script.</summary>
public sealed class ThrowDamageEvent
{
    public ThrowDamageEvent(int tick, DynamicAttackDamage damage)
    {
        if (tick < 0)
            throw new ArgumentOutOfRangeException(nameof(tick), tick, "Damage tick cannot be negative.");
        Damage = damage ?? throw new ArgumentNullException(nameof(damage));
        Tick = tick;
    }

    public int Tick { get; }

    /// <summary>Base / counter base and flags; the original combined multiply-and-floor order is used.</summary>
    public DynamicAttackDamage Damage { get; }
}

/// <summary>Release parameters: the victim becomes AirHitstun and lands per the configured plan.</summary>
public sealed class ThrowRelease
{
    public ThrowRelease(FixedPoint velocityX, FixedPoint velocityY, FixedPoint gravity,
        int knockdownFrames, int wakeupFrames)
    {
        if (velocityX < -FixedPoint.FromInt(64) || velocityX > FixedPoint.FromInt(64))
            throw new ArgumentOutOfRangeException(nameof(velocityX), velocityX, "Release horizontal speed must be within +/-64.");
        if (velocityY < -FixedPoint.FromInt(64) || velocityY > FixedPoint.FromInt(64))
            throw new ArgumentOutOfRangeException(nameof(velocityY), velocityY, "Release vertical speed must be within +/-64.");
        if (gravity < FixedPoint.Zero || gravity > FixedPoint.FromInt(64))
            throw new ArgumentOutOfRangeException(nameof(gravity), gravity, "Release gravity must be 0..64.");
        if (knockdownFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(knockdownFrames), knockdownFrames, "Knockdown frames cannot be negative.");
        if (wakeupFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(wakeupFrames), wakeupFrames, "Wakeup frames cannot be negative.");

        VelocityX = velocityX;
        VelocityY = velocityY;
        Gravity = gravity;
        KnockdownFrames = knockdownFrames;
        WakeupFrames = wakeupFrames;
    }

    /// <summary>Horizontal release speed in world units/frame. Positive = away from the thrower.</summary>
    public FixedPoint VelocityX { get; }

    /// <summary>Vertical release speed (positive = up).</summary>
    public FixedPoint VelocityY { get; }

    /// <summary>Per-frame downward acceleration while airborne.</summary>
    public FixedPoint Gravity { get; }

    public int KnockdownFrames { get; }
    public int WakeupFrames { get; }
}

/// <summary>Thrower displacement at one capture tick, relative to the thrower's facing.</summary>
public sealed class ThrowAttackerStep
{
    public ThrowAttackerStep(int tick, FixedPoint deltaX)
    {
        if (tick < 0)
            throw new ArgumentOutOfRangeException(nameof(tick), tick, "Attacker step tick cannot be negative.");
        if (deltaX < -FixedPoint.FromInt(64) || deltaX > FixedPoint.FromInt(64))
            throw new ArgumentOutOfRangeException(nameof(deltaX), deltaX, "Attacker step must be within +/-64.");
        Tick = tick;
        DeltaX = deltaX;
    }

    public int Tick { get; }

    /// <summary>Positive = forward (thrower's facing).</summary>
    public FixedPoint DeltaX { get; }
}

/// <summary>
/// Optional data-driven throw timeline. Tick 0 is the grab tick. The target is authoritative
/// bound to <see cref="ThrowBindSegment"/> offsets until <see cref="CaptureTicks"/>, at which
/// point it is released into AirHitstun with <see cref="ThrowRelease"/>.
/// </summary>
public sealed class ThrowTimeline
{
    public ThrowTimeline(
        int captureTicks,
        int techWindowTicks,
        IReadOnlyList<ThrowBindSegment> binds,
        IReadOnlyList<ThrowDamageEvent> damageEvents,
        ThrowRelease release,
        string targetCaptureClip,
        string targetReleaseClip,
        string attackerHoldClip,
        IReadOnlyList<ThrowAttackerStep>? attackerSteps = null,
        int techAttackerRecoveryFrames = 0)
    {
        if (captureTicks < 1)
            throw new ArgumentOutOfRangeException(nameof(captureTicks), captureTicks, "Capture must last at least one tick.");
        if (techWindowTicks < 0 || techWindowTicks > captureTicks)
            throw new ArgumentOutOfRangeException(nameof(techWindowTicks), techWindowTicks,
                "Tech window must be within 0..captureTicks.");
        if (string.IsNullOrWhiteSpace(targetCaptureClip))
            throw new ArgumentException("Target capture clip cannot be empty.", nameof(targetCaptureClip));
        if (string.IsNullOrWhiteSpace(targetReleaseClip))
            throw new ArgumentException("Target release clip cannot be empty.", nameof(targetReleaseClip));
        if (string.IsNullOrWhiteSpace(attackerHoldClip))
            throw new ArgumentException("Attacker hold clip cannot be empty.", nameof(attackerHoldClip));
        if (techAttackerRecoveryFrames < 0)
            throw new ArgumentOutOfRangeException(nameof(techAttackerRecoveryFrames), techAttackerRecoveryFrames,
                "Tech attacker recovery frames cannot be negative.");
        ArgumentNullException.ThrowIfNull(binds);
        ArgumentNullException.ThrowIfNull(damageEvents);
        Release = release ?? throw new ArgumentNullException(nameof(release));

        ThrowBindSegment[] bindCopy = binds.ToArray();
        if (bindCopy.Any(segment => segment is null))
            throw new ArgumentException("Bind list contains null.", nameof(binds));
        int expected = 0;
        foreach (ThrowBindSegment segment in bindCopy)
        {
            if (segment.FirstTick != expected || segment.LastTick >= captureTicks)
                throw new ArgumentException(
                    $"Bind segments must cover 0..{captureTicks - 1} contiguously; expected tick {expected}, " +
                    $"got {segment.FirstTick}..{segment.LastTick}.", nameof(binds));
            expected = segment.LastTick + 1;
        }
        if (expected != captureTicks)
            throw new ArgumentException($"Bind segments must cover all {captureTicks} captured ticks.", nameof(binds));
        Binds = Array.AsReadOnly(bindCopy);

        ThrowDamageEvent[] damageCopy = (damageEvents ?? Array.Empty<ThrowDamageEvent>()).ToArray();
        if (damageCopy.Any(e => e is null || e.Tick >= captureTicks) ||
            damageCopy.Select(e => e.Tick).Distinct().Count() != damageCopy.Length)
            throw new ArgumentException("Damage events require unique ticks inside the capture window.", nameof(damageEvents));
        DamageEvents = Array.AsReadOnly(damageCopy.OrderBy(e => e.Tick).ToArray());

        ThrowAttackerStep[] stepCopy = (attackerSteps ?? Array.Empty<ThrowAttackerStep>()).ToArray();
        if (stepCopy.Any(s => s is null || s.Tick < 0) ||
            stepCopy.Select(s => s.Tick).Distinct().Count() != stepCopy.Length)
            throw new ArgumentException("Attacker steps require unique nonnegative ticks.", nameof(attackerSteps));
        AttackerSteps = Array.AsReadOnly(stepCopy.OrderBy(s => s.Tick).ToArray());

        CaptureTicks = captureTicks;
        TechWindowTicks = techWindowTicks;
        TargetCaptureClip = targetCaptureClip;
        TargetReleaseClip = targetReleaseClip;
        AttackerHoldClip = attackerHoldClip;
        TechAttackerRecoveryFrames = techAttackerRecoveryFrames;
    }

    /// <summary>Captured ticks. The victim is released on this tick.</summary>
    public int CaptureTicks { get; }

    /// <summary>Exclusive end of the victim tech window (original `time &lt; 9` = ticks 1..8).</summary>
    public int TechWindowTicks { get; }

    public IReadOnlyList<ThrowBindSegment> Binds { get; }
    public IReadOnlyList<ThrowDamageEvent> DamageEvents { get; }
    public ThrowRelease Release { get; }
    public IReadOnlyList<ThrowAttackerStep> AttackerSteps { get; }

    /// <summary>Sprite binding key used for the victim while captured.</summary>
    public string TargetCaptureClip { get; }

    /// <summary>Sprite binding key used for the victim after release and before landing.</summary>
    public string TargetReleaseClip { get; }

    /// <summary>Sprite binding key used for the thrower once the grab commits.</summary>
    public string AttackerHoldClip { get; }

    /// <summary>Thrower recovery frames after a successful counter-throw.</summary>
    public int TechAttackerRecoveryFrames { get; }

    public ThrowBindSegment BindAt(int tick)
    {
        foreach (ThrowBindSegment segment in Binds)
        {
            if (tick >= segment.FirstTick && tick <= segment.LastTick)
                return segment;
        }
        throw new ArgumentOutOfRangeException(nameof(tick), tick, $"No bind segment covers tick {tick}.");
    }

    public ThrowDamageEvent? DamageAt(int tick)
    {
        foreach (ThrowDamageEvent damage in DamageEvents)
        {
            if (damage.Tick == tick)
                return damage;
        }
        return null;
    }

    public FixedPoint AttackerStepAt(int tick)
    {
        foreach (ThrowAttackerStep step in AttackerSteps)
        {
            if (step.Tick == tick)
                return step.DeltaX;
        }
        return FixedPoint.Zero;
    }
}
