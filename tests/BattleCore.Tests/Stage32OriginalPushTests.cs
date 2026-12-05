using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// 阶段 32：原版 Clsn3/Clsn2 推挤与标准跳跃积分次序的<b>可选</b>兼容能力。
///
/// <para>默认配置（两位角色都未配置 <see cref="FighterDefinition.OriginalPush"/>、
/// <see cref="MovementDefinition.VelocityBeforeGravity"/> 为 false）必须逐位保持
/// D69/D73/D94 行为；只有双方都配置原版推挤时整场才切换规则。</para>
/// </summary>
public class Stage32OriginalPushTests
{
    private const int Height = 60;

    private static GroundBodyWidths Ground => new(FixedPoint.FromInt(15), FixedPoint.FromInt(16));
    private static GroundBodyWidths Air => new(FixedPoint.FromInt(11), FixedPoint.FromInt(12));

    private static MovementDefinition Movement(bool velocityBeforeGravity = false) => new(
        walkForwardSpeed: FixedPoint.FromInt(2),
        walkBackwardSpeed: FixedPoint.FromFraction(3, 2),
        preJumpFrames: FixedPoint.FromInt(3),
        shortHopInitialVelocity: FixedPoint.FromInt(4),
        highJumpInitialVelocity: FixedPoint.FromFraction(13, 2),
        jumpGravity: FixedPoint.FromFraction(1, 2),
        horizontalJumpSpeed: FixedPoint.FromInt(3),
        velocityBeforeGravity: velocityBeforeGravity);

    private static FighterDefinition Fighter(
        string id,
        bool originalPush = true,
        MovementDefinition? movement = null,
        IReadOnlyList<MoveDefinition>? moves = null,
        IReadOnlyList<CommandDefinition>? commands = null) =>
        new(id, commands ?? Array.Empty<CommandDefinition>(), moves ?? Array.Empty<MoveDefinition>(),
            movement ?? Movement(), groundBodyWidths: Ground, airBodyWidths: Air,
            originalPush: originalPush ? new OriginalPushDefinition(FixedPoint.FromInt(Height)) : null);

    private static BattleState Duel(FighterState p1, FighterState p2) =>
        new(0, new[] { p1, p2 }, BattleState.CreateDefault().StateVersion);

    private static FighterState Airborne(int id, int x, FixedPoint y, Facing facing = Facing.Right) =>
        FighterState.Create(id, 1000, x, facing) with
        {
            LogicState = FighterLogicState.Airborne,
            PositionY = y,
            VelocityY = FixedPoint.FromInt(2),
            JumpKind = JumpKind.ShortHop,
        };

    private static FighterState Grounded(int id, int x, Facing facing) =>
        FighterState.Create(id, 1000, x, facing);

    // ─────────────────────────────────────────────────────────────
    // 1. 启用后空中参与推挤（1210-hit 同族场景）
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void AirborneAndGround_ArePushedToContact_WhenBothEnableOriginalPush()
    {
        var sim = new BattleSimulation(new FightRoster(Fighter("A"), Fighter("B")));
        BattleState after = sim.Step(
            Duel(Airborne(0, 0, FixedPoint.FromInt(20)), Grounded(1, 10, Facing.Left)),
            FrameInput.Empty(0)).State;

        // 尺寸盒重叠 16（P1 空中盒 [-12,11]，P2 地面盒 [-5,26]）；等权各 8 → -8 / +18。
        Assert.Equal(FixedPoint.FromInt(-8), after.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(18), after.Fighter(1).PositionX);
        Assert.Equal(FixedPoint.FromInt(26),
            after.Fighter(1).PositionX - after.Fighter(0).PositionX);
    }

    [Fact]
    public void AirbornePair_ArePushedToContact_NotFrozenByD94()
    {
        var sim = new BattleSimulation(new FightRoster(Fighter("A"), Fighter("B")));
        BattleState start = Duel(
            Airborne(0, -10, FixedPoint.FromInt(20)),
            Airborne(1, 10, FixedPoint.FromInt(20), Facing.Left));
        BattleState after = sim.Step(start, FrameInput.Empty(0)).State;

        Assert.Equal(FixedPoint.FromInt(-11), after.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(11), after.Fighter(1).PositionX);
        Assert.Equal(FixedPoint.FromInt(22), after.Fighter(1).PositionX - after.Fighter(0).PositionX);
    }

