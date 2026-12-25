using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

/// <summary>Advances an opted-in launch reaction once on the unfrozen world clock.</summary>
internal static class ScriptedLaunchLanding
{
    // Engine PositionY is positive upward. Source 5030/5035 leave at native PosY >= 10
    // (engine <= -10); source 5050 enters 5100 at native PosY >= 25 (engine <= -25).
    private static readonly FixedPoint GroundSlamTransitionDepth = FixedPoint.FromInt(-10);
    private static readonly FixedPoint GroundSlamImpactDepth = FixedPoint.FromInt(-25);

    public static FighterState Advance(FighterState fighter, bool groundTechPressed, bool airTechPressed = false,
        int airTechHorizontalDirection = 0, bool includeDescendingTransitions = false)
    {
        LaunchReactionState reaction = fighter.LaunchReaction!.Value;
        LaunchReactionProfile profile = reaction.Profile;
        if (profile.GroundSlam is { } groundSlam)
            return AdvanceGroundSlam(fighter, reaction, groundSlam);
        if (profile.AirTech is { } airTech && reaction.IsInInitialFlight)
        {
            reaction = reaction with { AirElapsedTicks = checked(reaction.AirElapsedTicks + 1) };
            if (airTechPressed && fighter.Health > 0 && !reaction.GroundCrossed &&
                reaction.AirElapsedTicks >= airTech.MinimumReactionFrames && fighter.PositionY >= airTech.MinimumHeight &&
                (!airTech.DescendingOnly || fighter.VelocityY < FixedPoint.Zero))
            {
                reaction = reaction with { Phase = LaunchReactionPhase.AirTech, Ticks = 1, TechInputTicks = 0 };
                return fighter with { VelocityX = airTech.HorizontalSpeed * airTechHorizontalDirection,
                    VelocityY = airTech.UpwardSpeed, LaunchReaction = reaction, HitLaunchGravity = airTech.Gravity,
                    LandingKnockdownFrames = 0, LandingWakeupFrames = 0, StunRemainingFrames = 0 };
            }
        }
        if (profile.GroundTech is { } tech &&
            (reaction.Phase is LaunchReactionPhase.Shake or LaunchReactionPhase.Fall ||
             includeDescendingTransitions && reaction.IsInInitialFlight && fighter.VelocityY < FixedPoint.Zero))
        {
            reaction = reaction with { TechInputTicks =
                PlayerHitRecovery.AdvanceTechInput(reaction.TechInputTicks, groundTechPressed, tech) };
        }

        switch (reaction.Phase)
        {
            case LaunchReactionPhase.AirTech:
                AirTechProfile aerial = profile.AirTech!;
                FixedPoint nextY = fighter.PositionY + fighter.VelocityY;
                if (nextY <= FixedPoint.Zero || reaction.Ticks >= aerial.DurationFrames)
                    return fighter with { LogicState = nextY <= FixedPoint.Zero ? FighterLogicState.Standing : FighterLogicState.Airborne,
                        PositionX = fighter.PositionX + fighter.VelocityX, PositionY = nextY <= FixedPoint.Zero ? FixedPoint.Zero : nextY,
                        VelocityX = nextY <= FixedPoint.Zero ? FixedPoint.Zero : fighter.VelocityX,
                        VelocityY = nextY <= FixedPoint.Zero ? FixedPoint.Zero : fighter.VelocityY - aerial.Gravity,
                        JumpKind = nextY <= FixedPoint.Zero ? JumpKind.None : JumpKind.HighJump,
                        HitLaunchGravity = null, StunRemainingFrames = 0, LaunchReaction = null };
                return fighter with { PositionX = fighter.PositionX + fighter.VelocityX,
                    PositionY = nextY, VelocityY = fighter.VelocityY - aerial.Gravity,
                    LaunchReaction = reaction with { Ticks = reaction.Ticks + 1 } };
            case LaunchReactionPhase.Shake when profile.StartInFall:
                return AdvanceAir(fighter, reaction with { Phase = LaunchReactionPhase.Fall, Ticks = 1 },
                    profile.DiveSlam is not null ? fighter.VelocityY : fighter.VelocityY - fighter.HitLaunchGravity!.Value);
            case LaunchReactionPhase.Shake:
                return AdvanceAir(fighter, reaction with { Phase = LaunchReactionPhase.Lift, Ticks = 1 },
                    fighter.VelocityY);
            case LaunchReactionPhase.Lift:
                if (reaction.Ticks < profile.LiftFrames)
                    return AdvanceAir(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                        fighter.VelocityY - fighter.HitLaunchGravity!.Value);
                return AdvanceAir(fighter, reaction with { Phase = LaunchReactionPhase.Rise, Ticks = 1 },
                    fighter.VelocityY - fighter.HitLaunchGravity!.Value * profile.TransitionGravitySteps);
            case LaunchReactionPhase.Rise:
            case LaunchReactionPhase.Fall:
                if (reaction.GroundCrossed)
                {
                    if (profile.Slide is { } landing)
                    {
                        var direction = fighter.VelocityX < FixedPoint.Zero ? -1 : 1;
                        var vx = landing.Speed * direction * landing.Retention;
                        return AtGround(fighter, reaction with { Phase = LaunchReactionPhase.Lying, Ticks = 1,
                            GroundCrossed = false }, landing.Duration) with { VelocityX = vx, PositionX = fighter.PositionX + vx };
                    }
                    if (reaction.TechInputTicks > 0 && fighter.Health > 0 && profile.GroundTech is not null)
                        return BeginGroundTech(fighter, reaction);
                    return AtGround(fighter, reaction with { Phase = LaunchReactionPhase.Impact, Ticks = 1,
                        GroundCrossed = false, ImpactHorizontalVelocity = fighter.VelocityX, TechInputTicks = 0 }, profile.ImpactFrames);
                }

                bool startFall = reaction.Phase == LaunchReactionPhase.Rise && reaction.Ticks >= profile.RiseFrames;
                return AdvanceAir(fighter, startFall ? reaction with { Phase = LaunchReactionPhase.Fall, Ticks = 1 }
                    : reaction with { Ticks = reaction.Ticks + 1 }, profile.DiveSlam is not null
                        ? fighter.VelocityY : fighter.VelocityY - fighter.HitLaunchGravity!.Value);
            case LaunchReactionPhase.Impact:
                if (reaction.Ticks < profile.ImpactFrames)
                    return AtGround(fighter, reaction with { Ticks = reaction.Ticks + 1 }, profile.ImpactFrames - reaction.Ticks);

                // The impact state's position freeze also applies on the transition tick.
                return fighter with
                {
                    LogicState = FighterLogicState.AirHitstun,
                    StunRemainingFrames = 0,
                    VelocityX = profile.DiveSlam is { } slam
                        ? slam.BounceSpeedX * (reaction.ImpactHorizontalVelocity < FixedPoint.Zero ? -1 : 1)
                        : reaction.ImpactHorizontalVelocity * profile.BounceHorizontalRetention,
                    VelocityY = profile.BounceVerticalVelocity - profile.BounceGravity,
                    LaunchReaction = reaction with { Phase = LaunchReactionPhase.Bounce, Ticks = 1,
                        ImpactHorizontalVelocity = FixedPoint.Zero },
                };
            case LaunchReactionPhase.Bounce:
                if (reaction.GroundCrossed)
                    return AtGround(fighter, reaction with { Phase = LaunchReactionPhase.LyingImpact, Ticks = 1,
                        GroundCrossed = false }, profile.LieDownFrames);
                return AdvanceAir(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                    fighter.VelocityY - profile.BounceGravity);
            case LaunchReactionPhase.LyingImpact:
                if (reaction.Ticks >= profile.LieImpactFrames)
                    return AtGround(fighter, reaction with { Phase = LaunchReactionPhase.Lying, Ticks = 1 },
                        profile.LieDownFrames - profile.LieImpactFrames);
                return AtGround(fighter, reaction with { Ticks = reaction.Ticks + 1 }, profile.LieDownFrames - reaction.Ticks);
            case LaunchReactionPhase.Lying when profile.Slide is { } landing:
                if (reaction.Ticks >= landing.Duration)
                    return fighter.Health > 0
                        ? AtGround(fighter, reaction with { Phase = LaunchReactionPhase.Wakeup, Ticks = 1 }, profile.WakeupFrames)
                        : AtGround(fighter, reaction, 1) with { LaunchReaction = null };
                var vxSlide = reaction.Ticks < landing.StopTick ? fighter.VelocityX * landing.Retention : FixedPoint.Zero;
                return fighter with { PositionX = fighter.PositionX + vxSlide, VelocityX = vxSlide,
                    StunRemainingFrames = landing.Duration - reaction.Ticks,
                    LaunchReaction = reaction with { Ticks = reaction.Ticks + 1 } };
            case LaunchReactionPhase.Lying:
                if (reaction.Ticks >= profile.LieDownFrames - profile.LieImpactFrames)
                    return AtGround(fighter, reaction with { Phase = LaunchReactionPhase.Wakeup, Ticks = 1 }, profile.WakeupFrames);
                return AtGround(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                    profile.LieDownFrames - profile.LieImpactFrames - reaction.Ticks);
            case LaunchReactionPhase.Wakeup:
                if (reaction.Ticks < profile.WakeupFrames)
                    return AtGround(fighter, reaction with { Ticks = reaction.Ticks + 1 }, profile.WakeupFrames - reaction.Ticks);
                return fighter with { LogicState = FighterLogicState.Standing, StunRemainingFrames = 0, LaunchReaction = null };
            case LaunchReactionPhase.Tech:
                GroundTechProfile recovery = profile.GroundTech!;
                if (reaction.Ticks >= recovery.DurationFrames)
                    return fighter with { LogicState = FighterLogicState.Standing, StunRemainingFrames = 0, LaunchReaction = null };
                FixedPoint slide = reaction.Ticks < recovery.SlideFrames
                    ? fighter.VelocityX * recovery.VelocityRetention : FixedPoint.Zero;
                return fighter with { PositionX = fighter.PositionX + slide, VelocityX = slide,
                    StunRemainingFrames = recovery.DurationFrames - reaction.Ticks,
                    LaunchReaction = reaction with { Ticks = reaction.Ticks + 1 } };
            default:
                throw new InvalidOperationException($"Unsupported launch reaction phase {reaction.Phase}.");
        }
    }

