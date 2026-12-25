using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

public enum LaunchAnimationType { Standard, Up, DiagonalUp, Back }

public sealed record GroundTechProfile
{
    public GroundTechProfile(int inputBufferFrames, int durationFrames, int slideFrames,
        FixedPoint initialSpeed, FixedPoint velocityRetention, int? protectionFrames = null,
        int postRecoveryProtectionFrames = 0,
        InputBits buttons = InputBits.LightPunch | InputBits.LightKick, bool requireAllButtonEdges = true)
    {
        if (inputBufferFrames is < 1 or > 60 || slideFrames < 1 || slideFrames >= durationFrames || durationFrames > 600)
            throw new ArgumentException("Ground tech requires bounded input, slide and animation durations.");
        if (initialSpeed <= FixedPoint.Zero || initialSpeed > FixedPoint.FromInt(AttackDefinition.MaxLaunchUnits))
            throw new ArgumentOutOfRangeException(nameof(initialSpeed));
        if (velocityRetention <= FixedPoint.Zero || velocityRetention >= FixedPoint.One)
            throw new ArgumentOutOfRangeException(nameof(velocityRetention));
        if (protectionFrames is < 0 || protectionFrames > durationFrames)
            throw new ArgumentOutOfRangeException(nameof(protectionFrames));
        if (postRecoveryProtectionFrames is < 0 or > 600)
            throw new ArgumentOutOfRangeException(nameof(postRecoveryProtectionFrames));
        const InputBits attacks = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch | InputBits.HeavyKick;
        if (buttons == InputBits.None || (buttons & ~attacks) != 0)
            throw new ArgumentOutOfRangeException(nameof(buttons));
        InputBufferFrames = inputBufferFrames;
        DurationFrames = durationFrames;
        SlideFrames = slideFrames;
        InitialSpeed = initialSpeed;
        VelocityRetention = velocityRetention;
        ProtectionFrames = protectionFrames;
        PostRecoveryProtectionFrames = postRecoveryProtectionFrames;
        Buttons = buttons;
        RequireAllButtonEdges = requireAllButtonEdges;
    }

    public int InputBufferFrames { get; }
    public int DurationFrames { get; }
    public int SlideFrames { get; }
    public FixedPoint InitialSpeed { get; }
    public FixedPoint VelocityRetention { get; }
    /// <summary>Null retains legacy protection through the entire recovery and exit tick.</summary>
    public int? ProtectionFrames { get; }
    public int PostRecoveryProtectionFrames { get; }
    public InputBits Buttons { get; }
    public bool RequireAllButtonEdges { get; }
}

/// <summary>Optional source-authored launch, ground impact, rebound and recovery timing.</summary>
public sealed record LaunchDiveSlam(FixedPoint BounceSpeedX)
{
    internal void Validate()
    {
        if (BounceSpeedX <= FixedPoint.Zero || BounceSpeedX > FixedPoint.FromInt(AttackDefinition.MaxLaunchUnits))
            throw new ArgumentOutOfRangeException(nameof(BounceSpeedX));
    }
}

