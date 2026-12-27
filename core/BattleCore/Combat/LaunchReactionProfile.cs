using System.Text.Json.Serialization;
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

/// <summary>Borrowed 5100/5101/5110/5120 landing. Depths are positive below the floor.</summary>
public sealed record LaunchGroundSlam(FixedPoint BounceStartDepth, FixedPoint BounceEndDepth,
    FixedPoint ImpactHorizontalRetention, FixedPoint LyingHorizontalRetention)
{
    internal void Validate(FixedPoint bounceVelocity, FixedPoint bounceGravity)
    {
        if (BounceStartDepth <= FixedPoint.Zero || BounceStartDepth > FixedPoint.FromInt(AttackDefinition.MaxLaunchUnits))
            throw new ArgumentOutOfRangeException(nameof(BounceStartDepth));
        if (BounceEndDepth <= FixedPoint.Zero || BounceEndDepth > BounceStartDepth)
            throw new ArgumentOutOfRangeException(nameof(BounceEndDepth));
        if (ImpactHorizontalRetention <= FixedPoint.Zero || ImpactHorizontalRetention > FixedPoint.One)
            throw new ArgumentOutOfRangeException(nameof(ImpactHorizontalRetention));
        if (LyingHorizontalRetention <= FixedPoint.Zero || LyingHorizontalRetention >= FixedPoint.One)
            throw new ArgumentOutOfRangeException(nameof(LyingHorizontalRetention));
        _ = BounceAtTick(1, bounceVelocity, bounceGravity);
    }

    internal bool Crossed(FixedPoint y, FixedPoint vy) => vy < FixedPoint.Zero && y <= -BounceEndDepth;

    internal static (FixedPoint Y, FixedPoint Vy) AdvanceBounceStep(FixedPoint y, FixedPoint vy, FixedPoint gravity)
    {
        FixedPoint nextVy = vy - gravity;
        return (y + nextVy, nextVy);
    }

    // Validate the complete discrete arc and recover the exact 1-based snapshot for restore.
    internal (FixedPoint Y, FixedPoint Vy, int Limit) BounceAtTick(int tick, FixedPoint bounceVelocity,
        FixedPoint bounceGravity)
    {
        FixedPoint y = -BounceStartDepth, vy = bounceVelocity - bounceGravity;
        FixedPoint atY = y, atVy = vy;
        for (int step = 1; step <= 600; step++)
        {
            (y, vy) = AdvanceBounceStep(y, vy, bounceGravity);
            if (y >= FixedPoint.Zero || y < -BounceStartDepth)
                throw new ArgumentOutOfRangeException(nameof(BounceStartDepth),
                    "Ground slam bounce must remain within its below-floor depth range.");
            if (step + 1 == tick)
                (atY, atVy) = (y, vy);
            if (Crossed(y, vy))
                return (atY, atVy, step + 1);
        }
        throw new ArgumentOutOfRangeException(nameof(bounceVelocity), "Ground slam bounce exceeds 600 steps.");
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
        LaunchGroundSlam? groundSlam = null)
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
        if (groundSlam is not null && (startInFall || slide is not null || diveSlam is not null ||
            groundTech is not null || airTech is not null || suppressOwnerProjectilesDuringFall))
            throw new ArgumentException("Borrowed landing cannot carry another launch or tech path.", nameof(groundSlam));
        groundSlam?.Validate(bounceVerticalVelocity, bounceGravity);
        GroundSlam = groundSlam;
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
    internal LaunchReactionProfile WithGroundTech(GroundTechProfile? groundTech)
    {
        if (GroundSlam is not null && groundTech is not null)
            throw new InvalidOperationException("Borrowed landing does not permit ground tech.");
        return GroundTech == groundTech ? this : this with { GroundTech = groundTech };
    }
    public bool SuppressOwnerProjectilesDuringFall { get; }
    public bool AllowOwnerProjectilesOnCounter { get; }
    public LaunchAnimationType AnimationType { get; }
    public int LiftFrames { get; }
    public AirTechProfile? AirTech { get; }
    public LaunchSlide? Slide { get; }
    public LaunchDiveSlam? DiveSlam { get; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LaunchGroundSlam? GroundSlam { get; }
}
