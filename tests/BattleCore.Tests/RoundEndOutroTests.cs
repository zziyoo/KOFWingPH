using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

/// <summary>回合终局演出：KO 后先让当前动作/击飞/倒地结束，再结算进入过渡。</summary>
public sealed class RoundEndOutroTests
{
    private const string Launch = "Launch";
    private const string Jab = "Jab";

    private static BattleSimulation Sim(bool roundEndOutro, int launchRecovery = 4)
    {
        FighterDefinition Build(string id) => new(
            id,
            new[]
            {
                new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5),
                new CommandDefinition("5B", Array.Empty<CommandDirection>(), InputBits.HeavyPunch, priority: 5),
            },
            new[]
            {
                new MoveDefinition(Jab, "5A", 1, 3, 4, attacks: new[]
                {
                    new AttackDefinition(
                        FixedPoint.FromInt(45), FixedPoint.FromInt(60),
                        FixedPoint.FromInt(30), FixedPoint.FromInt(30),
                        0, 0, AttackHeight.Mid, damage: 20, hitstunFrames: 20, blockstunFrames: 10),
                }),
                new MoveDefinition(Launch, "5B", 1, 3, launchRecovery, attacks: new[]
                {
                    new AttackDefinition(
                        FixedPoint.FromInt(45), FixedPoint.FromInt(60),
                        FixedPoint.FromInt(30), FixedPoint.FromInt(30),
                        0, 0, AttackHeight.Mid, damage: 20, hitstunFrames: 20, blockstunFrames: 10,
                        launchVelocityX: FixedPoint.FromInt(2),
                        launchVelocityY: FixedPoint.FromInt(6),
                        knockdownFrames: 8,
                        wakeupFrames: 5),
                }),
            },
            MovementDefinition.CreateDefault());

        return new BattleSimulation(new FightRoster(Build("Kai"), Build("Rei")),
            playRoundEndOutro: roundEndOutro);
    }

    private static BattleState Duel() => new(0, new[]
    {
        FighterState.Create(0, 1000, -60, Facing.Right),
        FighterState.Create(1, 1000, 0, Facing.Left) with { Health = 10 },
    }, BattleState.CreateDefault().StateVersion);

    private static BattleState Hit(BattleSimulation sim, InputBits button = InputBits.HeavyPunch)
    {
        BattleState state = sim.Step(Duel(), new FrameInput(0, button, InputBits.None)).State;
        return sim.Step(state, new FrameInput(1, InputBits.None, InputBits.None)).State;
    }

    [Fact]
    public void KnockoutOutro_GroundDeathFallsDown()
    {
        var sim = Sim(roundEndOutro: true);
        BattleState state = Hit(sim, InputBits.LightPunch);

        Assert.Equal(0, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.Knockdown, state.Fighter(1).LogicState);
        Assert.Equal(FixedPoint.Zero, state.Fighter(1).PositionY);
        Assert.False(state.Round.IsFinished);
    }

    [Fact]
    public void KnockoutOutro_WaitsForLaunchToLandBeforeFinishing()
    {
        var sim = Sim(roundEndOutro: true);
        BattleState state = Hit(sim);

        Assert.Equal(0, state.Fighter(1).Health);
        Assert.Equal(FighterLogicState.AirHitstun, state.Fighter(1).LogicState);
        Assert.False(state.Round.IsFinished,
            "KO 帧不能立即冻结：应等待击飞/倒地动作完成");

        int frames = 0;
        while (!state.Round.IsFinished && frames < 240)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            frames++;
        }

        Assert.True(state.Round.IsFinished);
        Assert.Equal(RoundOutcome.P1Win, state.Round.Outcome);
        Assert.True(frames > 0, "至少还要经过击飞/落地帧");
        Assert.Equal(FixedPoint.Zero, state.Fighter(1).PositionY);
    }

    [Fact]
    public void KnockoutOutro_Disabled_FinishesOnTheHitFrame()
    {
        var sim = Sim(roundEndOutro: false);
        BattleState state = Hit(sim);

        Assert.Equal(0, state.Fighter(1).Health);
        Assert.True(state.Round.IsFinished);
        Assert.Equal(RoundOutcome.P1Win, state.Round.Outcome);
    }

    [Fact]
    public void KnockoutOutro_DeadFighterDoesNotGetUpBeforeRoundEnds()
    {
        // 长收招让终局演出持续足够久：倒地/起身计时若继续推进，死者会提前起身。
        var sim = Sim(roundEndOutro: true, launchRecovery: 120);
        BattleState state = Hit(sim);

        int frames = 0;
        while (!state.Round.IsFinished && frames < 200)
        {
            state = sim.Step(state, new FrameInput(state.Frame, InputBits.None, InputBits.None)).State;
            frames++;
            if (state.Round.IsFinished)
                break;
            FighterState dead = state.Fighter(1);
            if (dead.PositionY == FixedPoint.Zero && !dead.IsAirborne)
                Assert.Equal(FighterLogicState.Knockdown, dead.LogicState);
        }

        Assert.True(state.Round.IsFinished);
    }
}
