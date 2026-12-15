using System.IO;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>
/// MVP-E E1：MAX 模式资源与状态。
///
/// <para>原版合同：<c>power &gt;= 1000 &amp;&amp; var(40) = 0</c> 才能发动；
/// 动画第三元素开始帧（有效 tick 6）原子扣除 1000 并置 <c>var(40)=1200</c>；
/// 计时每个已提交逻辑帧 −1。测试同时覆盖扣除前中断、扣除后中断、Hitstop 与快照版本。</para>
/// </summary>
public sealed class MaxModeTests
{
    private const InputBits Chord = InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch;

    private static FighterDefinition DefineFighter(int costFrame = 2, int durationFrames = 1200) => new(
        "MaxTester",
        new[]
        {
            new CommandDefinition("MaxActivate", Array.Empty<CommandDirection>(), Chord, priority: 20),
            new CommandDefinition("5B", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 1),
        },
        new[]
        {
            new MoveDefinition("MaxActivate", "MaxActivate",
                startupFrames: 3, activeFrames: 1, recoveryFrames: 2,
                allowedFrom: MoveAllowedStates.GroundIdle,
                maxMode: new MaxModeDefinition(1000, costFrame, durationFrames, activationEffectFrames: 0)),
            new MoveDefinition("Strike", "5B",
                startupFrames: 1, activeFrames: 2, recoveryFrames: 1,
                allowedFrom: MoveAllowedStates.Standing,
                attacks: new[]
                {
                    new AttackDefinition(
                        offsetForward: FixedPoint.Zero, offsetUp: FixedPoint.FromInt(60),
                        halfWidth: FixedPoint.FromInt(200), halfHeight: FixedPoint.FromInt(70),
                        height: AttackHeight.Mid, damage: 10, hitstunFrames: 6, blockstunFrames: 6),
                }),
        });

    private static BattleState Initial(int p1Power, int p2Power = 0) => new(0, new[]
    {
        FighterState.Create(0, 1000, -20, Facing.Right) with { Power = p1Power },
        FighterState.Create(1, 1000, 20, Facing.Left) with { Power = p2Power },
    }, BattleState.CurrentStateVersion);

