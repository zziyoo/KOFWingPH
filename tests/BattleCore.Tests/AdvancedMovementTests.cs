using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// MVP-D-Patch2：奔跑（66）、急退（44）与四种跳跃的共享内核行为。
/// 使用显式配置的测试角色，断言权威状态、位移与轨迹，而不是表现层。
/// </summary>
public class AdvancedMovementTests
{
    private static readonly AdvancedMovementDefinition Advanced = new(
        runForwardSpeed: FixedPoint.FromInt(4),
        runStartupFrames: 2,
        runStopFrames: 2,
        runMinimumFrames: 4,
        doubleTapWindowFrames: 10,
        backDashHorizontalSpeed: FixedPoint.FromInt(10),
        backDashVerticalSpeed: FixedPoint.FromInt(4),
        backDashGravity: FixedPoint.FromInt(1),
        backDashHorizontalRetention: FixedPoint.FromFraction(1, 2),
        backDashStartupFrames: 1,
        backDashLandingFrames: 2,
        downPrefixWindowFrames: 12,
        hyperJumpHorizontalMultiplier: FixedPoint.FromInt(2));

    private static FighterDefinition Basic(string id) => new(
        id,
        Array.Empty<CommandDefinition>(),
        Array.Empty<MoveDefinition>(),
        movement: new MovementDefinition(
            walkForwardSpeed: FixedPoint.FromInt(2),
            walkBackwardSpeed: FixedPoint.FromInt(1),
            preJumpFrames: FixedPoint.FromInt(3),
            shortHopInitialVelocity: FixedPoint.FromInt(4),
            highJumpInitialVelocity: FixedPoint.FromInt(8),
            jumpGravity: FixedPoint.FromInt(1),
            horizontalJumpSpeed: FixedPoint.FromInt(2),
            velocityBeforeGravity: false,
            advancedMovement: Advanced));

    private static BattleSimulation NewSim() => new(new FightRoster(Basic("A"), Basic("B")));

    private static BattleState Run(BattleState state, Func<int, InputBits> p1, int frames)
    {
        var sim = NewSim();
        for (int i = 0; i < frames; i++)
            state = sim.Step(state, new FrameInput(state.Frame, p1(state.Frame), InputBits.None)).State;
        return state;
    }

    private static InputBits ForwardOf(Facing facing) =>
        facing == Facing.Right ? InputBits.Right : InputBits.Left;

    // ─────────────────────────────────────────────────────────────
    // 奔跑
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void ForwardDoubleTap_EntersRunning_AndMovesAfterStartup()
    {
        Facing facing = Facing.Right;
        InputBits f = ForwardOf(facing);
        // 帧 0 按下、1 松开、2 再按下 → 帧 2 进入 Running（窗口 10）。
        BattleState state = Run(BattleState.CreateDefault(), frame => frame switch
        {
            0 => f,
            2 => f,
            _ => InputBits.None,
        }, 1);
        Assert.NotEqual(FighterLogicState.Running, state.Fighter(0).LogicState);

        state = Run(state, frame => frame switch
        {
            1 => InputBits.None,
            2 => f,
            _ => InputBits.None,
        }, 2);
        Assert.Equal(FighterLogicState.Running, state.Fighter(0).LogicState);
        Assert.Equal(0, state.Fighter(0).MovementTicks);
        FixedPoint entryX = state.Fighter(0).PositionX;

        // 起跑前 2 帧原地；第 3 帧（MovementTicks=2）开始按 runForwardSpeed 位移。
        state = Run(state, _ => f, 1);
        Assert.Equal(entryX, state.Fighter(0).PositionX);
        state = Run(state, _ => f, 1);
        Assert.Equal(entryX, state.Fighter(0).PositionX);
        state = Run(state, _ => f, 1);
        Assert.Equal(entryX + FixedPoint.FromInt(4), state.Fighter(0).PositionX);
        Assert.Equal(3, state.Fighter(0).MovementTicks);

        // 超过最短帧后松开前方向 → RunStop，随后恢复站立。
        state = Run(state, _ => f, 12);
        state = Run(state, _ => InputBits.None, 1);
        Assert.Equal(FighterLogicState.RunStop, state.Fighter(0).LogicState);
        state = Run(state, _ => InputBits.None, 3);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
        Assert.Equal(0, state.Fighter(0).MovementTicks);
    }

