using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class FighterBalanceBoundaryTests
{
    private static readonly CommandDefinition Pulse = new("Pulse", [], InputBits.LightPunch);

    private static BattleState Duel(int health) => new(0, [
        FighterState.Create(0, 1000, -30, Facing.Right),
        FighterState.Create(1, Math.Max(1000, health), 30, Facing.Left) with { Health = health }
    ], BattleState.CurrentStateVersion);

    [Theory]
    [InlineData(BattleEventType.Hit)]
    [InlineData(BattleEventType.Blocked)]
    [InlineData(BattleEventType.ThrowHit)]
    [InlineData(BattleEventType.ThrowDamage)]
    [InlineData(BattleEventType.ProjectileHit)]
    [InlineData(BattleEventType.ProjectileBlocked)]
    public void AllSixRoutesCanExhaustIntMaxHealthWithoutWrapping(BattleEventType route)
    {
        var hit = new AttackDefinition(60, 40, 16, 16, damage: int.MaxValue, guardDamage: int.MaxValue,
            hitstunFrames: 8, blockstunFrames: 4);
        var move = route switch
        {
            BattleEventType.ThrowHit => new MoveDefinition("Grab", "Pulse", 1, 1, 8,
                throws: [new ThrowDefinition("Grab", 75, damage: int.MaxValue, techable: false)]),
            BattleEventType.ThrowDamage => new MoveDefinition("Hold", "Pulse", 1, 1, 8,
                throws: [new ThrowDefinition("Hold", 75, techable: false, timeline:
                    new ThrowTimeline(3, 0, [new ThrowBindSegment(0, 2, 45, 0)],
                        [new ThrowDamageEvent(1, new DynamicAttackDamage(1_000_000, 1_000_000, false, false))],
                        new ThrowRelease(4, 6, 1, 3, 2), "Caught", "Drop", "Hold"))]),
            BattleEventType.ProjectileHit or BattleEventType.ProjectileBlocked =>
                new MoveDefinition("Wave", "Pulse", 1, 1, 8, projectiles: [
                    new ProjectileDefinition("Wave", hit, 0, timeline: new ProjectileTimeline(4, [
                        new ProjectileHitSpan(1, 3, new FixedRect(-16, 16, -16, 16), hit, guardDamage: int.MaxValue)
                    ], contactOnSpawnFrame: true))]),
            _ => new MoveDefinition("Strike", "Pulse", 1, 1, 8, attacks: [hit])
        };
        var native = new DynamicDamageRules(new(1_000_000, 1), DamageRatio.One, DamageRatio.One, DamageRatio.One, 0, 0);
        var attacker = new FighterDefinition("Spark", [Pulse], [move], damageRules: native, outgoingDamageMultiplier: 10m);
        var defender = new FighterDefinition("Slate", [], [], incomingDamageMultiplier: 10m);
        var sim = new BattleSimulation(new FightRoster(attacker, defender));
        var guard = route is BattleEventType.Blocked or BattleEventType.ProjectileBlocked;
        var startup = sim.Step(Duel(int.MaxValue), new FrameInput(0, InputBits.LightPunch, InputBits.None));
        var step = sim.Step(startup.State, new FrameInput(1, InputBits.None, guard ? InputBits.Right : InputBits.None));
        if (route == BattleEventType.ThrowDamage)
        {
            Assert.Equal(int.MaxValue, step.State.Fighter(1).Health);
            step = sim.Step(step.State, FrameInput.Empty(2));
        }
        Assert.Equal(0, step.State.Fighter(1).Health);
        Assert.Equal(RoundOutcome.P1Win, step.State.Round.Outcome);
        Assert.Equal(route == BattleEventType.ProjectileBlocked ? 4 : int.MaxValue,
            Assert.Single(step.Events, e => e.Type == route).Amount);
    }

    [Theory]
    [InlineData(1000, false)]
    [InlineData(5, false)]
    [InlineData(5, true)]
    [InlineData(1, true)]
    public void NativePositiveFloorComesBeforeBalanceEvenAtLowHealth(int health, bool guard)
    {
        var damage = new DynamicAttackDamage(1, 1, false, false);
        var rules = new DynamicDamageRules(DamageRatio.One, DamageRatio.One, new(1, 10), DamageRatio.One, 0, 0);
        var move = new MoveDefinition("Pin", "Pulse", 1, 2, 4, attacks: [
            new AttackDefinition(60, 40, 16, 16, dynamicDamage: damage, dynamicGuardDamage: damage)]);
        var attacker = new FighterDefinition("Pin", [Pulse], [move], damageRules: rules, outgoingDamageMultiplier: 2m);
        var defender = new FighterDefinition("Shield", [], [], damageRules: rules, incomingDamageMultiplier: 2m);
        var sim = new BattleSimulation(new FightRoster(attacker, defender));
        var startup = sim.Step(Duel(health), new FrameInput(0, InputBits.LightPunch, InputBits.None));
        var hit = sim.Step(startup.State, new FrameInput(1, InputBits.None, guard ? InputBits.Right : InputBits.None));
        // Native 1 × 0.1 has a floor of 1. Balance then gives 4, even with only 5 HP left.
        var type = guard ? BattleEventType.Blocked : BattleEventType.Hit;
        Assert.Equal(Math.Min(health, 4), Assert.Single(hit.Events, e => e.Type == type).Amount);
        Assert.Equal(Math.Max(0, health - 4), hit.State.Fighter(1).Health);
        Assert.Equal(health <= 4, hit.State.Round.IsFinished);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SimultaneousScaledCountersBeatTimeoutAndFreezeExactlyOnce(bool outro)
    {
        var move = new MoveDefinition("Pulse", "Pulse", 1, 3, 4, attacks: [
            new AttackDefinition(60, 40, 16, 16, damage: 50, counterDamage: 135, hitstopFrames: 2)]);
        var left = new FighterDefinition("East", [Pulse], [move], outgoingDamageMultiplier: 1.5m, incomingDamageMultiplier: 0.6m);
        var right = new FighterDefinition("West", [Pulse], [move], outgoingDamageMultiplier: 1.25m, incomingDamageMultiplier: 0.8m);
        var sim = new BattleSimulation(new FightRoster(left, right), playRoundEndOutro: outro);
        var initial = new BattleState(0, [
            FighterState.Create(0, 1000, -30, Facing.Right) with { Health = 101 },
            FighterState.Create(1, 1000, 30, Facing.Left) with { Health = 162 }
        ], BattleState.CurrentStateVersion, roundTimerRemainingFrames: 2);
        var startup = sim.Step(initial, new FrameInput(0, InputBits.LightPunch, InputBits.LightPunch));
        var impact = sim.Step(startup.State, FrameInput.Empty(1));
        Assert.Equal(outro, impact.State.RoundOutro.IsActive);
        Assert.All(impact.State.Fighters, fighter => Assert.Equal(0, fighter.Health));
        Assert.Equal(101, Assert.Single(impact.Events, e => e.Type == BattleEventType.Hit && e.TargetFighterId == 0).Amount);
        Assert.Equal(162, Assert.Single(impact.Events, e => e.Type == BattleEventType.Hit && e.TargetFighterId == 1).Amount);

        var events = new List<BattleEvent>(impact.Events);
        var state = impact.State;
        while (!state.Round.IsFinished && state.Frame < 245)
        {
            var next = sim.Step(state, new FrameInput(state.Frame, InputBits.LightPunch, InputBits.LightPunch));
            events.AddRange(next.Events);
            state = next.State;
        }
        Assert.Equal(RoundOutcome.DoubleKO, state.Round.Outcome);
        Assert.Single(events, e => e.Type == BattleEventType.DoubleKnockout);
        Assert.Single(events, e => e.Type == BattleEventType.RoundEnded);
        Assert.DoesNotContain(events, e => e.Type is BattleEventType.TimeOver or BattleEventType.Knockout);
        Assert.Equal(2, events.Count(e => e.Type == BattleEventType.Hit));
        for (int i = 0; i < 4; i++)
        {
            var frozen = sim.Step(state, new FrameInput(state.Frame, InputBits.LightPunch, InputBits.Left));
            Assert.Equal(state.Frame + 1, frozen.State.Frame);
            Assert.Equal(state.Fighters, frozen.State.Fighters);
            Assert.Equal(state.Round, frozen.State.Round);
            Assert.Equal(0, frozen.State.RoundTimerRemainingFrames);
            Assert.Empty(frozen.Events);
            Assert.Empty(frozen.Contacts);
            state = frozen.State;
        }
    }
}