    private static BattleState Step(BattleSimulation sim, BattleState state, InputBits p1,
        InputBits p2 = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, p1, p2)).State;

    private static BattleState SetP1(BattleState state, FighterState p1) => new(
        state.Frame, new[] { p1, state.Fighter(1) }, state.StateVersion, state.Round,
        state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames,
        state.PendingThrow, state.ScriptedPause, state.ThrowLock);

    [Fact]
    public void Activation_DeductsPowerAtConfiguredTick_AndStartsTimer()
    {
        FighterDefinition fighter = DefineFighter(costFrame: 2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p1Power: 1000);

        state = Step(sim, state, Chord);
        Assert.Equal("MaxActivate", state.Fighter(0).MoveId);
        Assert.Equal(1000, state.Fighter(0).Power);
        Assert.Equal(0, state.Fighter(0).MaxModeRemainingFrames);

        state = Step(sim, state, InputBits.None);
        Assert.Equal(1000, state.Fighter(0).Power);
        Assert.Equal(0, state.Fighter(0).MaxModeRemainingFrames);

        state = Step(sim, state, InputBits.None);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.Equal(1200, state.Fighter(0).MaxModeRemainingFrames);
        Assert.True(state.Fighter(0).MaxModeActive);

        state = Step(sim, state, InputBits.None);
        Assert.Equal(1199, state.Fighter(0).MaxModeRemainingFrames);
        Assert.Equal(BattleState.CurrentStateVersion, state.StateVersion);
    }

    [Fact]
    public void InsufficientPower_DoesNotStartOrConsume()
    {
        FighterDefinition fighter = DefineFighter();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p1Power: 999);

        state = Step(sim, state, Chord);
        Assert.Null(state.Fighter(0).MoveId);
        Assert.Equal(FighterLogicState.Standing, state.Fighter(0).LogicState);

        for (int i = 0; i < 8; i++)
            state = Step(sim, state, InputBits.None);
        Assert.Null(state.Fighter(0).MoveId);
        Assert.Equal(999, state.Fighter(0).Power);
        Assert.Equal(0, state.Fighter(0).MaxModeRemainingFrames);
    }

    [Fact]
    public void ActiveMaxMode_BlocksSecondActivation()
    {
        FighterDefinition fighter = DefineFighter();
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p1Power: 1000);

        state = Step(sim, state, Chord);
        for (int i = 0; i < 6; i++)
            state = Step(sim, state, InputBits.None);
        Assert.True(state.Fighter(0).MaxModeRemainingFrames > 0);
        Assert.Null(state.Fighter(0).MoveId);

        state = SetP1(state, state.Fighter(0) with { Power = FighterState.MaxPower });
        state = Step(sim, state, Chord);
        Assert.Null(state.Fighter(0).MoveId);
        Assert.Equal(FighterState.MaxPower, state.Fighter(0).Power);
        Assert.True(state.Fighter(0).MaxModeRemainingFrames > 0);
    }

    [Fact]
    public void InterruptionBeforeCost_KeepsPowerAndLeavesMaxOff()
    {
        FighterDefinition fighter = DefineFighter(costFrame: 3);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p1Power: 1000);

        // 帧 0：P1 发动 MAX，P2 同时出 1 帧起手的攻击；帧 1 命中打断。
        state = Step(sim, state, Chord, InputBits.HeavyPunch);
        state = Step(sim, state, InputBits.None, InputBits.None);

        Assert.Equal(FighterLogicState.Hitstun, state.Fighter(0).LogicState);
        Assert.Equal(1000, state.Fighter(0).Power);
        Assert.Equal(0, state.Fighter(0).MaxModeRemainingFrames);
        Assert.True(state.Fighter(0).Health < 1000);
    }

    [Fact]
    public void InterruptionAfterCost_KeepsMaxMode()
    {
        FighterDefinition fighter = DefineFighter(costFrame: 1);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p1Power: 1000);

        state = Step(sim, state, Chord, InputBits.HeavyPunch);
        state = Step(sim, state, InputBits.None, InputBits.None);

        Assert.Equal(FighterLogicState.Hitstun, state.Fighter(0).LogicState);
        Assert.Equal(0, state.Fighter(0).Power);
        Assert.Equal(1200, state.Fighter(0).MaxModeRemainingFrames);
    }

    [Fact]
    public void Timer_TicksDuringHitstop()
    {
        FighterDefinition fighter = DefineFighter(costFrame: 2);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p1Power: 1000);

        state = Step(sim, state, Chord);
        state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.None);
        Assert.Equal(1200, state.Fighter(0).MaxModeRemainingFrames);

        state = SetP1(state, state.Fighter(0) with { HitstopRemainingFrames = 5 });
        state = Step(sim, state, InputBits.None);
        Assert.Equal(1199, state.Fighter(0).MaxModeRemainingFrames);
        state = Step(sim, state, InputBits.None);
        Assert.Equal(1198, state.Fighter(0).MaxModeRemainingFrames);
    }

    [Fact]
    public void SnapshotVersion_Requires22ForActiveMaxMode()
    {
        FighterState p1 = FighterState.Create(0, 1000, 0, Facing.Right) with { MaxModeRemainingFrames = 1 };
        FighterState p2 = FighterState.Create(1, 1000, 60, Facing.Left);

        Assert.Throws<ArgumentException>(() => new BattleState(0, new[] { p1, p2 }, 21));
        var state = new BattleState(0, new[] { p1, p2 }, 22);
        Assert.Equal(1, state.Fighter(0).MaxModeRemainingFrames);
    }

    [Fact]
    public void GeneratedTerryProfiles_ContainOriginalMaxActivation()
    {
        foreach (string relative in new[]
        {
            Path.Combine("data", "characters", "terry98-mvp-d-default", "default.fighter.json"),
            Path.Combine("data", "characters", "terry98-mvp-d-mode2", "mode2.fighter.json"),
        })
        {
            string path = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..", "..", relative));
            if (!File.Exists(path))
                continue;
            FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
            MoveDefinition move = fighter.FindMoveById("TerryMaxActivate750")!;
            Assert.Equal("MaxActivate", move.CommandId);
            Assert.Equal(27, move.TotalFrames);
            Assert.NotNull(move.MaxMode);
            Assert.Equal(1000, move.MaxMode!.PowerCost);
            Assert.Equal(6, move.MaxMode.PowerCostFrame);
            Assert.Equal(1200, move.MaxMode.DurationFrames);
        }
    }

    [Fact]
    public void GeneratedTerryProfile_StartsMaxFromRealChord()
    {
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "data", "characters", "terry98-mvp-d-default", "default.fighter.json"));
        if (!File.Exists(path))
            return;
        FighterDefinition fighter = FighterDataLoader.Load(File.ReadAllText(path), path);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        BattleState state = Initial(p1Power: 1000);

        state = Step(sim, state, Chord);
        Assert.Equal("TerryMaxActivate750", state.Fighter(0).MoveId);
        state = Step(sim, state, InputBits.None);
        state = Step(sim, state, InputBits.None);
        Assert.Equal(1000, state.Fighter(0).Power);
        for (int i = 0; i < 4; i++)
            state = Step(sim, state, InputBits.None);
        Assert.Equal(1200, state.Fighter(0).MaxModeRemainingFrames);
        Assert.Equal(0, state.Fighter(0).Power);
    }
}
