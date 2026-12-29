using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class CounterHitContractTests
{
    private const InputBits A = InputBits.LightPunch;

    private static AttackDefinition Punch(CounterHitBonus? bonus, bool projectile = false) =>
        new(48, 45, 35, 70, damage: 10, counterDamage: projectile ? null : 20, hitstunFrames: 5,
            blockstunFrames: 3, hitstopFrames: 1, hitstopByOutcome: projectile ? null :
                new HitstopByOutcome(new(2, 3), new(1, 1)), counterHitBonus: bonus);

    private static FighterDefinition Actor(int startup, AttackDefinition? attack = null,
        bool projectile = false, bool air = false, decimal outgoing = 1m)
    {
        var move = new MoveDefinition("Jab", "A", startup, 2, 6,
            air ? MoveAllowedStates.Airborne : MoveAllowedStates.Standing,
            attacks: attack is null || projectile ? [] : [attack],
            projectiles: projectile ? [new ProjectileDefinition("Wave", attack!, 1)] : []);
        return new FighterDefinition("Probe", [new CommandDefinition("A", [], A)], [move],
            outgoingDamageMultiplier: outgoing);
    }

    private static BattleState Start(BattleSimulation sim, int source, int sign, bool air = false)
    {
        int edge = (int)(sign > 0 ? sim.Stage.MaxX : sim.Stage.MinX).ToDouble();
        FighterState[] fighters = new FighterState[2];
        fighters[source] = FighterState.Create(source, 1000, edge - 60 * sign, sign > 0 ? Facing.Right : Facing.Left);
        var target = FighterState.Create(1 - source, 1000, edge, sign > 0 ? Facing.Left : Facing.Right);
        fighters[1 - source] = air ? target with
        {
            LogicState = FighterLogicState.Airborne, PositionY = 40, JumpKind = JumpKind.HighJump
        } : target;
        return new BattleState(0, fighters, BattleState.CurrentStateVersion);
    }

    private static BattleStepResult Tick(BattleSimulation sim, BattleState state,
        InputBits one = InputBits.None, InputBits two = InputBits.None) =>
        sim.Step(state, new FrameInput(state.Frame, one, two));

    [Theory]
    [InlineData(1, false, CounterHitPhase.Startup)]
    [InlineData(2, false, CounterHitPhase.Active)]
    [InlineData(3, false, CounterHitPhase.Active)]
    [InlineData(4, false, CounterHitPhase.None)]
    [InlineData(1, true, CounterHitPhase.Startup)]
    [InlineData(2, true, CounterHitPhase.Active)]
    [InlineData(3, true, CounterHitPhase.Active)]
    [InlineData(4, true, CounterHitPhase.None)]
    public void ContactSamplesTheAdvancedPoseIncludingFirstRecoveryTick(int contact, bool air, CounterHitPhase expected)
    {
        var sim = new BattleSimulation(new FightRoster(
            Actor(contact, Punch(new(5, 4, 2)), outgoing: 2m), Actor(2, air: air)));
        var result = Tick(sim, Start(sim, 0, 1, air), A, A);
        for (int i = 0; i < contact; i++)
            result = Tick(sim, result.State);
        BattleEvent hit = Assert.Single(result.Events, e => e.Type == BattleEventType.Hit);
        Assert.Equal(expected, hit.CounterPhase);
        bool counter = expected != CounterHitPhase.None;
        Assert.Equal(counter, hit.CounterHit);
        // Old fixed counterDamage does not opt into air counters. Only the live bonus applies there.
        Assert.Equal(counter ? air ? 30 : 50 : 20, hit.Amount);
        Assert.Equal(air ? 0 : counter ? 9 : 5, result.State.Fighter(1).StunRemainingFrames);
        Assert.Equal(counter ? 4 : 2, result.State.Fighter(0).HitstopRemainingFrames);
        Assert.Equal(counter ? 5 : 3, result.State.Fighter(1).HitstopRemainingFrames);
        Assert.DoesNotContain(result.Events, e => e.Type != BattleEventType.Hit && e.CounterHit);
    }

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(0, -1, true)]
    [InlineData(1, 1, true)]
    [InlineData(1, -1, false)]
    public void ExplicitLaunchSurvivesHitPauseAndRollbackAtEitherWall(int source, int sign, bool air)
    {
        var striker = Actor(1, Punch(new(1, 0, 1, new CounterLaunch(2, 6, 7, 4))));
        var target = Actor(2, air: air);
        var sim = new BattleSimulation(new FightRoster(source == 0 ? striker : target, source == 0 ? target : striker,
            usePlayerRecoveryRules: true));
        var before = Tick(sim, Start(sim, source, sign, air), A, A).State;
        var contact = Tick(sim, before);
        var replay = Tick(sim, before);
        Assert.Equal(contact.Events, replay.Events);
        Assert.Equal(contact.State.Fighters, replay.State.Fighters);
        var victim = contact.State.Fighter(1 - source);
        Assert.True(Assert.Single(contact.Events, e => e.Type == BattleEventType.Hit).CounterHit);
        Assert.Equal(FighterLogicState.AirHitstun, victim.LogicState);
        Assert.False(victim.IsInAirTech);
        Assert.Equal(6, victim.VelocityY);
        Assert.Equal(2 * sign, victim.VelocityX);
        Assert.Equal(7, victim.LandingKnockdownFrames);
        Assert.Equal(4, victim.LandingWakeupFrames);
        var state = contact.State;
        for (int i = 0; i < 4; i++)
        {
            var paused = Tick(sim, state);
            Assert.DoesNotContain(paused.Events, e => e.CounterHit);
            state = paused.State;
            Assert.Equal(victim.PositionY, state.Fighter(1 - source).PositionY);
            Assert.Equal(6, state.Fighter(1 - source).VelocityY);
        }
        var moved = Tick(sim, state).State.Fighter(1 - source);
        Assert.True(moved.PositionY > victim.PositionY);
        Assert.Equal(victim.PositionX, moved.PositionX);
    }

    [Fact]
    public void ProjectileUsesContactPoseAndOnlyFreezesVictim()
    {
        var sim = new BattleSimulation(new FightRoster(
            Actor(1, Punch(new(3, 2, 4), projectile: true), projectile: true), Actor(3)));
        var started = Tick(sim, Start(sim, 0, 1), A).State;
        var spawned = Tick(sim, started).State;
        Assert.Single(spawned.Projectiles);
        var step = Tick(sim, spawned, two: A);
        var hit = Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileHit);
        Assert.Equal(CounterHitPhase.Startup, hit.CounterPhase);
        Assert.Equal(13, hit.Amount);
        Assert.Equal(7, step.State.Fighter(1).StunRemainingFrames);
        Assert.Equal(5, step.State.Fighter(1).HitstopRemainingFrames);
        Assert.Equal(0, step.State.Fighter(0).HitstopRemainingFrames);
    }

    [Fact]
    public void BothTradeSamplesSurviveDoubleKoAndSaturatingDamage()
    {
        var actor = Actor(1, Punch(new(extraDamage: int.MaxValue)));
        var sim = new BattleSimulation(new FightRoster(actor, actor));
        var result = Tick(sim, Tick(sim, Start(sim, 0, 1), A, A).State);
        var hits = result.Events.Where(e => e.CounterHit).ToArray();
        Assert.Equal(2, hits.Length);
        Assert.All(hits, hit =>
        {
            Assert.Equal(CounterHitPhase.Active, hit.CounterPhase);
            Assert.Equal(1000, hit.Amount);
        });
        Assert.Contains(result.Events, e => e.Type == BattleEventType.DoubleKnockout);
        Assert.Empty(Tick(sim, result.State).Events);
    }

    [Fact]
    public void BlockingDoesNotReceiveBonusesOrProduceCounterFeedback()
    {
        var sim = new BattleSimulation(new FightRoster(Actor(1, Punch(new(99, 3, 4, new(3, 4, 5)))), Actor(2)));
        var result = Tick(sim, Tick(sim, Start(sim, 0, 1), A, InputBits.Right).State, two: InputBits.Right);
        Assert.Contains(result.Events, e => e.Type == BattleEventType.Blocked);
        Assert.DoesNotContain(result.Events, e => e.CounterHit);
        var defender = result.State.Fighter(1);
        Assert.Equal(1000, defender.Health);
        Assert.Equal(3, defender.StunRemainingFrames);
        Assert.Equal(1, defender.HitstopRemainingFrames);
        Assert.Equal(FighterLogicState.Blockstun, defender.LogicState);
    }

    [Fact]
    public void OptionalDataLoadsWithoutChangingOldAttacksAndRejectsUnsafeSums()
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "fighters", "Kai.json"));
        var original = FighterDataLoader.Load(json);
        Assert.All(original.Moves.SelectMany(m => m.Attacks), a => Assert.Null(a.CounterHitBonus));
        JsonNode root = JsonNode.Parse(json)!;
        var attack = root["moves"]!.AsArray().First(m => m!["attacks"]?.AsArray().Count > 0)!["attacks"]![0]!;
        attack["counterHitBonus"] = JsonNode.Parse("""
            {"extraDamage":7,"extraHitstunFrames":3,"extraHitstopFrames":2,
             "launch":{"velocityX":{"numerator":5,"denominator":2},"velocityY":{"numerator":6,"denominator":1},
             "knockdownFrames":12}}
            """);
        var loaded = FighterDataLoader.Load(root.ToJsonString());
        var bonus = Assert.Single(loaded.Moves.SelectMany(m => m.Attacks), a => a.CounterHitBonus != null).CounterHitBonus!;
        Assert.Equal(7, bonus.ExtraDamage);
        Assert.Equal(3, bonus.ExtraHitstunFrames);
        Assert.Equal(2, bonus.ExtraHitstopFrames);
        Assert.Equal(2.5, bonus.Launch!.VelocityX.ToDouble());
        Assert.Throws<ArgumentOutOfRangeException>(() => Punch(new(extraHitstopFrames: 58)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Punch(new(extraHitstunFrames: int.MaxValue)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CounterHitBonus(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CounterLaunch(2, 0, 5));
    }
}
