using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// R19-E1：地面运动与循环动画。
///
/// <para>来源数据为本仓库原创测试数据 <c>owned-d</c>：一个带 AIR LoopStart 的循环移动动作，
/// 源 VelSet 给出恒定速度，源 ChangeState 在「前键松开」时终止动作并恢复控制。</para>
///
/// <para>验证三件事必须彼此可区分：<b>动画正在循环</b>（片段 loop=true，动作仍在运行）、
/// <b>动作已经恢复控制</b>（招式清空、回到站立）。</para>
/// </summary>
public sealed class R19E1MovementTests
{
    private static readonly string Root =
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

    private static FighterDefinition Load(string source) => FighterDataLoader.LoadDocument(
        File.ReadAllText(Path.Combine(Root, "tests/fixtures/combat-import/generated", source, "fighter.json")),
        source).Definition;

    private static (BattleState State, List<FixedPoint> Positions, List<string> Moves) Run(
        FighterDefinition fighter, int ticks, int releaseTick)
    {
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var state = new BattleState(0,
        [
            FighterState.Create(0, 1000, -300, Facing.Right),
            FighterState.Create(1, 1000, 300, Facing.Left),
        ], BattleState.CurrentStateVersion);
        var positions = new List<FixedPoint>();
        var moves = new List<string>();
        for (int tick = 0; tick < ticks; tick++)
        {
            var press = tick == 0 ? InputBits.LightPunch : InputBits.None;
            var hold = tick > 0 && tick < releaseTick ? InputBits.Right : InputBits.None;
            state = sim.Step(state, new FrameInput(state.Frame, press | hold, InputBits.None)).State;
            positions.Add(state.Fighter(0).PositionX);
            moves.Add(state.Fighter(0).MoveId ?? "-");
        }
        return (state, positions, moves);
    }

    [Fact]
    public void LoopAnimationIsDeclaredAndTheActionKeepsRunningWhileForwardIsHeld()
    {
        var fighter = Load("owned-d");
        var move = Assert.Single(fighter.Moves);
        // 循环动画：片段显式 loop，动作在预算内持续运行，不被改写成固定帧数的非循环动作。
        Assert.True(move.SourceProgram is not null);
        Assert.Equal(60, move.StartupFrames + move.ActiveFrames + move.RecoveryFrames);
        var (state, positions, moves) = Run(fighter, 40, releaseTick: 40);
        Assert.All(moves.Skip(10), id => Assert.Equal(move.MoveId, id));
        Assert.Equal(move.MoveId, state.Fighter(0).MoveId);
        // 源 VelSet 在动画第 2 元素起生效（经过帧 4）：此前不位移，此后每帧 3 世界单位。
        Assert.Equal(FixedPoint.FromInt(-300), positions[3]);
        Assert.Equal(FixedPoint.FromInt(-300) + FixedPoint.FromInt(3), positions[4]);
        Assert.Equal(FixedPoint.FromInt(-300) + FixedPoint.FromInt(9), positions[6]);
        // 速度持续生效，直到动作结束：位置单调前进。
        Assert.True(positions[9] > positions[6]);
    }

    [Fact]
    public void ReleasingForwardEndsTheActionAndRestoresControl()
    {
        var fighter = Load("owned-d");
        var move = Assert.Single(fighter.Moves);
        var (state, positions, moves) = Run(fighter, 40, releaseTick: 20);
        // 动作在松开前键后终止：招式清空、回到站立、源速度清理。
        int end = moves.FindLastIndex(m => m == move.MoveId);
        Assert.InRange(end, 19, 20);
        Assert.Equal("-", moves[end + 1]);
        Assert.Null(state.Fighter(0).MoveId);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);
        // 终止帧的位移仍然生效（源速度在该帧仍有效），此后动作结束、位置冻结。
        Assert.Equal(positions[end + 1], positions[^1]);
    }

    [Fact]
    public void SourceVelocityIsClearedWhenTheMovementActionEnds()
    {
        var fighter = Load("owned-d");
        var (state, _, _) = Run(fighter, 40, releaseTick: 20);
        // 源速度属于动作实例：动作结束后清理，不泄漏到原生待机。
        Assert.False(state.Fighter(0).SourceVelocitySet);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).SourceVelocityX);
        Assert.Equal(FixedPoint.Zero, state.Fighter(0).SourceVelocityY);
    }

    [Fact]
    public void MotionActionIsDeterministicAcrossIdenticalRuns()
    {
        var fighter = Load("owned-d");
        var (stateA, positionsA, _) = Run(fighter, 40, releaseTick: 20);
        var (stateB, positionsB, _) = Run(fighter, 40, releaseTick: 20);
        Assert.Equal(positionsA, positionsB);
        Assert.Equal(stateA.Fighter(0), stateB.Fighter(0));
        Assert.Equal(stateA.Fighter(1), stateB.Fighter(1));
    }
}