    [Fact]
    public void HoldingForward_WithoutSecondEdge_DoesNotRun()
    {
        BattleState state = Run(BattleState.CreateDefault(), _ => InputBits.Right, 40);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
        Assert.Equal(FixedPoint.FromInt(80), state.Fighter(0).PositionX - FixedPoint.FromInt(-120));
    }

    [Fact]
    public void DoubleTap_OutsideWindow_DoesNotRun()
    {
        // 帧 0 按下、帧 15 再按下：超过 10 帧窗口。
        BattleState state = Run(BattleState.CreateDefault(), frame => frame is 0 or 15
            ? InputBits.Right : InputBits.None, 16);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
    }

    [Fact]
    public void RunStops_OnlyAfterMinimumFrames()
    {
        InputBits f = InputBits.Right;
        BattleState state = Run(BattleState.CreateDefault(), frame => frame switch
        {
            0 => f,
            2 => f,
            _ => InputBits.None,
        }, 3);
        Assert.Equal(FighterLogicState.Running, state.Fighter(0).LogicState);

        // 最短帧未到：松开前方向仍保持 Running。
        state = Run(state, _ => InputBits.None, 4);
        Assert.Equal(FighterLogicState.Running, state.Fighter(0).LogicState);
        state = Run(state, _ => InputBits.None, 1);
        Assert.Equal(FighterLogicState.RunStop, state.Fighter(0).LogicState);
    }