/// <summary>
/// Opt-in source 5030/5050/5100/5101/5110/5120 ground slam reaction: the target keeps its
/// downward hit velocity, enters the impact frames on the floor, then performs the below-floor
/// rebound and lying slide. Values come from the authored HitDef/common-state expressions.
/// </summary>
public sealed record LaunchGroundSlam(
    FixedPoint BounceStartDepth,
    FixedPoint BounceEndDepth,
    FixedPoint ImpactHorizontalRetention,
    FixedPoint LyingHorizontalRetention)
{
    // Engine PositionY is positive upward; source PosY >= 10 / >= 25 are below-foot depths.
    internal static readonly FixedPoint TransitionDepth = FixedPoint.FromInt(-10);
    internal static readonly FixedPoint ImpactDepth = FixedPoint.FromInt(-25);

    internal void Validate()
    {
        if (BounceStartDepth <= FixedPoint.Zero ||
            BounceStartDepth > FixedPoint.FromInt(AttackDefinition.MaxLaunchUnits))
            throw new ArgumentOutOfRangeException(nameof(BounceStartDepth));
        if (BounceEndDepth <= FixedPoint.Zero || BounceEndDepth > BounceStartDepth)
            throw new ArgumentOutOfRangeException(nameof(BounceEndDepth));
        if (ImpactHorizontalRetention <= FixedPoint.Zero || ImpactHorizontalRetention > FixedPoint.One)
            throw new ArgumentOutOfRangeException(nameof(ImpactHorizontalRetention));
        if (LyingHorizontalRetention <= FixedPoint.Zero || LyingHorizontalRetention >= FixedPoint.One)
            throw new ArgumentOutOfRangeException(nameof(LyingHorizontalRetention));
    }

    /// <summary>
    /// Validates the deterministic tick trajectory produced by the bounce equation
    /// (AdvanceGroundSlam Bounce step): the target must stay strictly below the floor
    /// and must not fall below -BounceStartDepth before the GroundCrossed tick.
    /// Returns the legal maximum Bounce snapshot Ticks (transition snapshot = 1 + steps).
    /// </summary>
    internal int ValidateBounce(FixedPoint bounceVelocity, FixedPoint bounceGravity)
    {
        FixedPoint depthFloor = FixedPoint.Zero - BounceStartDepth;
        FixedPoint startY = FixedPoint.Zero - BounceStartDepth;
        if (startY >= FixedPoint.Zero || startY < depthFloor)
            throw new ArgumentOutOfRangeException(nameof(BounceStartDepth), BounceStartDepth,
                "Ground slam bounce start depth is outside the legal below-floor range.");
        FixedPoint y = startY;
        FixedPoint vy = bounceVelocity - bounceGravity;
        FixedPoint endY = FixedPoint.Zero - BounceEndDepth;
        for (int steps = 1; steps <= 600; steps++)
        {
            (y, vy) = AdvanceBounceStep(y, vy, bounceGravity);
            if (y >= FixedPoint.Zero)
                throw new ArgumentOutOfRangeException(nameof(BounceStartDepth), BounceStartDepth,
                    $"Ground slam bounce trajectory rises above the floor at bounce tick {steps}.");
            if (y < depthFloor)
                throw new ArgumentOutOfRangeException(nameof(BounceEndDepth), BounceEndDepth,
                    $"Ground slam bounce trajectory falls below -BounceStartDepth at bounce tick {steps}.");
            if (vy < FixedPoint.Zero && y <= endY)
                return steps + 1;
        }
        throw new ArgumentOutOfRangeException(nameof(bounceVelocity), bounceVelocity,
            "Ground slam bounce trajectory exceeds 600 ticks without crossing the landing depth.");
    }

    internal static (FixedPoint Y, FixedPoint Vy) AdvanceBounceStep(FixedPoint y, FixedPoint vy,
        FixedPoint bounceGravity)
    {
        FixedPoint nextVy = vy - bounceGravity;
        return (y + nextVy, nextVy);
    }

    /// <summary>Exact (y, vy) at a legal 1-based Bounce snapshot tick.</summary>
    internal (FixedPoint Y, FixedPoint Vy, int Limit) BounceAtTick(int tick, FixedPoint bounceVelocity,
        FixedPoint bounceGravity)
    {
        int limit = ValidateBounce(bounceVelocity, bounceGravity);
        FixedPoint y = -BounceStartDepth;
        FixedPoint vy = bounceVelocity - bounceGravity;
        for (int t = 2; t <= tick && t <= limit; t++)
            (y, vy) = AdvanceBounceStep(y, vy, bounceGravity);
        return (y, vy, limit);
    }
}