    [Fact]
    public void HighAirborne_DoesNotPushWhenVerticalRangesSeparate()
    {
        // 起跳高度 90 > 地面尺寸盒高度 60：垂直范围不重叠 → 原版也不推挤。
        var sim = new BattleSimulation(new FightRoster(Fighter("A"), Fighter("B")));
        BattleState after = sim.Step(
            Duel(Airborne(0, 0, FixedPoint.FromInt(90)), Grounded(1, 10, Facing.Left)),
            FrameInput.Empty(0)).State;

        Assert.Equal(FixedPoint.Zero, after.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(10), after.Fighter(1).PositionX);
    }

    [Fact]
    public void HitstopFrozenFighter_IsStillPushed()
    {
        // 原版推挤在停顿之外执行：冻结方坐标不前进，但仍会被对手挤开。
        var sim = new BattleSimulation(new FightRoster(Fighter("A"), Fighter("B")));
        FighterState frozen = Grounded(1, 10, Facing.Left) with { HitstopRemainingFrames = 4 };
        BattleState after = sim.Step(
            Duel(Airborne(0, 0, FixedPoint.FromInt(20)), frozen),
            FrameInput.Empty(0)).State;

        Assert.Equal(FixedPoint.FromInt(-8), after.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(18), after.Fighter(1).PositionX);
        Assert.Equal(3, after.Fighter(1).HitstopRemainingFrames);
    }

    // ─────────────────────────────────────────────────────────────
    // 2. 默认/混用配置保持既有规则
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void MixedConfiguration_KeepsD94AirSeparation()
    {
        var legacy = Fighter("Legacy", originalPush: false);
        var compat = Fighter("Compat");
        var sim = new BattleSimulation(new FightRoster(compat, legacy));
        BattleState after = sim.Step(
            Duel(Airborne(0, 0, FixedPoint.FromInt(20)), Grounded(1, 10, Facing.Left)),
            FrameInput.Empty(0)).State;

        Assert.Equal(FixedPoint.Zero, after.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(10), after.Fighter(1).PositionX);
    }

    [Fact]
    public void DefaultConfiguration_StillUsesGroundMinimumSeparation()
    {
        var sim = new BattleSimulation(new FightRoster(
            Fighter("A", originalPush: false), Fighter("B", originalPush: false)));
        BattleState after = sim.Step(
            Duel(Grounded(0, 0, Facing.Right), Grounded(1, 10, Facing.Left)),
            FrameInput.Empty(0)).State;

        // D71：地面最小间距 = front + front = 30，缺口对称分摊（奇数余数归 P1）。
        Assert.Equal(FixedPoint.FromInt(-10), after.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(20), after.Fighter(1).PositionX);
        Assert.Equal(FixedPoint.FromInt(30), after.Fighter(1).PositionX - after.Fighter(0).PositionX);
    }

    // ─────────────────────────────────────────────────────────────
    // 3. Clsn2 门槛
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void EmptyClsn2_SkipsPush()
    {
        var command = new CommandDefinition("Pushless", Array.Empty<CommandDirection>(),
            InputBits.LightPunch);
        var move = new MoveDefinition("Pushless", "Pushless", startupFrames: 1, activeFrames: 1,
            recoveryFrames: 1,
            hurtboxTimeline: new[] { new MoveHurtboxSpan(3, Array.Empty<FixedRect>()) });
        var sim = new BattleSimulation(new FightRoster(
            Fighter("A", moves: new[] { move }, commands: new[] { command }), Fighter("B")));
        FighterState inMove = Grounded(0, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.Startup,
            MoveId = "Pushless",
            MoveStartedFrame = 0,
            MoveElapsedFrames = 0,
            PhaseRemainingFrames = 1,
        };

        BattleState after = sim.Step(Duel(inMove, Grounded(1, 10, Facing.Left)), FrameInput.Empty(0)).State;

        // 尺寸盒虽重叠，但 P1 当前 Clsn2 为空 → 原版条件不成立，双方不推挤。
        Assert.Equal(FixedPoint.Zero, after.Fighter(0).PositionX);
        Assert.Equal(FixedPoint.FromInt(10), after.Fighter(1).PositionX);
    }