    /// <summary>Source 5030→5050→5100→5101→5110→5120 ground slam trajectory (opt-in).</summary>
    private static FighterState AdvanceGroundSlam(FighterState fighter, LaunchReactionState reaction,
        LaunchGroundSlam slam)
    {
        LaunchReactionProfile profile = reaction.Profile;
        switch (reaction.Phase)
        {
            case LaunchReactionPhase.Shake:
                return GroundSlamAir(fighter, reaction with { Phase = LaunchReactionPhase.Lift, Ticks = 1 },
                    fighter.VelocityY);
            case LaunchReactionPhase.Lift:
            {
                // Source 5030: PosY >= 10 (native) skips the 5035 transition straight to 5050.
                FixedPoint nextVelocity = fighter.VelocityY -
                    fighter.HitLaunchGravity!.Value * profile.TransitionGravitySteps;
                LaunchReactionPhase nextPhase = fighter.PositionY <= GroundSlamTransitionDepth
                    ? LaunchReactionPhase.Fall : LaunchReactionPhase.Rise;
                return GroundSlamAir(fighter, reaction with { Phase = nextPhase, Ticks = 1 }, nextVelocity);
            }
            case LaunchReactionPhase.Rise:
            {
                // Source 5035: leave on AnimTime=0 (RiseFrames ticks) or VelY>0 && PosY>=10.
                bool timeout = reaction.Ticks >= profile.RiseFrames;
                bool crossedFloorThreshold = fighter.PositionY <= GroundSlamTransitionDepth;
                if (timeout || crossedFloorThreshold)
                    return GroundSlamAir(fighter, reaction with { Phase = LaunchReactionPhase.Fall, Ticks = 1 },
                        fighter.VelocityY - fighter.HitLaunchGravity!.Value * profile.TransitionGravitySteps);
                return GroundSlamAir(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                    fighter.VelocityY - fighter.HitLaunchGravity!.Value);
            }
            case LaunchReactionPhase.Fall:
            {
                // Source 5050: keep falling with yaccel each tick until VelY>0 && PosY>=25 (anim 5050).
                if (fighter.PositionY > GroundSlamImpactDepth)
                    return GroundSlamAir(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                        fighter.VelocityY - fighter.HitLaunchGravity!.Value);
                return fighter with
                {
                    LogicState = FighterLogicState.Knockdown,
                    PositionX = fighter.PositionX,
                    PositionY = FixedPoint.Zero,
                    VelocityX = FixedPoint.Zero,
                    VelocityY = FixedPoint.Zero,
                    StunRemainingFrames = profile.ImpactFrames,
                    LandingKnockdownFrames = 0,
                    LandingWakeupFrames = 0,
                    HitLaunchGravity = null,
                    LaunchReaction = reaction with
                    {
                        Phase = LaunchReactionPhase.Impact, Ticks = 1, GroundCrossed = false,
                        ImpactHorizontalVelocity = fighter.VelocityX * slam.ImpactHorizontalRetention,
                    },
                };
            }
            case LaunchReactionPhase.Impact:
                if (reaction.Ticks < profile.ImpactFrames)
                    return GroundSlamAtGround(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                        profile.ImpactFrames - reaction.Ticks);
                return fighter with
                {
                    LogicState = FighterLogicState.AirHitstun,
                    StunRemainingFrames = 0,
                    PositionX = fighter.PositionX,
                    PositionY = -slam.BounceStartDepth,
                    VelocityX = FixedPoint.Zero,
                    VelocityY = profile.BounceVerticalVelocity - profile.BounceGravity,
                    LaunchReaction = reaction with
                    {
                        Phase = LaunchReactionPhase.Bounce, Ticks = 1, GroundCrossed = false,
                    },
                };
            case LaunchReactionPhase.Bounce:
                if (reaction.GroundCrossed)
                    return GroundSlamSlide(fighter, reaction with
                    {
                        Phase = LaunchReactionPhase.LyingImpact, Ticks = 1, GroundCrossed = false,
                    }, profile.LieDownFrames, slam);
                FixedPoint vx = reaction.Ticks == 1 ? reaction.ImpactHorizontalVelocity : fighter.VelocityX;
                FixedPoint vy = fighter.VelocityY - profile.BounceGravity;
                FixedPoint y = fighter.PositionY + vy;
                bool crossed = vy < FixedPoint.Zero && y <= -slam.BounceEndDepth;
                return fighter with
                {
                    PositionX = fighter.PositionX + vx,
                    PositionY = y,
                    VelocityX = vx,
                    VelocityY = vy,
                    LaunchReaction = reaction with { Ticks = reaction.Ticks + 1, GroundCrossed = crossed },
                };
            case LaunchReactionPhase.LyingImpact:
                if (reaction.Ticks >= profile.LieImpactFrames)
                    return GroundSlamSlide(fighter, reaction with { Phase = LaunchReactionPhase.Lying, Ticks = 1 },
                        profile.LieDownFrames - profile.LieImpactFrames, slam);
                return GroundSlamSlide(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                    profile.LieDownFrames - reaction.Ticks, slam);
            case LaunchReactionPhase.Lying:
                if (reaction.Ticks >= profile.LieDownFrames - profile.LieImpactFrames)
                    return fighter with
                    {
                        LogicState = FighterLogicState.Wakeup,
                        PositionY = FixedPoint.Zero,
                        VelocityX = FixedPoint.Zero,
                        VelocityY = FixedPoint.Zero,
                        StunRemainingFrames = profile.WakeupFrames,
                        LandingKnockdownFrames = 0,
                        LandingWakeupFrames = 0,
                        HitLaunchGravity = null,
                        LaunchReaction = reaction with
                        {
                            Phase = LaunchReactionPhase.Wakeup, Ticks = 1, ImpactHorizontalVelocity = FixedPoint.Zero,
                        },
                    };
                return GroundSlamSlide(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                    profile.LieDownFrames - profile.LieImpactFrames - reaction.Ticks, slam);
            case LaunchReactionPhase.Wakeup:
                if (reaction.Ticks < profile.WakeupFrames)
                    return GroundSlamAtGround(fighter, reaction with { Ticks = reaction.Ticks + 1 },
                        profile.WakeupFrames - reaction.Ticks);
                return fighter with { LogicState = FighterLogicState.Standing, StunRemainingFrames = 0, LaunchReaction = null };
            default:
                throw new InvalidOperationException($"Unsupported ground slam phase {reaction.Phase}.");
        }
    }