public sealed record LaunchReactionProfile
{
    public LaunchReactionProfile(int impactFrames, FixedPoint bounceHorizontalRetention,
        FixedPoint bounceVerticalVelocity, FixedPoint bounceGravity, int lieDownFrames, int wakeupFrames,
        int riseFrames, int lieImpactFrames, int transitionGravitySteps, bool startInFall = false,
        GroundTechProfile? groundTech = null, bool suppressOwnerProjectilesDuringFall = false,
        bool allowOwnerProjectilesOnCounter = false, LaunchAnimationType animationType = LaunchAnimationType.Standard,
        int liftFrames = 1, AirTechProfile? airTech = null, LaunchSlide? slide = null, LaunchDiveSlam? diveSlam = null,
        LaunchGroundSlam? groundSlam = null, bool airCombo = false)
    {
        if (impactFrames < 1 || riseFrames < 1 || lieDownFrames < 2 || wakeupFrames < 1 ||
            lieImpactFrames < 1 || lieImpactFrames >= lieDownFrames)
            throw new ArgumentException("Launch reaction durations must permit each recovery phase.");
        if (bounceHorizontalRetention < FixedPoint.Zero || bounceHorizontalRetention > FixedPoint.One)
            throw new ArgumentOutOfRangeException(nameof(bounceHorizontalRetention));
        if (bounceGravity <= FixedPoint.Zero || bounceGravity > FixedPoint.FromInt(MovementDefinition.MaxGravityUnits))
            throw new ArgumentOutOfRangeException(nameof(bounceGravity));
        if (bounceVerticalVelocity <= bounceGravity * 2 || bounceVerticalVelocity > FixedPoint.FromInt(AttackDefinition.MaxLaunchUnits))
            throw new ArgumentOutOfRangeException(nameof(bounceVerticalVelocity));
        if (transitionGravitySteps is < 1 or > 4)
            throw new ArgumentOutOfRangeException(nameof(transitionGravitySteps));
        if (allowOwnerProjectilesOnCounter && !suppressOwnerProjectilesDuringFall)
            throw new ArgumentException("A counter exception requires an air follow-up restriction.",
                nameof(allowOwnerProjectilesOnCounter));
        if (!Enum.IsDefined(animationType))
            throw new ArgumentOutOfRangeException(nameof(animationType));
        if (liftFrames is < 1 or > 60)
            throw new ArgumentOutOfRangeException(nameof(liftFrames));

        ImpactFrames = impactFrames;
        BounceHorizontalRetention = bounceHorizontalRetention;
        BounceVerticalVelocity = bounceVerticalVelocity;
        BounceGravity = bounceGravity;
        LieDownFrames = lieDownFrames;
        WakeupFrames = wakeupFrames;
        RiseFrames = riseFrames;
        LieImpactFrames = lieImpactFrames;
        TransitionGravitySteps = transitionGravitySteps;
        StartInFall = startInFall;
        GroundTech = groundTech;
        SuppressOwnerProjectilesDuringFall = suppressOwnerProjectilesDuringFall;
        AllowOwnerProjectilesOnCounter = allowOwnerProjectilesOnCounter;
        AnimationType = animationType;
        LiftFrames = liftFrames;
        AirTech = airTech;
        if (slide is not null && (!startInFall || groundTech is not null || airTech is not null))
            throw new ArgumentException("A protected sole landing slide cannot also use rebound or tech paths.");
        Slide = slide;
        if (diveSlam is not null && (!startInFall || slide is not null || groundTech is not null || airTech is not null))
            throw new ArgumentException("Dive slam replaces free fall and must not carry another special launch or tech.");
        diveSlam?.Validate();
        DiveSlam = diveSlam;
        if (groundSlam is not null && (startInFall || slide is not null || groundTech is not null ||
            airTech is not null || diveSlam is not null))
            throw new ArgumentException("Ground slam replaces free fall and must not carry another special launch or tech.");
        groundSlam?.Validate();
        if (groundSlam is not null)
            groundSlam.ValidateBounce(bounceVerticalVelocity, bounceGravity);
        GroundSlam = groundSlam;
        if (airCombo && (startInFall || groundTech is not null || airTech is not null ||
            slide is not null || diveSlam is not null || groundSlam is not null))
            throw new ArgumentException("Air combo p2stateno 231/232/5120 replaces free fall and tech paths.");
        AirCombo = airCombo;
    }

    public int ImpactFrames { get; }
    public FixedPoint BounceHorizontalRetention { get; }
    public FixedPoint BounceVerticalVelocity { get; }
    public FixedPoint BounceGravity { get; }
    public int LieDownFrames { get; }
    public int WakeupFrames { get; }
    public int RiseFrames { get; }
    public int LieImpactFrames { get; }
    public int TransitionGravitySteps { get; }
    public bool StartInFall { get; }
    public GroundTechProfile? GroundTech { get; private init; }

    // Context-specific permission; all unrelated source phases stay on their original timings.
    internal LaunchReactionProfile WithGroundTech(GroundTechProfile? groundTech) =>
        GroundTech == groundTech ? this : this with { GroundTech = groundTech };
    public bool SuppressOwnerProjectilesDuringFall { get; }
    public bool AllowOwnerProjectilesOnCounter { get; }
    public LaunchAnimationType AnimationType { get; }
    public int LiftFrames { get; }
    public AirTechProfile? AirTech { get; }
    public LaunchSlide? Slide { get; }
    public LaunchDiveSlam? DiveSlam { get; }
    public LaunchGroundSlam? GroundSlam { get; }

    /// <summary>Source p2stateno 231 -> 232 -> 5120 (Alive) reaction with fixed 231/232/5120 timings.</summary>
    public bool AirCombo { get; }
}