    // ─────────────────────────────────────────────────────────────
    // 4. 墙角与镜像确定性
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void CorneredSide_DoesNotAbsorbResidualOverlap()
    {
        var sim = new BattleSimulation(new FightRoster(Fighter("A"), Fighter("B")));
        BattleState after = sim.Step(
            Duel(Grounded(0, 620, Facing.Right), Grounded(1, 635, Facing.Left)),
            FrameInput.Empty(0)).State;

        Assert.Equal(FixedPoint.FromInt(640), after.Fighter(1).PositionX);
        Assert.Equal(FixedPoint.FromInt(610), after.Fighter(0).PositionX);
    }

    [Fact]
    public void MirroredSetup_ProducesMirroredPositions()
    {
        var sim = new BattleSimulation(new FightRoster(Fighter("A"), Fighter("B")));
        BattleState normal = sim.Step(
            Duel(Airborne(0, -5, FixedPoint.FromInt(20)), Grounded(1, 5, Facing.Left)),
            FrameInput.Empty(0)).State;
        BattleState mirror = sim.Step(
            Duel(Airborne(0, 5, FixedPoint.FromInt(20), Facing.Left), Grounded(1, -5, Facing.Right)),
            FrameInput.Empty(0)).State;

        Assert.Equal(normal.Fighter(0).PositionX, -mirror.Fighter(0).PositionX);
        Assert.Equal(normal.Fighter(1).PositionX, -mirror.Fighter(1).PositionX);
    }

    // ─────────────────────────────────────────────────────────────
    // 5. 标准跳跃积分次序
    // ─────────────────────────────────────────────────────────────

    private static BattleState JumpOnce(bool velocityBeforeGravity, out BattleSimulation sim)
    {
        sim = new BattleSimulation(new FightRoster(
            Fighter("A", originalPush: false, movement: Movement(velocityBeforeGravity)),
            Fighter("B", originalPush: false, movement: Movement(velocityBeforeGravity))));
        BattleState state = BattleState.CreateDefault();
        // 帧 0：上边沿 → PreJump(3)；帧 1/2：倒计时；帧 3：松开「上」→ 小跳离地。
        state = sim.Step(state, new FrameInput(0, InputBits.Up, InputBits.None)).State;
        state = sim.Step(state, FrameInput.Empty(1)).State;
        state = sim.Step(state, FrameInput.Empty(2)).State;
        state = sim.Step(state, FrameInput.Empty(3)).State;
        return state;
    }

    [Fact]
    public void DefaultJump_AppliesGravityBeforeMovement()
    {
        BattleSimulation sim = new(new FightRoster(
            Fighter("A", originalPush: false, movement: Movement()), Fighter("B", originalPush: false)));
        BattleState state = BattleState.CreateDefault();
        state = sim.Step(state, new FrameInput(0, InputBits.Up, InputBits.None)).State;
        state = sim.Step(state, FrameInput.Empty(1)).State;
        state = sim.Step(state, FrameInput.Empty(2)).State;
        state = sim.Step(state, FrameInput.Empty(3)).State;

        // D69：起跳帧同样施加重力 → 首帧位移 4 - 0.5 = 3.5。
        Assert.Equal(FixedPoint.FromFraction(7, 2), state.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.FromFraction(7, 2), state.Fighter(0).VelocityY);
    }

    [Fact]
    public void OriginalJump_MovesWithPreviousVelocityThenAppliesGravity()
    {
        BattleState state = JumpOnce(velocityBeforeGravity: true, out BattleSimulation sim);

        // 原版 physics=A：首帧位移等于完整起跳初速 4.0，速度结算为 3.5。
        Assert.Equal(FixedPoint.FromInt(4), state.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.FromFraction(7, 2), state.Fighter(0).VelocityY);

        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.Equal(FixedPoint.FromFraction(15, 2), state.Fighter(0).PositionY); // +3.5
        Assert.Equal(FixedPoint.FromInt(3), state.Fighter(0).VelocityY);
    }