    private static FighterState GroundSlamAir(FighterState fighter, LaunchReactionState reaction, FixedPoint velocityY) =>
        fighter with
        {
            LogicState = FighterLogicState.AirHitstun,
            PositionX = fighter.PositionX + fighter.VelocityX,
            PositionY = fighter.PositionY + velocityY,
            VelocityX = fighter.VelocityX,
            VelocityY = velocityY,
            StunRemainingFrames = 0,
            LandingKnockdownFrames = 0,
            LandingWakeupFrames = 0,
            LaunchReaction = reaction with { GroundCrossed = false },
        };

    private static FighterState GroundSlamAtGround(FighterState fighter, LaunchReactionState reaction, int remaining) =>
        fighter with
        {
            LogicState = reaction.LogicState,
            PositionY = FixedPoint.Zero,
            VelocityX = FixedPoint.Zero,
            VelocityY = FixedPoint.Zero,
            StunRemainingFrames = remaining,
            LandingKnockdownFrames = 0,
            LandingWakeupFrames = 0,
            HitLaunchGravity = null,
            LaunchReaction = reaction with { GroundCrossed = false },
        };

    private static FighterState GroundSlamSlide(FighterState fighter, LaunchReactionState reaction, int remaining,
        LaunchGroundSlam slam)
    {
        FixedPoint vx = fighter.VelocityX * slam.LyingHorizontalRetention;
        return fighter with
        {
            LogicState = FighterLogicState.Knockdown,
            PositionX = fighter.PositionX + vx,
            PositionY = FixedPoint.Zero,
            VelocityX = vx,
            VelocityY = FixedPoint.Zero,
            StunRemainingFrames = remaining,
            LandingKnockdownFrames = 0,
            LandingWakeupFrames = 0,
            HitLaunchGravity = null,
            LaunchReaction = reaction with { GroundCrossed = false, ImpactHorizontalVelocity = FixedPoint.Zero },
        };
    }

