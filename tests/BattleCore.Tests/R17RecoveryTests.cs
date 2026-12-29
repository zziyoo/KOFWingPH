using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public class R17RecoveryTests
{
    private const InputBits AB = InputBits.LightPunch | InputBits.LightKick;
    private static LaunchReactionProfile Profile(AirTechProfile? air = null, int? groundProtection = null,
        int postProtection = 0) =>
        new(2, 0, 4, 1, 10, 5, 3, 2, 1,
            groundTech: new GroundTechProfile(5, 10, 4, 2, NewKOF.BattleCore.Numerics.FixedPoint.FromFraction(9, 10),
                groundProtection, postProtection),
            airTech: air);

    private static (BattleSimulation Sim, BattleState State) Setup(AirTechProfile? air = null,
        LaunchReactionPhase phase = LaunchReactionPhase.Fall, int? groundProtection = null)
    {
        var roster = DemoRoster.CreateKaiVsRei();
        var fighter = FighterState.Create(0, 1000, -100, Facing.Right) with {
            LogicState = phase == LaunchReactionPhase.Tech ? FighterLogicState.Wakeup : FighterLogicState.AirHitstun,
            PositionY = phase == LaunchReactionPhase.Tech ? 0 : 60, VelocityY = phase == LaunchReactionPhase.Tech ? 0 : -2,
            StunRemainingFrames = phase == LaunchReactionPhase.Tech ? 9 : 0,
            HitLaunchGravity = phase == LaunchReactionPhase.Tech ? null : 1,
            LaunchReaction = new LaunchReactionState(Profile(air, groundProtection), phase, 1) };
        var state = new BattleState(2, [fighter, FighterState.Create(1, 1000, 100, Facing.Left)],
            BattleState.CurrentStateVersion);
        return (new BattleSimulation(roster), state);
    }

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits bits = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;

    private static AirTechProfile Air(int minimum = 0, int protection = 2, bool descending = false) =>
        new(AB, minimum, 20, 5, protection, 3, 2, 1, descending);

    [Fact]
    public void AirTechUsesExplicitPermissionAndReturnsToNormalAirborneState()
    {
        VerifyManualAirTech(false);
        VerifyManualAirTech(true);
    }

    private static void VerifyManualAirTech(bool playerRules)
    {
        var (sim, state) = Setup(Air());
        if (playerRules)
            sim = new BattleSimulation(new FightRoster(sim.Roster.Player1, sim.Roster.Player2, usePlayerRecoveryRules: true));
        var next = Step(sim, state, AB | InputBits.Right);
        Assert.Equal(default, next.Fighter(0).RecoveryAfterHit);
        Assert.Equal(LaunchReactionPhase.AirTech, next.Fighter(0).LaunchReaction?.Phase);
        Assert.Equal(3, next.Fighter(0).VelocityX.ToDouble());
        Assert.Equal(2, next.Fighter(0).VelocityY.ToDouble());
        Assert.Empty(next.Fighter(0).RecognitionState.Buffer);
        for (int i = 0; i < 5; i++) next = Step(sim, next);
        Assert.Null(next.Fighter(0).LaunchReaction);
        Assert.Equal(FighterLogicState.Airborne, next.Fighter(0).LogicState);
        Assert.Null(next.Fighter(0).HitLaunchGravity);
    }

    [Theory]
    [InlineData(false, 0, false)]
    [InlineData(true, 10, false)]
    [InlineData(true, 0, true)]
    public void AirTechRejectsMissingPermissionEarlyAndRisingInputs(bool allowed, int minimum, bool rising)
    {
        var (sim, state) = Setup(allowed ? Air(minimum, descending: true) : null);
        if (rising) state = new BattleState(state.Frame,
            [state.Fighter(0) with { VelocityY = 2 }, state.Fighter(1)], state.StateVersion);
        Assert.NotEqual(LaunchReactionPhase.AirTech, Step(sim, state, AB).Fighter(0).LaunchReaction?.Phase);
    }

    [Fact]
    public void HeldChordDoesNotRetriggerAndHitstopDoesNotAdvanceRecovery()
    {
        var (sim, state) = Setup(Air());
        state = new BattleState(state.Frame, [state.Fighter(0) with { HitstopRemainingFrames = 2 }, state.Fighter(1)], state.StateVersion);
        var next = Step(sim, state, AB);
        Assert.Equal(state.Fighter(0).LaunchReaction, next.Fighter(0).LaunchReaction);
        next = Step(sim, next, AB);
        next = Step(sim, next, AB);
        Assert.NotEqual(LaunchReactionPhase.AirTech, next.Fighter(0).LaunchReaction?.Phase);
        next = Step(sim, next);
        next = Step(sim, next, AB);
        Assert.Equal(LaunchReactionPhase.AirTech, next.Fighter(0).LaunchReaction?.Phase);
    }

    [Fact]
    public void AirTechSnapshotRestoresTheSameArc()
    {
        var (sim, state) = Setup(Air());
        var saved = Step(sim, state, AB | InputBits.Left);
        var restored = new BattleState(saved.Frame, saved.Fighters, saved.StateVersion);
        for (int i = 0; i < 20; i++)
        {
            saved = Step(sim, saved);
            restored = Step(sim, restored);
            Assert.Equal(saved.Fighters, restored.Fighters);
        }
    }

    [Fact]
    public void GroundProtectionCanBeZeroWithoutChangingLegacyDuration()
    {
        Assert.Null(Profile().GroundTech!.ProtectionFrames);
        Assert.Equal(0, Profile(groundProtection: 0).GroundTech!.ProtectionFrames);
        Assert.Throws<ArgumentOutOfRangeException>(() => Air(protection: 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => Profile(groundProtection: 11));
    }

    private static BattleState Threat(BattleState state) => new(state.Frame, state.Fighters,
        state.StateVersion, projectiles: [new ProjectileState(1, 1, DemoRoster.FireballType, DemoRoster.Fireball,
            state.Fighter(0).PositionX, state.Fighter(0).PositionY + 50, 0, 0, 90)], nextProjectileId: 2);

    [Fact]
    public void AirTechProtectionExpiresAndUnprotectedHitInterruptsRecovery()
    {
        var (sim, state) = Setup(Air(protection: 2));
        state = Step(sim, Threat(state), AB);
        Assert.Equal(1000, state.Fighter(0).Health);
        state = Step(sim, state);
        Assert.Equal(1000, state.Fighter(0).Health);
        state = Step(sim, state);
        Assert.Equal(960, state.Fighter(0).Health);
        Assert.Null(state.Fighter(0).LaunchReaction);
        Assert.Equal(FighterLogicState.AirHitstun, state.Fighter(0).LogicState);
    }

    [Fact]
    public void ExplicitZeroGroundProtectionAllowsHitDuringTech()
    {
        var (sim, state) = Setup(phase: LaunchReactionPhase.Tech, groundProtection: 0);
        state = Step(sim, Threat(state));
        Assert.Equal(960, state.Fighter(0).Health);
        Assert.Null(state.Fighter(0).LaunchReaction);
    }

    [Fact]
    public void PostRecoveryProtectionUsesAnUnfrozenClockAndCoversExactlyConfiguredTicks()
    {
        var (sim, state) = Setup(phase: LaunchReactionPhase.Tech);
        var f = state.Fighter(0) with { LaunchReaction = new LaunchReactionState(Profile(postProtection: 3),
            LaunchReactionPhase.Tech, 10), StunRemainingFrames = 1 };
        state = new BattleState(state.Frame, [f, state.Fighter(1)], state.StateVersion);
        state = Step(sim, state);
        Assert.Equal(3, state.Fighter(0).RecoveryProtectionRemainingFrames);
        state = new BattleState(state.Frame, [state.Fighter(0) with { HitstopRemainingFrames = 2 }, state.Fighter(1)], state.StateVersion);
        state = Step(sim, state); state = Step(sim, state);
        Assert.Equal(3, state.Fighter(0).RecoveryProtectionRemainingFrames);
        state = Threat(state);
        for (int i = 0; i < 3; i++)
        {
            state = Step(sim, state);
            Assert.Equal(1000, state.Fighter(0).Health);
        }
        Assert.Equal(0, state.Fighter(0).RecoveryProtectionRemainingFrames);
        state = Step(sim, state);
        Assert.Equal(960, state.Fighter(0).Health);
    }

    [Fact]
    public void GroundTechConsumesItsTriggerInsteadOfLeavingAnOldNormalQueued()
    {
        var (sim, state) = Setup();
        var fighter = state.Fighter(0) with { PositionY = 0,
            LaunchReaction = state.Fighter(0).LaunchReaction!.Value with { GroundCrossed = true } };
        state = new BattleState(state.Frame, [fighter, state.Fighter(1)], state.StateVersion);
        state = Step(sim, state, AB);
        Assert.Equal(LaunchReactionPhase.Tech, state.Fighter(0).LaunchReaction?.Phase);
        Assert.Empty(state.Fighter(0).RecognitionState.Buffer);
    }

    private const InputBits C = InputBits.HeavyPunch, D = InputBits.HeavyKick;

    private static (BattleSimulation Sim, BattleState State) BufferedTech(
        bool air, int? frames, InputBits techButtons = AB)
    {
        var fighter = new FighterDefinition("RecoveryProbe", [
            new CommandDefinition("AB", [], AB, priority: 5, exactButtons: true,
                matchHeldChord: true, chordWindowFrames: 2),
            new CommandDefinition("CD", [], C | D, priority: 5, exactButtons: true,
                matchHeldChord: true, chordWindowFrames: 2),
            new CommandDefinition("ABC", [], AB | C, priority: 10, exactButtons: true,
                rollingChordFrames: 4),
            new CommandDefinition("C", [], C, priority: 1, exactButtons: true, chordWindowFrames: 2)
        ], [
            new MoveDefinition("Roll", "AB", 1, 1, 1, actionBufferFrames: ActionBufferOptions.DefaultFrames),
            new MoveDefinition("Blow", "CD", 1, 1, 1, actionBufferFrames: ActionBufferOptions.DefaultFrames),
            new MoveDefinition("BurstChord", "ABC", 1, 1, 1, actionBufferFrames: ActionBufferOptions.DefaultFrames),
            new MoveDefinition("TapC", "C", 1, 1, 1, actionBufferFrames: ActionBufferOptions.DefaultFrames)
        ], useCommandPriority: true, useStandardActionBuffer: true);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter, frames));
        var launch = new LaunchReactionProfile(2, 0, 4, 1, 10, 5, 3, 2, 1,
            groundTech: new GroundTechProfile(5, 2, 1, 2, NewKOF.BattleCore.Numerics.FixedPoint.FromFraction(9, 10),
                buttons: techButtons),
            airTech: air ? new AirTechProfile(techButtons, 0, 1, 2, 1, 1, 0, 1) : null);
        var falling = FighterState.Create(0, 1000, -80, Facing.Right) with
        {
            LogicState = FighterLogicState.AirHitstun, PositionY = air ? 1 : 0, VelocityY = -1, HitLaunchGravity = 1,
            LaunchReaction = new LaunchReactionState(launch, LaunchReactionPhase.Fall, 1, GroundCrossed: !air)
        };
        return (sim, new BattleState(10, [falling, FighterState.Create(1, 1000, 80, Facing.Left)],
            BattleState.CurrentStateVersion));
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, 1)]
    [InlineData(true, 12)]
    public void OneTechGestureCannotAlsoLaunchADelayedDodge(bool air, int? frames)
    {
        var (sim, state) = BufferedTech(air, frames);
        var saved = Step(sim, state, AB);
        Assert.Equal(air ? LaunchReactionPhase.AirTech : LaunchReactionPhase.Tech, saved.Fighter(0).LaunchReaction?.Phase);
        var restored = new BattleState(saved.Frame, saved.Fighters, saved.StateVersion);
        for (int t = 1; t <= 18; t++)
        {
            // A genuine new AB after landing must still be recognized exactly once.
            var input = t == 10 ? AB : InputBits.None;
            saved = Step(sim, saved, input);
            restored = Step(sim, restored, input);
            Assert.Equal(saved.Fighters, restored.Fighters);
            Assert.Equal(t is >= 12 and < 15 ? "Roll" : null, saved.Fighter(0).MoveId);
        }
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(true, 0)]
    public void PostTechFreshButtonDoesNotCombineWithSpentEdgesForARollingBurst(bool air, int? frames)
    {
        var (sim, state) = BufferedTech(air, frames);
        state = Step(sim, state, AB);
        state = Step(sim, state);
        state = Step(sim, state);
        state = Step(sim, state, C);
        state = Step(sim, state);
        state = Step(sim, state);
        Assert.Equal("TapC", state.Fighter(0).MoveId);
    }

    [Theory]
    [InlineData(false, AB, "Roll")]
    [InlineData(true, C | D, "Blow")]
    [InlineData(false, AB | C, "BurstChord")]
    public void FreshPostTechChordsKeepNormalPriority(bool air, InputBits input, string expected)
    {
        var (sim, state) = BufferedTech(air, null);
        state = Step(sim, state, AB);
        for (int t = 0; t < 10; t++) state = Step(sim, state);
        state = Step(sim, state, input);
        state = Step(sim, state);
        state = Step(sim, state);
        Assert.Equal(expected, state.Fighter(0).MoveId);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AuthoredCdAirTechSpendsOnlyItsOwnChordAndKeepsWorldDirection(bool hitstop, bool mirror)
    {
        var (sim, initial) = BufferedTech(air: true, frames: null, techButtons: C | D);
        var fighter = initial.Fighter(0) with {
            PositionX = mirror ? 80 : -80, Facing = mirror ? Facing.Left : Facing.Right,
            HitstopRemainingFrames = hitstop ? 2 : 0
        };
        var opponent = FighterState.Create(1, 1000, mirror ? -80 : 80, mirror ? Facing.Right : Facing.Left);
        var state = new BattleState(initial.Frame, [fighter, opponent], initial.StateVersion,
            superPause: hitstop ? default : new SuperPauseState(1, 2, 0));
        // Press/release CD during the freeze: no tech then. A fresh CD on thaw is legal.
        state = Step(sim, state, C | D);
        state = Step(sim, state);
        Assert.Equal(fighter.LaunchReaction, state.Fighter(0).LaunchReaction);
        state = Step(sim, state, C | D | InputBits.Right);
        var tech = state.Fighter(0);
        Assert.Equal(LaunchReactionPhase.AirTech, tech.LaunchReaction?.Phase);
        Assert.Equal(1, tech.VelocityX.ToDouble());
        Assert.Equal(C | D, tech.RecognitionState.HeldAttacks);
        Assert.Equal(mirror ? CommandDirection.Back : CommandDirection.Forward,
            tech.RecognitionState.Directions[^1].Direction);
        for (int t = 0; t < 8; t++)
        {
            state = Step(sim, state);
            Assert.Null(state.Fighter(0).MoveId);
        }
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, 0)]
    public void NewChordDuringTechCanStillCompleteOnFirstControllableTick(bool air, int? frames)
    {
        var (sim, state) = BufferedTech(air, frames);
        state = Step(sim, state, AB);
        state = Step(sim, state, C | D);
        state = Step(sim, state);
        Assert.Null(state.Fighter(0).MoveId);
        state = Step(sim, state);
        Assert.Equal("Blow", state.Fighter(0).MoveId);
    }
}