    [Fact]
    public void OriginalJump_ReachesSameApexOneFrameEarlier()
    {
        BattleState state = JumpOnce(velocityBeforeGravity: true, out BattleSimulation sim);
        FixedPoint apex = state.Fighter(0).PositionY;
        while (state.Fighter(0).LogicState == FighterLogicState.Airborne)
        {
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
            if (state.Fighter(0).LogicState != FighterLogicState.Airborne)
                break;
            if (state.Fighter(0).PositionY > apex)
                apex = state.Fighter(0).PositionY;
        }

        // 初速 4、重力 0.5：位移序列 4, 3.5, 3, 2.5, 2, 1.5, 1, 0.5 → 总和 18。
        Assert.Equal(FixedPoint.FromInt(18), apex);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).PositionY);
    }

    private static MovementDefinition StrongMovement() => new(
        walkForwardSpeed: FixedPoint.FromFraction(811, 256),
        walkBackwardSpeed: FixedPoint.FromFraction(811, 256),
        preJumpFrames: FixedPoint.FromInt(5),
        shortHopInitialVelocity: FixedPoint.FromInt(8),
        highJumpInitialVelocity: FixedPoint.FromInt(10),
        jumpGravity: FixedPoint.FromFraction(14, 25),
        horizontalJumpSpeed: FixedPoint.FromFraction(7, 2),
        velocityBeforeGravity: true);

    [Fact]
    public void OriginalHighJump_MatchesTheNativeSignedTrajectory()
    {
        var sim = new BattleSimulation(new FightRoster(
            new FighterDefinition("A", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>(),
                StrongMovement(), groundBodyWidths: Ground, airBodyWidths: Air),
            new FighterDefinition("B", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>(),
                StrongMovement(), groundBodyWidths: Ground, airBodyWidths: Air)));
        BattleState state = BattleState.CreateDefault();
        // 预备窗口 5 帧；全程按住「上」→ 大跳（初速 10）。
        for (int frame = 0; frame <= 5; frame++)
            state = sim.Step(state, new FrameInput(frame, InputBits.Up, InputBits.None)).State;

        // 原版 `local-mugen/stage32-native-latch-high-r1`：F28 起跳首帧 y=10.0、vy=9.44。
        FixedPoint gravity = FixedPoint.FromFraction(14, 25);
        Assert.Equal(FixedPoint.FromInt(10), state.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.FromInt(10) - gravity, state.Fighter(0).VelocityY);

        state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        Assert.Equal(FixedPoint.FromInt(20) - gravity, state.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.FromInt(10) - gravity * 2, state.Fighter(0).VelocityY);

        // 18 个自由 tick 后到达原版记录的顶点 94.32（Q16 截断后为 180 − 153·g）。
        FixedPoint apex = state.Fighter(0).PositionY;
        int guard = 0;
        while (state.Fighter(0).LogicState == FighterLogicState.Airborne && guard++ < 120)
        {
            if (state.Fighter(0).PositionY > apex)
                apex = state.Fighter(0).PositionY;
            state = sim.Step(state, FrameInput.Empty(state.Frame)).State;
        }

        Assert.Equal(FixedPoint.FromInt(180) - gravity * 153, apex);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).PositionY);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
    }

    [Fact]
    public void OriginalAirBlockstun_UsesThePreviousVelocityForTheFirstTick()
    {
        var sim = new BattleSimulation(new FightRoster(
            new FighterDefinition("A", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>(),
                Movement(velocityBeforeGravity: true), groundBodyWidths: Ground, airBodyWidths: Air),
            new FighterDefinition("B", Array.Empty<CommandDefinition>(), Array.Empty<MoveDefinition>(),
                Movement(velocityBeforeGravity: true), groundBodyWidths: Ground, airBodyWidths: Air)));
        FighterState airGuard = FighterState.Create(0, 1000, 0, Facing.Right) with
        {
            LogicState = FighterLogicState.AirBlockstun,
            PositionY = FixedPoint.FromInt(20),
            VelocityY = FixedPoint.FromInt(2),
            JumpKind = JumpKind.ShortHop,
            StunRemainingFrames = 10,
        };

        BattleState after = sim.Step(Duel(airGuard, Grounded(1, 300, Facing.Left)),
            FrameInput.Empty(0)).State;

        // 先移动 2.0 再施加重力：Y = 22.0、vy = 1.5。
        Assert.Equal(FixedPoint.FromInt(22), after.Fighter(0).PositionY);
        Assert.Equal(FixedPoint.FromFraction(3, 2), after.Fighter(0).VelocityY);
    }
}