    internal static FighterState BeginGroundTech(FighterState fighter, LaunchReactionState reaction)
    {
        GroundTechProfile tech = reaction.Profile.GroundTech!;
        FighterState start = AtGround(fighter, reaction with { Phase = LaunchReactionPhase.Tech, Ticks = 1,
            GroundCrossed = false, TechInputTicks = 0 }, tech.DurationFrames);
        FixedPoint velocity = fighter.Facing == Facing.Right ? -tech.InitialSpeed : tech.InitialSpeed;
        return start with { PositionX = start.PositionX + velocity, VelocityX = velocity, RecoveryAfterHit = default };
    }

    private static FighterState AdvanceAir(FighterState fighter, LaunchReactionState reaction, FixedPoint velocityY)
    {
        FixedPoint y = fighter.PositionY + velocityY;
        bool groundCrossed = velocityY < FixedPoint.Zero && y <= FixedPoint.Zero;
        return fighter with
        {
            PositionX = fighter.PositionX + fighter.VelocityX,
            PositionY = groundCrossed ? FixedPoint.Zero : y,
            VelocityY = velocityY,
            LaunchReaction = reaction with { GroundCrossed = groundCrossed },
        };
    }

    private static FighterState AtGround(FighterState fighter, LaunchReactionState reaction, int remaining) => fighter with
    {
        LogicState = reaction.LogicState,
        PositionY = FixedPoint.Zero,
        VelocityX = FixedPoint.Zero,
        VelocityY = FixedPoint.Zero,
        StunRemainingFrames = remaining,
        LandingKnockdownFrames = 0,
        LandingWakeupFrames = 0,
        HitLaunchGravity = null,
        LaunchReaction = reaction,
    };
}
