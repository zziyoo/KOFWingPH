using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// 阶段 32 共享运动合同：脚本空中运动的最后一个 tick 恰好到达 Y=0，仍保持逻辑空中资格与
/// 下降速度，落地动作只能由脚本在下一个有效 tick 显式转换（原版 1210 → 1215）。
/// </summary>
public sealed class Stage32AirBoundaryTests
{
    private const int Takeoff = 9;
    private const int Landing = 52;
    private const int Startup = 5;
    private const int Active = 25;
    private const int Recovery = 38;
    private const int Total = Startup + Active + Recovery;

    private static readonly FixedPoint Up = FixedPoint.FromFraction(21, 2);      // 10.5
    private static readonly FixedPoint Gravity = FixedPoint.FromFraction(1, 2);  // 0.5
    private static readonly FixedPoint Forward = FixedPoint.FromInt(6);
    private static readonly FixedPoint Retention = FixedPoint.FromFraction(9, 10);

    private static MoveAirMotion Flight => new(Takeoff, Landing, Forward, Up, Gravity, Retention);

    private static MoveDefinition FlightMove(MoveAirMotion? motion = null) =>
        new("Flight", "Flight", Startup, Active, Recovery, airMotion: motion ?? Flight);

    private static FighterDefinition Definition(params MoveDefinition[] moves) =>
        new("Flyer", [
            new CommandDefinition("Flight", [], InputBits.HeavyPunch),
            new CommandDefinition("Strike", [], InputBits.LightPunch),
            new CommandDefinition("Grab", [], InputBits.HeavyKick),
        ], moves);

    private static BattleSimulation Sim(FighterDefinition first, FighterDefinition? second = null) =>
        new(new FightRoster(first, second ?? Definition()));

    private static FighterState InFlight(FixedPoint x, int elapsed, FixedPoint y, FixedPoint velocityY,
        FixedPoint velocityX = default, bool authored = true, int hitstop = 0, int id = 0) =>
        FighterState.Create(id, 1000, 0, Facing.Right) with
        {
            PositionX = x,
            PositionY = y,
            VelocityX = velocityX,
            VelocityY = velocityY,
            LogicState = elapsed < Startup ? FighterLogicState.Startup
                : elapsed < Startup + Active ? FighterLogicState.Active : FighterLogicState.Recovery,
            MoveId = "Flight",
            MoveStartedFrame = 0,
            MoveElapsedFrames = elapsed,
            PhaseRemainingFrames = elapsed < Startup ? Startup - elapsed
                : elapsed < Startup + Active ? Startup + Active - elapsed : Total - elapsed,
            AuthoredAirMotion = authored,
            HitstopRemainingFrames = hitstop,
        };

    private static BattleState Scene(FighterState first, FighterState? second = null) =>
        new(0, [first, second ?? FighterState.Create(1, 1000, 600, Facing.Left)],
            BattleState.CurrentStateVersion);

    private static BattleState Step(BattleSimulation sim, BattleState state) =>
        sim.Step(state, FrameInput.Empty(state.Frame)).State;