    // ─────────────────────────────────────────────────────────────
    // 急退
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void BackDoubleTap_EntersBackDash_RisesAndLands()
    {
        InputBits b = InputBits.Left;
        BattleState state = Run(BattleState.CreateDefault(), frame => frame switch
        {
            0 => b,
            2 => b,
            _ => InputBits.None,
        }, 3);
        Assert.Equal(FighterLogicState.BackDash, state.Fighter(0).LogicState);
        FixedPoint startX = state.Fighter(0).PositionX;
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).PositionY);
        Assert.False(state.Fighter(0).IsAirborne); // 贴地启动帧仍按地面资格（可被投）

        // 贴地启动帧：MovementTicks=0 不位移。
        state = Run(state, _ => InputBits.None, 1);
        Assert.Equal(FighterLogicState.BackDash, state.Fighter(0).LogicState);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).PositionY);

        // 下一帧起跳：VelSet(-10, +4)。
        state = Run(state, _ => InputBits.None, 1);
        Assert.Equal(FighterLogicState.BackDash, state.Fighter(0).LogicState);
        Assert.Equal(startX - FixedPoint.FromInt(10), state.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(4), state.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.FromInt(4), state.Fighter(0).VelocityY);
        Assert.True(state.Fighter(0).IsAirborne); // 离地后按空中资格（不可被地面投）

        // 之后每帧重力 +1、水平 ×0.5。
        state = Run(state, _ => InputBits.None, 1);
        Assert.Equal(startX - FixedPoint.FromInt(15), state.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(7), state.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.FromInt(3), state.Fighter(0).VelocityY);

        // 继续下落直至落地 → BackDashLanding → Standing。
        state = Run(state, _ => InputBits.None, 7);
        Assert.Equal(FighterLogicState.BackDashLanding, state.Fighter(0).LogicState);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).PositionY);
        state = Run(state, _ => InputBits.None, 3);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
    }

    [Fact]
    public void BackDash_IsNotRepeatableWhileActive()
    {
        InputBits b = InputBits.Left;
        BattleState state = Run(BattleState.CreateDefault(), frame => frame switch
        {
            0 => b,
            2 => b,
            _ => InputBits.None,
        }, 3);
        Assert.Equal(FighterLogicState.BackDash, state.Fighter(0).LogicState);
        BattleState after = Run(state, _ => InputBits.None, 3);
        Assert.Equal(FighterLogicState.BackDash, after.Fighter(0).LogicState);
    }

    // ─────────────────────────────────────────────────────────────
    // 四种跳跃
    // ─────────────────────────────────────────────────────────────

    private static FighterState Launch(Func<int, InputBits> input, int frames)
    {
        BattleState state = Run(BattleState.CreateDefault(), input, frames);
        return state.Fighter(0);
    }

    [Fact]
    public void FourJumpTypes_AreDistinct()
    {
        // 普通跳：持续按住上 → HighJump，vy 8，vx 2。
        FighterState normal = Launch(_ => InputBits.Up, 4);
        Assert.Equal(FighterLogicState.Airborne, normal.LogicState);
        Assert.Equal(JumpKind.HighJump, normal.JumpKind);
        Assert.Equal(FixedPoint.FromInt(8), normal.VelocityY + FixedPoint.FromInt(1)); // 起跳帧已施加重力
        Assert.Equal(FixedPoint.Zero, normal.VelocityX);

        // 小跳：短按上（预备窗口内松开）→ ShortHop，vy 4。
        FighterState hop = Launch(frame => frame == 0 ? InputBits.Up : InputBits.None, 4);
        Assert.Equal(JumpKind.ShortHop, hop.JumpKind);
        Assert.Equal(FixedPoint.FromInt(4), hop.VelocityY + FixedPoint.FromInt(1));

        // 小影跳：下预输入 + 短按上 + 前方向 → HyperHop，水平 ×2。
        FighterState hyperHop = Launch(frame => frame switch
        {
            0 => InputBits.Down,
            1 => InputBits.Up | InputBits.Right,
            2 => InputBits.Right,
            3 => InputBits.Right,
            _ => InputBits.Right,
        }, 5);
        Assert.Equal(JumpKind.HyperHop, hyperHop.JumpKind);
        Assert.Equal(FixedPoint.FromInt(4), hyperHop.VelocityX);

        // 大影跳：下预输入 + 持续按住上 + 前方向 → SuperJump，vy 8、水平 ×2。
        FighterState super = Launch(frame => frame == 0 ? InputBits.Down : InputBits.Up | InputBits.Right, 5);
        Assert.Equal(JumpKind.SuperJump, super.JumpKind);
        Assert.Equal(FixedPoint.FromInt(4), super.VelocityX);
        Assert.Equal(FixedPoint.FromInt(8), super.VelocityY + FixedPoint.FromInt(1));
    }

    [Fact]
    public void DownPrefix_Expires()
    {
        // 下方向在帧 14 才起跳：超过 12 帧窗口 → 普通小跳而不是小影跳。
        // （起跳末帧只按住前方向，因此按原版规则是松开上 → State 55 小跳。）
        FighterState late = Launch(frame => frame == 0 ? InputBits.Down
            : frame == 14 ? InputBits.Up | InputBits.Right : InputBits.Right, 18);
        Assert.Equal(JumpKind.ShortHop, late.JumpKind);
    }

    [Fact]
    public void RunLinkedJump_IsHyper()
    {
        InputBits f = InputBits.Right;
        BattleState state = Run(BattleState.CreateDefault(), frame => frame switch
        {
            0 => f,
            2 => f,
            _ => InputBits.None,
        }, 3);
        Assert.Equal(FighterLogicState.Running, state.Fighter(0).LogicState);

        // 奔跑中按住上 → 影跳资格；持续按住 → 大影跳。
        state = Run(state, _ => InputBits.Up | f, 4);
        FighterState fighter = state.Fighter(0);
        Assert.Equal(FighterLogicState.Airborne, fighter.LogicState);
        Assert.Equal(JumpKind.SuperJump, fighter.JumpKind);
        Assert.Equal(FixedPoint.FromInt(4), fighter.VelocityX);
    }

    // ─────────────────────────────────────────────────────────────
    // 合法性
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void AdvancedStates_RequireAdvancedConfiguration()
    {
        var plain = new FighterDefinition("Plain", Array.Empty<CommandDefinition>(),
            Array.Empty<MoveDefinition>(), movement: new MovementDefinition(
                FixedPoint.FromInt(2), FixedPoint.FromInt(1), FixedPoint.FromInt(3),
                FixedPoint.FromInt(4), FixedPoint.FromInt(8), FixedPoint.FromInt(1), FixedPoint.FromInt(2)));
        var fighter = FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.Running,
        };
        Assert.Throws<InvalidOperationException>(() => FighterStateMachine.Tick(
            fighter.LogicState, null, 0, new RelativeInput(true, false, false, false, InputBits.None),
            RecognitionState.Empty, plain, 0));
    }

    [Fact]
    public void MovementTicks_AreRejectedOutsideMovementStates()
    {
        var fighter = FighterState.Create(0, 1000, 0, Facing.Right) with { MovementTicks = 1 };
        Assert.Throws<InvalidOperationException>(fighter.Validate);
    }

    /// <summary>真实的 MVP-D 默认 Terry 配置必须携带并执行原版奔跑/急退/影跳参数。</summary>
    [Fact]
    public void TerryProfile_LoadsAdvancedMovement_AndRuns()
    {
        string root = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string path = Path.Combine(root, "data", "characters", "terry98-mvp-d-default", "default.fighter.json");
        FighterDefinition terry = NewKOF.BattleCore.Data.FighterDataLoader.Load(
            File.ReadAllText(path), path);
        AdvancedMovementDefinition advanced = Assert.IsType<AdvancedMovementDefinition>(
            terry.Movement.AdvancedMovement);
        Assert.Equal(FixedPoint.FromFraction(1573, 256), advanced.RunForwardSpeed);

        var sim = new BattleSimulation(new FightRoster(terry, Basic("B")));
        BattleState state = BattleState.CreateDefault();
        InputBits[] inputs = { InputBits.Right, InputBits.None, InputBits.Right };
        for (int i = 0; i < inputs.Length; i++)
            state = sim.Step(state, new FrameInput(state.Frame, inputs[i], InputBits.None)).State;
        Assert.Equal(FighterLogicState.Running, state.Fighter(0).LogicState);

        // 起跑 3 帧后按 6.14453125 位移。
        FixedPoint before = state.Fighter(0).PositionX;
        for (int i = 0; i < 3; i++)
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.Right, InputBits.None)).State;
        Assert.Equal(before, state.Fighter(0).PositionX);
        state = sim.Step(state, new FrameInput(state.Frame, InputBits.Right, InputBits.None)).State;
        Assert.Equal(before + advanced.RunForwardSpeed, state.Fighter(0).PositionX);

        // 奔跑中按住上 → 大影跳；水平速度 = jump.fwd(3.5) × 1.5。
        for (int i = 0; i < 6; i++)
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.Up | InputBits.Right, InputBits.None)).State;
        FighterState jumped = state.Fighter(0);
        Assert.Equal(JumpKind.SuperJump, jumped.JumpKind);
        Assert.Equal(FixedPoint.FromFraction(21, 4), jumped.VelocityX);
    }

    private static FighterDefinition Attacker(bool launch) => new(
        "Attacker",
        new[]
        {
            new CommandDefinition("Attack", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 9),
        },
        new[]
        {
            new MoveDefinition("AttackerPunch", "Attack",
                startupFrames: 1, activeFrames: 6, recoveryFrames: 1,
                allowedFrom: MoveAllowedStates.GroundIdle,
                attacks: new[]
                {
                    new AttackDefinition(
                        offsetForward: FixedPoint.FromInt(180), offsetUp: FixedPoint.FromInt(40),
                        halfWidth: FixedPoint.FromInt(260), halfHeight: FixedPoint.FromInt(80),
                        height: AttackHeight.Mid, damage: 10, hitstunFrames: 30, blockstunFrames: 10,
                        launchVelocityX: launch ? FixedPoint.FromInt(2) : default,
                        launchVelocityY: launch ? FixedPoint.FromInt(4) : default,
                        knockdownFrames: launch ? 10 : 0,
                        wakeupFrames: launch ? 5 : 0,
                        hitstopFrames: 0),
                }),
        },
        movement: new MovementDefinition(
            walkForwardSpeed: FixedPoint.FromInt(2), walkBackwardSpeed: FixedPoint.FromInt(1),
            preJumpFrames: FixedPoint.FromInt(3), shortHopInitialVelocity: FixedPoint.FromInt(4),
            highJumpInitialVelocity: FixedPoint.FromInt(8), jumpGravity: FixedPoint.FromInt(1),
            horizontalJumpSpeed: FixedPoint.FromInt(2)));

    [Fact]
    public void RunningHit_TransitionsToHitstun_AndClearsMovementClock()
    {
        var sim = new BattleSimulation(new FightRoster(Basic("A"), Attacker(launch: false)));
        BattleState state = BattleState.CreateDefault();
        var p1 = new Func<int, InputBits>(frame => frame is 0 or 2 or >= 3 ? InputBits.Right : InputBits.None);
        var p2 = new Func<int, InputBits>(frame => frame == 4 ? InputBits.HeavyPunch : InputBits.None);
        bool sawRunning = false;
        bool sawHitstun = false;
        for (int frame = 0; frame < 40; frame++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, p1(state.Frame), p2(state.Frame))).State;
            FighterState fighter = state.Fighter(0);
            sawRunning |= fighter.LogicState == FighterLogicState.Running;
            if (fighter.LogicState == FighterLogicState.Hitstun)
            {
                sawHitstun = true;
                Assert.Equal(0, fighter.MovementTicks);
                Assert.False(fighter.JumpHyper);
            }
        }
        Assert.True(sawRunning);
        Assert.True(sawHitstun);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
    }

    [Fact]
    public void BackDashHit_TransitionsToAirHitstun_KnockdownWakeup()
    {
        var sim = new BattleSimulation(new FightRoster(Basic("A"), Attacker(launch: true)));
        BattleState state = BattleState.CreateDefault();
        var p1 = new Func<int, InputBits>(frame => frame is 0 or 2 ? InputBits.Left : InputBits.None);
        var p2 = new Func<int, InputBits>(frame => frame == 6 ? InputBits.HeavyPunch : InputBits.None);
        bool sawBackDash = false;
        bool sawAirHitstun = false;
        bool sawKnockdown = false;
        bool sawWakeup = false;
        for (int frame = 0; frame < 120; frame++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, p1(state.Frame), p2(state.Frame))).State;
            FighterState fighter = state.Fighter(0);
            sawBackDash |= fighter.LogicState == FighterLogicState.BackDash;
            sawAirHitstun |= fighter.LogicState == FighterLogicState.AirHitstun;
            sawKnockdown |= fighter.LogicState == FighterLogicState.Knockdown;
            sawWakeup |= fighter.LogicState == FighterLogicState.Wakeup;
        }
        Assert.True(sawBackDash);
        Assert.True(sawAirHitstun);
        Assert.True(sawKnockdown);
        Assert.True(sawWakeup);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
    }

    [Fact]
    public void TerryProfile_BackDash_RisesAndLandsWithoutValidationFailure()
    {
        string root = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string path = Path.Combine(root, "data", "characters", "terry98-mvp-d-default", "default.fighter.json");
        FighterDefinition terry = NewKOF.BattleCore.Data.FighterDataLoader.Load(
            File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(terry, Basic("B")));
        BattleState state = BattleState.CreateDefault();
        InputBits[] taps = { InputBits.Left, InputBits.None, InputBits.Left };
        foreach (InputBits tap in taps)
            state = sim.Step(state, new FrameInput(state.Frame, tap, InputBits.None)).State;
        Assert.Equal(FighterLogicState.BackDash, state.Fighter(0).LogicState);

        FixedPoint maxY = FixedPoint.Zero;
        bool landed = false;
        for (int i = 0; i < 40; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            FighterState fighter = state.Fighter(0);
            if (fighter.PositionY > maxY)
                maxY = fighter.PositionY;
            if (fighter.LogicState == FighterLogicState.BackDashLanding)
                landed = true;
        }
        Assert.True(landed);
        Assert.True(maxY > FixedPoint.FromInt(5));
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
        Assert.True(state.Fighter(0).PositionX < FixedPoint.FromInt(-120));
    }

    public static TheoryData<string> TerryMvpProfiles => new()
    {
        Path.Combine("data", "characters", "terry98-mvp-d-default", "default.fighter.json"),
        Path.Combine("data", "characters", "terry98-mvp-d-mode1", "mode1.fighter.json"),
        Path.Combine("data", "characters", "terry98-mvp-d-mode2", "mode2.fighter.json"),
    };

    private static int CountTerryBackDashes(FighterDefinition terry, int seat, Func<int, InputBits> input, int frames = 120)
    {
        var sim = new BattleSimulation(new FightRoster(terry, terry));
        BattleState state = BattleState.CreateDefault();
        FighterLogicState previous = state.Fighter(seat).LogicState;
        int dashes = 0;
        for (int f = 0; f < frames; f++)
        {
            InputBits bits = input(f);
            state = sim.Step(state, new FrameInput(state.Frame,
                seat == 0 ? bits : InputBits.None, seat == 1 ? bits : InputBits.None)).State;
            FighterLogicState current = state.Fighter(seat).LogicState;
            if (current == FighterLogicState.BackDash && previous != FighterLogicState.BackDash)
                dashes++;
            previous = current;
        }
        Assert.Equal(FighterLogicState.Standing, state.Fighter(seat).LogicState);
        Assert.Equal(0, state.Fighter(seat).RecoveryInput?.CompletedAt ?? 0);
        return dashes;
    }

    [Theory]
    [MemberData(nameof(TerryMvpProfiles))]
    public void TerryBackDash_ThreeTapsBackDashOnce_Repeat44BackDashesAgain(string relative)
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", relative));
        FighterDefinition terry = NewKOF.BattleCore.Data.FighterDataLoader.Load(File.ReadAllText(path), path);

        foreach (int seat in new[] { 0, 1 })
        {
            InputBits back = seat == 0 ? InputBits.Left : InputBits.Right;
            foreach (int gap in new[] { 3, 5 })
            {
                // 4 -> 4 -> 4: first 44 dashes once; the lone third 4 must not pair with tap 2.
                Assert.Equal(1, CountTerryBackDashes(terry, seat,
                    f => f == 0 || f == gap || f == 2 * gap ? back : InputBits.None));

                // 44 followed by another complete 44 (four taps total): two backdashes.
                Assert.Equal(2, CountTerryBackDashes(terry, seat,
                    f => f % gap == 0 && f <= 3 * gap ? back : InputBits.None));

                // 44 from standing, then another fresh 44 well after landing: two backdashes.
                Assert.Equal(2, CountTerryBackDashes(terry, seat,
                    f => f is 0 or 60 || f == gap || f == 60 + gap ? back : InputBits.None));
            }
        }
    }

    [Fact]
    public void TerryBackDash_LoneExtraBackTapDuringRecoveryDoesNotOverwriteOrDuplicateQueued44()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string path = Path.Combine(root, "data", "characters", "terry98-mvp-d-default", "default.fighter.json");
        FighterDefinition terry = NewKOF.BattleCore.Data.FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(terry, terry));
        BattleState state = BattleState.CreateDefault();
        // 5C move at f=0, then 44 at f=5 and f=8, then a lone extra 4 at f=11 during move recovery.
        var inputByFrame = new Dictionary<int, InputBits>
        {
            [0] = InputBits.HeavyPunch,
            [5] = InputBits.Left,
            [8] = InputBits.Left,
            [11] = InputBits.Left,
        };
        int dashes = 0;
        var previous = state.Fighter(0).LogicState;
        for (int f = 0; f < 100; f++)
        {
            InputBits bits = inputByFrame.GetValueOrDefault(f);
            state = sim.Step(state, new FrameInput(state.Frame, bits, InputBits.None)).State;
            FighterState p = state.Fighter(0);
            if (p.LogicState == FighterLogicState.BackDash && previous != FighterLogicState.BackDash)
                dashes++;
            previous = p.LogicState;
        }
        Assert.Equal(1, dashes);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
    }

    // ─────────────────────────────────────────────────────────────
    // E0-11：快速 268/248 的水平起跳意图
    // ─────────────────────────────────────────────────────────────

    private static readonly AdvancedMovementDefinition Buffered = new(
        runForwardSpeed: FixedPoint.FromInt(4),
        runStartupFrames: 2,
        runStopFrames: 2,
        runMinimumFrames: 4,
        doubleTapWindowFrames: 10,
        backDashHorizontalSpeed: FixedPoint.FromInt(10),
        backDashVerticalSpeed: FixedPoint.FromInt(4),
        backDashGravity: FixedPoint.FromInt(1),
        backDashHorizontalRetention: FixedPoint.FromFraction(1, 2),
        backDashStartupFrames: 1,
        backDashLandingFrames: 2,
        downPrefixWindowFrames: 12,
        hyperJumpHorizontalMultiplier: FixedPoint.FromInt(2),
        jumpDirectionBufferFrames: 6);

    private static FighterDefinition BufferedFighter(string id) => new(
        id,
        Array.Empty<CommandDefinition>(),
        Array.Empty<MoveDefinition>(),
        movement: new MovementDefinition(
            walkForwardSpeed: FixedPoint.FromInt(2),
            walkBackwardSpeed: FixedPoint.FromInt(1),
            preJumpFrames: FixedPoint.FromInt(3),
            shortHopInitialVelocity: FixedPoint.FromInt(4),
            highJumpInitialVelocity: FixedPoint.FromInt(8),
            jumpGravity: FixedPoint.FromInt(1),
            horizontalJumpSpeed: FixedPoint.FromInt(2),
            velocityBeforeGravity: false,
            advancedMovement: Buffered));

    private static FighterState RunJumpInput(AdvancedMovementDefinition advanced, InputBits[] inputs,
        bool secondSeat = false)
    {
        FighterDefinition fighter = advanced.JumpDirectionBufferFrames > 0
            ? BufferedFighter("A") : Basic("A");
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = BattleState.CreateDefault();
        for (int i = 0; i < inputs.Length; i++)
        {
            state = sim.Step(state, new FrameInput(state.Frame,
                secondSeat ? InputBits.None : inputs[i],
                secondSeat ? inputs[i] : InputBits.None)).State;
        }
        return state.Fighter(secondSeat ? 1 : 0);
    }

    [Fact]
    public void Fast268_RetainsForwardJumpIntent()
    {
        // 2 → 6 → 8：水平键在起跳帧前已松开，但窗口内的前按下边沿仍生效。
        InputBits[] inputs =
        {
            InputBits.Down, InputBits.Right,
            InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up,
        };
        FighterState fighter = RunJumpInput(Buffered, inputs);
        Assert.Equal(FighterLogicState.Airborne, fighter.LogicState);
        Assert.Equal(JumpKind.SuperJump, fighter.JumpKind);
        Assert.Equal(FixedPoint.FromInt(4), fighter.VelocityX); // 2 × 影跳倍率 2
        Assert.True(fighter.VelocityY > FixedPoint.Zero);
    }

    [Fact]
    public void Fast248_RetainsBackJumpIntent()
    {
        InputBits[] inputs =
        {
            InputBits.Down, InputBits.Left,
            InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up,
        };
        FighterState fighter = RunJumpInput(Buffered, inputs);
        Assert.Equal(JumpKind.SuperJump, fighter.JumpKind);
        Assert.Equal(FixedPoint.FromInt(-4), fighter.VelocityX);
    }

    [Fact]
    public void PlainUpJump_StaysVertical()
    {
        InputBits[] inputs = { InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up };
        FighterState fighter = RunJumpInput(Buffered, inputs);
        Assert.Equal(JumpKind.HighJump, fighter.JumpKind);
        Assert.Equal(FixedPoint.Zero, fighter.VelocityX);
    }

    [Fact]
    public void ExpiredHorizontalPress_DoesNotBendVerticalJump()
    {
        InputBits[] inputs =
        {
            InputBits.Right, InputBits.None, InputBits.None, InputBits.None, InputBits.None,
            InputBits.None, InputBits.None, InputBits.None, InputBits.None, InputBits.None,
            InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up,
        };
        FighterState fighter = RunJumpInput(Buffered, inputs);
        Assert.Equal(JumpKind.HighJump, fighter.JumpKind);
        Assert.Equal(FixedPoint.Zero, fighter.VelocityX);
    }

    [Fact]
    public void WithoutBufferConfig_Fast268KeepsOriginalVerticalBehavior()
    {
        // 固定原版研究配置（窗口 0）不做方向回退：保持只读起跳帧方向的旧行为。
        InputBits[] inputs =
        {
            InputBits.Down, InputBits.Right,
            InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up,
        };
        FighterState fighter = RunJumpInput(Advanced, inputs);
        Assert.Equal(JumpKind.SuperJump, fighter.JumpKind);
        Assert.Equal(FixedPoint.Zero, fighter.VelocityX);
    }

    [Fact]
    public void P2Mirror_Fast248_RetainsWorldLeftJumpIntent()
    {
        // P2 朝左：相对前 = 左。快速 2 → 4 → 8 应保留世界向左的水平速度。
        InputBits[] inputs =
        {
            InputBits.Down, InputBits.Left,
            InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up, InputBits.Up,
        };
        FighterState fighter = RunJumpInput(Buffered, inputs, secondSeat: true);
        Assert.Equal(Facing.Left, fighter.Facing);
        Assert.Equal(JumpKind.SuperJump, fighter.JumpKind);
        Assert.Equal(FixedPoint.FromInt(-4), fighter.VelocityX);
    }
}
