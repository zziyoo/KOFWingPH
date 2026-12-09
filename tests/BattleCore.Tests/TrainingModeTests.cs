using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class TrainingModeTests
{
    private const string Poke = "Poke";

    private static BattleSimulation Sim(TrainingRules? training) =>
        new(BuildRoster(), training: training);

    private static FightRoster BuildRoster()
    {
        MovementDefinition movement = MovementDefinition.CreateDefault();
        FighterDefinition Build(string id) => new(
            id,
            new[] { new CommandDefinition("5A", Array.Empty<CommandDirection>(), InputBits.LightPunch, priority: 5) },
            new[]
            {
                new MoveDefinition(Poke, "5A", startupFrames: 1, activeFrames: 3, recoveryFrames: 4,
                    attacks: new[]
                    {
                        new AttackDefinition(
                            FixedPoint.FromInt(45), FixedPoint.FromInt(60),
                            FixedPoint.FromInt(30), FixedPoint.FromInt(30),
                            firstActiveFrame: 0, lastActiveFrame: 0,
                            AttackHeight.Mid, damage: 50, hitstunFrames: 12, blockstunFrames: 8),
                    }),
            },
            movement);
        return new FightRoster(Build("Kai"), Build("Rei"));
    }

    private static FighterState ActivePoke(int id, int x, Facing facing) =>
        FighterState.Create(id, 1000, x, facing) with
        {
            LogicState = FighterLogicState.Active,
            MoveId = Poke,
            PhaseRemainingFrames = 4,
            MoveStartedFrame = 0,
        };

    private static BattleState Duel(FighterState p1, FighterState p2) =>
        new(0, new[] { p1, p2 }, BattleState.CreateDefault().StateVersion);

    [Fact]
    public void PreventKnockout_ClampsHealthAndKeepsRoundLive()
    {
        var rules = new TrainingRules { PreventKnockout = true, HealthRecoveryPerFrame = 0 };
        BattleState before = Duel(ActivePoke(0, -40, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left) with { Health = 10 });

        BattleStepResult result = Sim(rules).Step(before, FrameInput.Empty(0));

        Assert.Equal(1, result.State.Fighter(1).Health);
        Assert.False(result.State.Round.IsFinished);
        Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.Knockout);
        Assert.DoesNotContain(result.Events, e => e.Type == BattleEventType.RoundEnded);
    }

    [Fact]
    public void WithoutTrainingRules_LethalHitStillEndsRound()
    {
        BattleState before = Duel(ActivePoke(0, -40, Facing.Right),
            FighterState.Create(1, 1000, 0, Facing.Left) with { Health = 10 });

        BattleStepResult result = Sim(null).Step(before, FrameInput.Empty(0));

        Assert.Equal(0, result.State.Fighter(1).Health);
        Assert.True(result.State.Round.IsFinished);
        Assert.Contains(result.Events, e => e.Type == BattleEventType.Knockout);
    }

    [Fact]
    public void HealthRecovery_AppliesOnNonStunnedFrames()
    {
        var rules = new TrainingRules { PreventKnockout = true, HealthRecoveryPerFrame = 3 };
        BattleState before = Duel(
            FighterState.Create(0, 1000, -60, Facing.Right) with { Health = 100 },
            FighterState.Create(1, 1000, 60, Facing.Left) with { Health = 100 });

        BattleState after = Sim(rules).Step(before, FrameInput.Empty(0)).State;

        Assert.Equal(103, after.Fighter(0).Health);
        Assert.Equal(103, after.Fighter(1).Health);
        Assert.Equal(6, rules.AppliedRecoveryTotal);
    }

    [Fact]
    public void PowerRequest_AppliesOnlySelectedSeatsOnce()
    {
        var rules = new TrainingRules { PreventKnockout = true };
        BattleState before = Duel(
            FighterState.Create(0, 1000, -60, Facing.Right) with { Power = 100 },
            FighterState.Create(1, 1000, 60, Facing.Left) with { Power = 200 });
        var sim = Sim(rules);
        rules.RequestPower(1000, null);

        BattleState after = sim.Step(before, FrameInput.Empty(0)).State;

        Assert.Equal(1000, after.Fighter(0).Power);
        Assert.Equal(200, after.Fighter(1).Power);
        BattleState next = sim.Step(after, FrameInput.Empty(1)).State;
        Assert.Equal(1000, next.Fighter(0).Power);
    }

    [Fact]
    public void InfinitePower_ClampsBothSeatsToMaximum()
    {
        var rules = new TrainingRules { PreventKnockout = true, InfinitePower = true };
        BattleState before = Duel(
            FighterState.Create(0, 1000, -60, Facing.Right) with { Power = 0 },
            FighterState.Create(1, 1000, 60, Facing.Left) with { Power = 42 });

        BattleState after = Sim(rules).Step(before, FrameInput.Empty(0)).State;

        Assert.Equal(FighterState.MaxPower, after.Fighter(0).Power);
        Assert.Equal(FighterState.MaxPower, after.Fighter(1).Power);
    }

    [Fact]
    public void PowerRecovery_AddsPerFrameAndClamps()
    {
        var rules = new TrainingRules { PreventKnockout = true, PowerRecoveryPerFrame = 25 };
        BattleState before = Duel(
            FighterState.Create(0, 1000, -60, Facing.Right) with { Power = 2990 },
            FighterState.Create(1, 1000, 60, Facing.Left) with { Power = 10 });

        BattleState after = Sim(rules).Step(before, FrameInput.Empty(0)).State;

        Assert.Equal(FighterState.MaxPower, after.Fighter(0).Power);
        Assert.Equal(35, after.Fighter(1).Power);
    }

    [Fact]
    public void TrainingRecovery_HasHardBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TrainingRules { HealthRecoveryPerFrame = 101 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new TrainingRules { HealthRecoveryPerFrame = -1 }.Validate());
    }
}