    [Fact]
    public void AuthoredFlightContractAcceptsExactGroundTouchOnly()
    {
        // 2u == g·n：最后一个空中 tick 恰好 Y=0（原版 1210 的 F57）——合法。
        MoveAirMotion exact = Flight;
        Assert.Equal(Landing, exact.LandingFrame);
        Assert.True(exact.InFlight(Landing - 1));
        Assert.False(exact.InFlight(Landing));

        // 2u < g·n：在落地帧之前穿过地面（更早的空中 tick 就会出现负高度）——继续拒绝。
        Assert.Throws<ArgumentException>(() =>
            new MoveAirMotion(Takeoff, Landing, Forward, FixedPoint.FromFraction(41, 4), Gravity, Retention));

        // 2u > g·n：最后一个空中 tick 仍在地面之上，落地帧由脚本归零（弱版 1200 的既有行为）。
        Assert.NotNull(new MoveAirMotion(Takeoff, Landing, Forward, FixedPoint.FromFraction(43, 4), Gravity, Retention));

        // 负高度、提前触地等非法运动仍然逐项拒绝。
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MoveAirMotion(Takeoff, Landing, Forward, FixedPoint.Zero, Gravity, Retention));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MoveAirMotion(Takeoff, Landing, Forward, Up, FixedPoint.Zero, Retention));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MoveAirMotion(Landing, Landing, Forward, Up, Gravity, Retention));
    }

    [Fact]
    public void LastAirTickKeepsAirQualificationAndTheNextTickLands()
    {
        BattleSimulation sim = Sim(Definition(FlightMove()));
        BattleState state = Scene(InFlight(FixedPoint.FromInt(-400), 0, FixedPoint.Zero, FixedPoint.Zero));

        state = Step(sim, state); // elapsed 1
        Assert.Equal(1, state.Fighter(0).MoveElapsedFrames);
        // 起飞 tick：高度 = 上速，速度 = 初速。
        while (state.Fighter(0).MoveElapsedFrames < Takeoff)
            state = Step(sim, state);
        Assert.Equal(Takeoff, state.Fighter(0).MoveElapsedFrames);
        Assert.Equal(Up, state.Fighter(0).PositionY);
        Assert.Equal(Up, state.Fighter(0).VelocityY);
        Assert.Equal(Forward, state.Fighter(0).VelocityX);
        Assert.True(state.Fighter(0).AuthoredAirMotion);
        Assert.True(state.Fighter(0).IsAirborne);

        while (state.Fighter(0).MoveElapsedFrames < Landing - 2)
            state = Step(sim, state);
        FighterState at50 = state.Fighter(0);
        Assert.Equal(Landing - 2, at50.MoveElapsedFrames);
        Assert.Equal(Up, at50.PositionY);

        state = Step(sim, state);
        FighterState at51 = state.Fighter(0);
        Assert.Equal(Landing - 1, at51.MoveElapsedFrames);
        Assert.Equal(FighterLogicState.Recovery, at51.LogicState);
        Assert.Equal(FixedPoint.Zero, at51.PositionY);
        Assert.Equal(-Up, at51.VelocityY);              // 下降速度保留（原版 10.5）
        Assert.NotEqual(FixedPoint.Zero, at51.VelocityX);
        Assert.True(at51.AuthoredAirMotion);
        Assert.True(at51.IsAirborne);
        at51.Validate();                                // 边界状态必须可提交

        state = Step(sim, state);
        FighterState at52 = state.Fighter(0);
        Assert.Equal(Landing, at52.MoveElapsedFrames);
        Assert.Equal(FixedPoint.Zero, at52.PositionY);
        Assert.Equal(FixedPoint.Zero, at52.VelocityY);
        Assert.Equal(FixedPoint.Zero, at52.VelocityX);
        Assert.False(at52.AuthoredAirMotion);
        Assert.False(at52.IsAirborne);
        at52.Validate();

        while (state.Fighter(0).MoveElapsedFrames < Total - 1)
            state = Step(sim, state);
        Assert.Equal(FighterLogicState.Recovery, state.Fighter(0).LogicState);
        state = Step(sim, state);
        FighterState exited = state.Fighter(0);
        Assert.Equal(FighterLogicState.Standing, exited.LogicState);
        Assert.Null(exited.MoveId);
        Assert.False(exited.AuthoredAirMotion);
        Assert.False(exited.IsAirborne);
        exited.Validate();
    }

    [Fact]
    public void HitPauseOnTheGroundLevelBoundaryDoesNotLandEarly()
    {
        BattleSimulation sim = Sim(Definition(FlightMove()));
        BattleState state = Scene(InFlight(FixedPoint.FromInt(-400), Landing - 1, FixedPoint.Zero, -Up,
            FixedPoint.FromFraction(7, 100), hitstop: 2));

        for (int remaining = 2; remaining > 0; remaining--)
        {
            state = Step(sim, state);
            FighterState frozen = state.Fighter(0);
            Assert.Equal(Landing - 1, frozen.MoveElapsedFrames);
            Assert.Equal(FixedPoint.Zero, frozen.PositionY);
            Assert.Equal(-Up, frozen.VelocityY);
            Assert.True(frozen.AuthoredAirMotion);
            Assert.Equal(remaining - 1, frozen.HitstopRemainingFrames);
        }

        // 停顿结束后的第一个有效 tick 才执行脚本落地。
        state = Step(sim, state);
        Assert.Equal(Landing, state.Fighter(0).MoveElapsedFrames);
        Assert.False(state.Fighter(0).AuthoredAirMotion);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).VelocityY);
    }

    [Fact]
    public void GlobalPauseKeepsTheBoundaryTickAndItsClocks()
    {
        BattleSimulation sim = Sim(Definition(FlightMove()));
        BattleState boundary = Scene(InFlight(FixedPoint.FromInt(-400), Landing - 1, FixedPoint.Zero, -Up,
            FixedPoint.FromFraction(7, 100)));
        var paused = new BattleState(boundary.Frame, boundary.Fighters, BattleState.CurrentStateVersion,
            scriptedPause: new ScriptedPauseState(1, 1, IsActive: true));

        BattleState after = Step(sim, paused);
        FighterState held = after.Fighter(0);
        Assert.False(after.ScriptedPause.IsActive);
        Assert.Equal(Landing - 1, held.MoveElapsedFrames);
        Assert.Equal(FixedPoint.Zero, held.PositionY);
        Assert.Equal(-Up, held.VelocityY);
        Assert.True(held.AuthoredAirMotion);

        BattleState resumed = Step(sim, after);
        Assert.Equal(Landing, resumed.Fighter(0).MoveElapsedFrames);
        Assert.False(resumed.Fighter(0).AuthoredAirMotion);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BoundaryTickSelectsTheAirHitReaction(bool launch)
    {
        var strike = new MoveDefinition("Strike", "Strike", 1, 3, 2, attacks:
        [
            new AttackDefinition(offsetForward: FixedPoint.FromInt(30), offsetUp: FixedPoint.FromInt(60),
                halfWidth: FixedPoint.FromInt(60), halfHeight: FixedPoint.FromInt(80),
                damage: 10, hitstunFrames: 10, blockstunFrames: 10,
                launchVelocityX: launch ? FixedPoint.FromInt(2) : FixedPoint.Zero,
                launchVelocityY: launch ? FixedPoint.FromInt(10) : FixedPoint.Zero,
                knockdownFrames: launch ? 12 : 0, wakeupFrames: launch ? 8 : 0),
        ]);
        FighterDefinition attacker = Definition(strike);
        BattleSimulation sim = Sim(attacker, Definition(FlightMove()));
        FighterState striker = FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.Active,
            MoveId = "Strike",
            MoveStartedFrame = 0,
            MoveElapsedFrames = 1,
            PhaseRemainingFrames = 3,
        };
        BattleState state = sim.Step(
            new BattleState(0, [striker, InFlight(FixedPoint.FromInt(30), Landing - 2, Up, -(Up - Gravity),
                id: 1)],
                BattleState.CurrentStateVersion), FrameInput.Empty(0)).State;

        FighterState hit = state.Fighter(1);
        Assert.Equal(FighterLogicState.AirHitstun, hit.LogicState);
        Assert.Equal(990, hit.Health);
        Assert.False(hit.AuthoredAirMotion);
        hit.Validate();
        if (!launch)
        {
            Assert.Equal(FixedPoint.Zero, hit.PositionY);
            Assert.Equal(-Up, hit.VelocityY);           // 保留边界 tick 的下降速度
        }

        // 非击飞：下一帧由空中积分立即落地；击飞：按击飞轨迹继续抬升。
        BattleState landed = Step(sim, state);
        if (launch)
        {
            Assert.Equal(FighterLogicState.AirHitstun, landed.Fighter(1).LogicState);
            Assert.True(landed.Fighter(1).PositionY > FixedPoint.Zero);
        }
        else
        {
            Assert.True(landed.Fighter(1).LogicState is FighterLogicState.Knockdown or FighterLogicState.Standing);
            Assert.Equal(FixedPoint.Zero, landed.Fighter(1).PositionY);
        }
        Assert.False(landed.Fighter(1).AuthoredAirMotion);
        landed.Fighter(1).Validate();
    }

    [Fact]
    public void BoundaryTickIsNeitherPushedNorThrowable()
    {
        // 地面推挤：同位置在边界 tick 不触发，落地后的下一个 tick 才由地面求解器分开。
        BattleSimulation sim = Sim(Definition(FlightMove()), Definition(FlightMove()));
        FighterState flyer = InFlight(FixedPoint.FromInt(-20), Landing - 2, Up, -(Up - Gravity));
        FighterState other = FighterState.Create(1, 1000, 0, Facing.Left);
        BattleState state = Step(sim, Scene(flyer, other));
        Assert.Equal(Landing - 1, state.Fighter(0).MoveElapsedFrames);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.FromInt(-20), state.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.Zero, state.Fighter(1).PositionX);

        BattleState afterLanding = Step(sim, state);
        Assert.Equal(FixedPoint.Zero, afterLanding.Fighter(0).PositionY);
        Assert.NotEqual(FixedPoint.FromInt(-20), afterLanding.Fighter(0).PositionX);

        // 投技资格：边界 tick 的目标在地面坐标上，但逻辑仍是空中，不可被抓。
        var grab = new MoveDefinition("Grab", "Grab", 1, 3, 2, throws:
            [new ThrowDefinition("Tackle", FixedPoint.FromInt(80), techable: false)]);
        BattleSimulation grapple = Sim(Definition(grab), Definition(FlightMove()));
        FighterState thrower = FighterState.Create(0, 1000, -30, Facing.Right) with
        {
            LogicState = FighterLogicState.Active,
            MoveId = "Grab",
            MoveStartedFrame = 0,
            MoveElapsedFrames = 1,
            PhaseRemainingFrames = 3,
        };
        BattleStepResult thrown = grapple.Step(
            new BattleState(0, [thrower, InFlight(FixedPoint.Zero, Landing - 2, Up, -(Up - Gravity), id: 1)],
                BattleState.CurrentStateVersion), FrameInput.Empty(0));
        Assert.Equal(Landing - 1, thrown.State.Fighter(1).MoveElapsedFrames);
        Assert.Equal(FixedPoint.Zero, thrown.State.Fighter(1).PositionY);
        Assert.DoesNotContain(thrown.Events, e => e.Type == BattleEventType.ThrowHit);
        Assert.NotEqual(FighterLogicState.Knockdown, thrown.State.Fighter(1).LogicState);
        thrown.State.Fighter(1).Validate();
    }

    [Fact]
    public void BoundarySnapshotReplaysIdentically()
    {
        var strike = new MoveDefinition("Strike", "Strike", 1, 3, 2, attacks:
        [
            new AttackDefinition(FixedPoint.FromInt(30), FixedPoint.FromInt(60), FixedPoint.FromInt(60),
                FixedPoint.FromInt(80), damage: 10, hitstunFrames: 10, blockstunFrames: 10,
                launchVelocityX: FixedPoint.FromInt(2), launchVelocityY: FixedPoint.FromInt(10),
                knockdownFrames: 12, wakeupFrames: 8),
        ]);
        BattleSimulation sim = Sim(Definition(strike, FlightMove()), Definition(FlightMove()));
        FighterState striker = FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.Active,
            MoveId = "Strike",
            MoveStartedFrame = 0,
            MoveElapsedFrames = 1,
            PhaseRemainingFrames = 3,
        };
        BattleState boundary = new(0, [
            striker, InFlight(FixedPoint.FromInt(30), Landing - 2, Up, -(Up - Gravity),
                FixedPoint.FromFraction(7, 100), id: 1)], BattleState.CurrentStateVersion);

        BattleState first = boundary;
        BattleState second = boundary;
        for (int i = 0; i < 24; i++)
        {
            BattleStepResult left = sim.Step(first, FrameInput.Empty(first.Frame));
            BattleStepResult right = sim.Step(second, FrameInput.Empty(second.Frame));
            Assert.Equal(left.State.Fighter(0), right.State.Fighter(0));
            Assert.Equal(left.State.Fighter(1), right.State.Fighter(1));
            Assert.Equal(left.Events, right.Events);
            first = left.State;
            second = right.State;
        }

        Assert.Equal(24, first.Frame);
        Assert.False(first.Fighter(1).AuthoredAirMotion);
        first.Fighter(1).Validate();
    }

    [Fact]
    public void KnockoutOnTheBoundaryTickStaysValidAndFrozen()
    {
        var finisher = new MoveDefinition("Strike", "Strike", 1, 3, 2, attacks:
        [
            new AttackDefinition(FixedPoint.FromInt(30), FixedPoint.FromInt(60), FixedPoint.FromInt(60),
                FixedPoint.FromInt(80), damage: 5000, hitstunFrames: 10, blockstunFrames: 10),
        ]);
        BattleSimulation sim = Sim(Definition(finisher), Definition(FlightMove()));
        FighterState striker = FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.Active,
            MoveId = "Strike",
            MoveStartedFrame = 0,
            MoveElapsedFrames = 1,
            PhaseRemainingFrames = 3,
        };
        FighterState victim = InFlight(FixedPoint.FromInt(30), Landing - 2, Up, -(Up - Gravity), id: 1) with
        {
            Health = 100,
        };
        BattleState state = sim.Step(new BattleState(0, [striker, victim], BattleState.CurrentStateVersion),
            FrameInput.Empty(0)).State;

        Assert.True(state.Round.IsFinished);
        Assert.Equal(0, state.Fighter(1).Health);
        Assert.False(state.Fighter(1).AuthoredAirMotion);
        state.Fighter(1).Validate();

        BattleState frozen = Step(sim, state);
        Assert.Equal(state.Fighter(1), frozen.Fighter(1));
    }

    [Fact]
    public void OrdinaryJumpAndShortHopInvariantsAreUnchanged()
    {
        var roster = new FightRoster(Definition(), Definition());
        var sim = new BattleSimulation(roster);
        FighterState jumper = FighterState.Create(0, 1000, -300, Facing.Right) with
        {
            LogicState = FighterLogicState.PreJump,
            PhaseRemainingFrames = 1,
            UpHeldLastFrame = true,
        };
        BattleState state = new(0, [jumper, FighterState.Create(1, 1000, 600, Facing.Left)],
            BattleState.CurrentStateVersion);

        state = sim.Step(state, new FrameInput(0, InputBits.Up, InputBits.None)).State;
        Assert.Equal(FighterLogicState.Airborne, state.Fighter(0).LogicState);
        Assert.True(state.Fighter(0).PositionY > FixedPoint.Zero);
        Assert.True(state.Fighter(0).IsAirborne);
        Assert.False(state.Fighter(0).AuthoredAirMotion);

        int guard = 0;
        while (state.Fighter(0).LogicState == FighterLogicState.Airborne && guard++ < 200)
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).VelocityY);
        Assert.False(state.Fighter(0).IsAirborne);
        Assert.False(state.Fighter(0).AuthoredAirMotion);
    }

    [Fact]
    public void AuthoredMarkerIsRederivedFromTheRunningMove()
    {
        // 标记属于「当前招式实例的空中段」，不是角色本身：注入到非空中招式的陈旧标记
        // 必须在下一有效 tick 被清除，否则地面招式会被误判为空中资格。
        BattleSimulation sim = Sim(Definition(FlightMove(), new MoveDefinition("Strike", "Strike", 1, 3, 2)));
        FighterState stale = FighterState.Create(0, 1000, -200, Facing.Right) with
        {
            LogicState = FighterLogicState.Startup,
            MoveId = "Strike",
            MoveStartedFrame = 0,
            MoveElapsedFrames = 1,
            PhaseRemainingFrames = 1,
            AuthoredAirMotion = true,
        };
        Assert.True(stale.IsAirborne);              // 陈旧标记当前仍被当作逻辑空中
        stale.Validate();                           // 标记本身与招式内状态自洽

        BattleState state = Step(sim, Scene(stale));
        FighterState after = state.Fighter(0);
        Assert.Equal("Strike", after.MoveId);       // 未被换招，仍由同一实例驱动
        Assert.False(after.AuthoredAirMotion);
        Assert.False(after.IsAirborne);
        after.Validate();
    }

    [Fact]
    public void IllegalAirHitstunStatesRemainRejected()
    {
        // 地面坐标 + 垂直速度 0：地面受击误入空中受击的唯一特征，继续拒绝。
        Assert.Throws<InvalidOperationException>(() =>
            (FighterState.Create(0, 1000, 0, Facing.Right) with
            {
                LogicState = FighterLogicState.AirHitstun,
                PositionY = FixedPoint.Zero,
                VelocityY = FixedPoint.Zero,
            }).Validate());

        // 负高度一律非法（空中受击也必须贴地修正）。
        Assert.Throws<InvalidOperationException>(() =>
            (FighterState.Create(0, 1000, 0, Facing.Right) with
            {
                LogicState = FighterLogicState.AirHitstun,
                PositionY = -FixedPoint.One,
                VelocityY = -FixedPoint.One,
            }).Validate());

        // 下降的地面坐标状态只能出现在空中受击：地面状态不得携带垂直速度。
        Assert.Throws<InvalidOperationException>(() =>
            (FighterState.Create(0, 1000, 0, Facing.Right) with
            {
                LogicState = FighterLogicState.Standing,
                VelocityY = -FixedPoint.One,
            }).Validate());

        // 空中受击不得携带跳跃类型、地面摩擦或脚本空中标记。
        Assert.Throws<InvalidOperationException>(() =>
            (FighterState.Create(0, 1000, 0, Facing.Right) with
            {
                LogicState = FighterLogicState.AirHitstun,
                VelocityY = -FixedPoint.One,
                JumpKind = JumpKind.HighJump,
            }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (FighterState.Create(0, 1000, 0, Facing.Right) with
            {
                LogicState = FighterLogicState.AirHitstun,
                VelocityY = -FixedPoint.One,
                KnockbackFriction = FixedPoint.One,
            }).Validate());
        Assert.Throws<InvalidOperationException>(() =>
            (FighterState.Create(0, 1000, 0, Facing.Right) with
            {
                LogicState = FighterLogicState.AirHitstun,
                VelocityY = -FixedPoint.One,
                AuthoredAirMotion = true,
            }).Validate());

        // 带脚本击飞反应时，「已越过地面」由反应状态显式表达：显式越界后贴地下降合法，
        // 但仍不允许「越界」与几何高度不一致。
        var profile = new LaunchReactionProfile(2, FixedPoint.One, FixedPoint.FromInt(4),
            FixedPoint.One, lieDownFrames: 6, wakeupFrames: 3, riseFrames: 4, lieImpactFrames: 2,
            transitionGravitySteps: 1);
        (FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.AirHitstun,
            VelocityY = -FixedPoint.One,
            HitLaunchGravity = FixedPoint.One,
            LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Fall, 1, GroundCrossed: true),
        }).Validate();
        Assert.Throws<InvalidOperationException>(() =>
            (FighterState.Create(0, 1000, 0, Facing.Right) with
            {
                LogicState = FighterLogicState.AirHitstun,
                PositionY = FixedPoint.One,
                VelocityY = -FixedPoint.One,
                HitLaunchGravity = FixedPoint.One,
                LaunchReaction = new LaunchReactionState(profile, LaunchReactionPhase.Fall, 1, GroundCrossed: true),
            }).Validate());
    }

    [Fact]
    public void BoundaryAirHitstunSnapshotRestoresAndReplaysIdentically()
    {
        var strike = new MoveDefinition("Strike", "Strike", 1, 3, 2, attacks:
        [
            new AttackDefinition(offsetForward: FixedPoint.FromInt(30), offsetUp: FixedPoint.FromInt(60),
                halfWidth: FixedPoint.FromInt(60), halfHeight: FixedPoint.FromInt(80),
                damage: 10, hitstunFrames: 10, blockstunFrames: 10),
        ]);
        BattleSimulation sim = Sim(Definition(strike), Definition(FlightMove()));
        FighterState striker = FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.Active,
            MoveId = "Strike",
            MoveStartedFrame = 0,
            MoveElapsedFrames = 1,
            PhaseRemainingFrames = 3,
        };
        BattleState hit = sim.Step(new BattleState(0, [
            striker, InFlight(FixedPoint.FromInt(30), Landing - 2, Up, -(Up - Gravity), id: 1)],
            BattleState.CurrentStateVersion), FrameInput.Empty(0)).State;
        Assert.Equal(FighterLogicState.AirHitstun, hit.Fighter(1).LogicState);
        Assert.Equal(FixedPoint.Zero, hit.Fighter(1).PositionY);
        Assert.Equal(-Up, hit.Fighter(1).VelocityY);

        // 快照往返：从该边界受击状态新建权威状态必须通过校验，且后续逐帧一致。
        BattleState restored = new(hit.Frame, [hit.Fighter(0), hit.Fighter(1)], hit.StateVersion);
        BattleState original = hit;
        for (int i = 0; i < 8; i++)
        {
            original = Step(sim, original);
            restored = Step(sim, restored);
            Assert.Equal(original.Fighter(0), restored.Fighter(0));
            Assert.Equal(original.Fighter(1), restored.Fighter(1));
        }

        Assert.Equal(FixedPoint.Zero, restored.Fighter(1).PositionY);
        Assert.False(restored.Fighter(1).AuthoredAirMotion);
        restored.Fighter(1).Validate();
    }
}
