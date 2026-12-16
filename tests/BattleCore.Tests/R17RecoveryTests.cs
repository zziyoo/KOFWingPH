using NewKOF.BattleCore.Combat;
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
        var (sim, state) = Setup(Air());
        var next = Step(sim, state, AB | InputBits.Right);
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
}
