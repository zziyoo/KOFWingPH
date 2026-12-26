using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class FighterBalanceTests
{
    private const InputBits Punch = InputBits.LightPunch;
    private static BattleState Start(int health = 1000, int maxTicks = 0) => new(0, [
        FighterState.Create(0, 1000, -30, Facing.Right) with { Power = 2000, MaxModeRemainingFrames = maxTicks },
        FighterState.Create(1, 1000, 30, Facing.Left) with { Health = health, Power = 2000 }
    ], BattleState.CurrentStateVersion);

    private static FighterDefinition Striker(decimal outgoing = 1m, decimal incoming = 1m, int startup = 1) =>
        new("Echo", [new CommandDefinition("Tap", [], Punch)],
            [new MoveDefinition("Tap", "Tap", startup, 2, 4, attacks: [
                new AttackDefinition(50, 40, 25, 25, damage: 100, counterDamage: 135, guardDamage: 15,
                    hitstunFrames: 10, blockstunFrames: 6, groundKnockback: 3, groundKnockbackFriction: 1,
                    blockKnockback: 2, maxModeImpactSpeedBonus: 1, getPowerHit: 27, givePowerHit: 11,
                    getPowerGuard: 18, givePowerGuard: 8)],
                powerCost: 1000, powerCostInMaxMode: 500)],
            outgoingDamageMultiplier: outgoing, incomingDamageMultiplier: incoming);

    private static BattleStepResult Strike(BattleSimulation sim, BattleState start,
        InputBits opponent = InputBits.None, bool reverse = false)
    {
        var first = sim.Step(start, reverse ? new FrameInput(0, InputBits.None, Punch)
            : new FrameInput(0, Punch, opponent));
        return sim.Step(first.State, new FrameInput(1, InputBits.None, opponent));
    }

    [Theory]
    [InlineData(100, 100, 100)]
    [InlineData(125, 100, 125)]
    [InlineData(100, 75, 75)]
    [InlineData(110, 90, 99)]
    [InlineData(0, 100, 0)]
    [InlineData(150, 0, 0)]
    public void FinalDamageUsesTheAttackingSeatOnEitherSide(int outgoing, int incoming, int expected)
    {
        // Zero used to be a legal multiplier. Both original cases must now fail at construction.
        if (outgoing == 0 || incoming == 0)
        {
            Assert.Throws<ArgumentOutOfRangeException>(outgoing == 0 ? "outgoingDamageMultiplier" : "incomingDamageMultiplier",
                () => Striker(outgoing / 100m, incoming / 100m));
            return;
        }
        var source = Striker(outgoing / 100m, 3m);
        var target = Striker(4m, incoming / 100m);
        foreach (bool reverse in new[] { false, true })
        {
            var roster = reverse ? new FightRoster(target, source) : new FightRoster(source, target);
            var step = Strike(new BattleSimulation(roster), Start(), reverse: reverse);
            var hit = Assert.Single(step.Events, e => e.Type == BattleEventType.Hit);
            Assert.Equal(expected, hit.Amount);
            Assert.Equal(reverse ? 1 : 0, hit.SourceFighterId);
            var victim = step.State.Fighter(hit.TargetFighterId);
            Assert.Equal(1000 - expected, victim.Health);
            Assert.Equal((10, 1, 2011), (victim.StunRemainingFrames, victim.Combo.Count, victim.Power));
            Assert.Equal(1027, step.State.Fighter(hit.SourceFighterId).Power);
        }
    }

    [Theory]
    [InlineData(InputBits.None, 120)]
    [InlineData(InputBits.Right, 18)]
    [InlineData(Punch, 162)]
    public void MaxCostCounterGuardAndNonDamageStateRemainIndependent(InputBits opponent, int expected)
    {
        BattleStepResult Run(decimal outgoing, decimal incoming) => Strike(
            new BattleSimulation(new FightRoster(Striker(outgoing), Striker(incoming: incoming, startup: 4))),
            Start(maxTicks: 90), opponent);
        var control = Run(1m, 1m);
        var scaled = Run(1.5m, 0.8m);
        bool guard = opponent == InputBits.Right;
        var contact = Assert.Single(scaled.Events, e => e.Type == (guard ? BattleEventType.Blocked : BattleEventType.Hit));
        Assert.Equal(expected, contact.Amount);
        Assert.Equal(1000 - expected, scaled.State.Fighter(1).Health);
        Assert.Equal(guard ? 1518 : 1527, scaled.State.Fighter(0).Power);
        Assert.Equal(control.State.Fighter(0), scaled.State.Fighter(0));
        Assert.Equal(control.State.Fighter(1) with { Health = 1000 - expected }, scaled.State.Fighter(1));
        Assert.Equal(control.Contacts, scaled.Contacts);
        Assert.Equal(control.ContactBoxes, scaled.ContactBoxes);
    }

    [Fact]
    public void MirrorUsesBothMultipliersEvenWithOneSharedDefinition()
    {
        var fighter = Striker(1.25m, 0.5m);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        Assert.Equal(937, Strike(sim, Start()).State.Fighter(1).Health);
        Assert.Equal(937, Strike(sim, Start(), reverse: true).State.Fighter(0).Health);
    }

    [Theory]
    [InlineData(121, false, 1, false)]
    [InlineData(120, false, 0, true)]
    [InlineData(17, false, 0, true)]
    [InlineData(17, true, 1, false)]
    public void KoAndTrainingProtectionFollowDamageAndOverkillClamp(
        int health, bool protect, int remaining, bool finished)
    {
        var sim = new BattleSimulation(new FightRoster(Striker(1.5m), Striker(incoming: 0.8m)),
            training: protect ? new TrainingRules { PreventKnockout = true } : null);
        var step = Strike(sim, Start(health));
        Assert.Equal(remaining, step.State.Fighter(1).Health);
        Assert.Equal(finished, step.State.Round.IsFinished);
        Assert.Equal(Math.Min(health, 120), Assert.Single(step.Events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void WeakeningCanPreventKoAndIsAppliedBeforeTheHealthClamp()
    {
        var sim = new BattleSimulation(new FightRoster(Striker(0.5m), Striker()));
        var step = Strike(sim, Start(75));
        Assert.Equal(25, step.State.Fighter(1).Health);
        Assert.False(step.State.Round.IsFinished);
        Assert.Equal(50, Assert.Single(step.Events, e => e.Type == BattleEventType.Hit).Amount);
    }

    [Fact]
    public void ZeroDamagePreservesHitConfirmCancel()
    {
        var fighter = new FighterDefinition("Flint",
            [new CommandDefinition("Tap", [], Punch), new CommandDefinition("End", [], InputBits.HeavyPunch)],
            [new MoveDefinition("Tap", "Tap", 1, 3, 4, attacks: [new AttackDefinition(50, 40, 25, 25, damage: 0)],
                cancels: [new CancelDefinition("End", 1, 3, requiresHitConfirm: true)]),
             new MoveDefinition("End", "End", 2, 1, 4)], outgoingDamageMultiplier: 10m);
        var sim = new BattleSimulation(new FightRoster(fighter, fighter));
        var hit = Strike(sim, Start());
        Assert.Equal(0, Assert.Single(hit.Events, e => e.Type == BattleEventType.Hit).Amount);
        var next = sim.Step(hit.State, new FrameInput(2, InputBits.HeavyPunch, InputBits.None));
        Assert.Equal("End", next.State.Fighter(0).MoveId);
        Assert.Equal(1000, next.State.Fighter(1).Health);
    }

    [Fact]
    public void TrainingRestoresExactlyTheRequestedHealthAndPower()
    {
        var mirror = Striker(3, 2);
        var training = new TrainingRules { HealthRecoveryPerFrame = 7, PowerRecoveryPerFrame = 15 };
        var sim = new BattleSimulation(new FightRoster(mirror, mirror), training: training);
        var result = sim.Step(Start(20), FrameInput.Empty(0));
        Assert.Equal(27, result.State.Fighter(1).Health);
        Assert.Equal(2015, result.State.Fighter(1).Power);
        Assert.Equal(7, training.AppliedRecoveryTotal);
    }

    private static BattleSimulation Duel(MoveDefinition move)
    {
        var rules = new DynamicDamageRules(DamageRatio.One, new(3, 2), new(1, 2), new(1, 2), 0, 0);
        var source = new FighterDefinition("Quartz", [new CommandDefinition("Play", [], Punch)], [move],
            damageRules: rules, outgoingDamageMultiplier: 1.5m);
        var target = new FighterDefinition("Pumice", [], [], damageRules: rules, incomingDamageMultiplier: 0.8m);
        return new BattleSimulation(new FightRoster(source, target));
    }

    [Fact]
    public void RetainedDamageAndSecondContactUseOriginalDivisorAndDefenseBeforeBalance()
    {
        var dynamicHit = new DynamicAttackDamage(103, 103, true, false);
        var sim = Duel(new MoveDefinition("Pair", "Play", 1, 5, 4, attacks: [
            new AttackDefinition(50, 40, 25, 25, 0, 1, hitstunFrames: 10, contactGroup: 1,
                dynamicDamage: dynamicHit, dynamicGuardDamage: new DynamicAttackDamage(13, 13, false, false),
                retainedHitDef: new HitDefExecution("Open", [1])),
            new AttackDefinition(50, 40, 25, 25, 3, 4, hitstunFrames: 10, contactGroup: 2, dynamicDamage: dynamicHit)
        ]));
        var first = Strike(sim, Start());
        // Native 103 × 3/2 × 1/2 → 77, then × 1.2 → 92. Folding the two layers would give 93.
        Assert.Equal(92, Assert.Single(first.Events, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal(103L, first.State.Fighter(0).HitDefPayloads!.Find("Open")!.Value.Damage);
        var state = first.State;
        var later = new List<BattleEvent>();
        while (state.Frame < 6)
        {
            var step = sim.Step(state, FrameInput.Empty(state.Frame));
            later.AddRange(step.Events);
            state = step.State;
        }
        // floor(103/2) × 3/2 × 1/2 × 1/2 → 19, then × 1.2 → 23.
        Assert.Equal(23, Assert.Single(later, e => e.Type == BattleEventType.Hit).Amount);
        Assert.Equal((885, 2), (state.Fighter(1).Health, state.Fighter(1).Combo.Count));
        var blocked = Strike(sim, Start(), InputBits.Right);
        Assert.Equal(12, Assert.Single(blocked.Events, e => e.Type == BattleEventType.Blocked).Amount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ImmediateAndExpiredTechThrowsSettleOnlyOnce(bool techable)
    {
        var sim = Duel(new MoveDefinition("Lift", "Play", 1, 2, 10, throws: [
            new ThrowDefinition("Grip", 75, damage: 80, techable: techable)]));
        var step = Strike(sim, Start());
        Assert.Equal(techable, step.State.PendingThrow != null);
        var events = new List<BattleEvent>(step.Events);
        while (step.State.Frame < 8)
        {
            step = sim.Step(step.State, FrameInput.Empty(step.State.Frame));
            events.AddRange(step.Events);
        }
        Assert.Equal(96, Assert.Single(events, e => e.Type == BattleEventType.ThrowHit).Amount);
        Assert.Equal(904, step.State.Fighter(1).Health);
    }

    [Fact]
    public void TimelineThrowResumesBetweenHitsWithoutReapplyingFirstEvent()
    {
        var payload = new DynamicAttackDamage(101, 101, false, false);
        var timeline = new ThrowTimeline(5, 0, [new ThrowBindSegment(0, 4, 40, 0)],
            [new ThrowDamageEvent(1, payload), new ThrowDamageEvent(3, payload)],
            new ThrowRelease(4, 6, 1, 3, 2), "Held", "Away", "Hold");
        var sim = Duel(new MoveDefinition("Lift", "Play", 1, 1, 12,
            throws: [new ThrowDefinition("Grip", 75, techable: false, timeline: timeline)]));
        var capture = Strike(sim, Start());
        Assert.Equal(0, Assert.Single(capture.Events, e => e.Type == BattleEventType.ThrowHit).Amount);
        var first = sim.Step(capture.State, FrameInput.Empty(2));
        // floor(101 × 3/2) × 1/2 × 1/2 → 38, then × 1.2 → 46.
        Assert.Equal(46, Assert.Single(first.Events, e => e.Type == BattleEventType.ThrowDamage).Amount);
        var live = first.State;
        Assert.Equal(1, live.ThrowLock!.DamageMask);
        // Fault injection: revisit the same tick with its event already committed in the mask.
        var duplicate = new BattleState(live.Frame, live.Fighters, live.StateVersion,
            throwLock: live.ThrowLock with { Tick = 0 });
        var skipped = sim.Step(duplicate, FrameInput.Empty(duplicate.Frame));
        Assert.DoesNotContain(skipped.Events, e => e.Type == BattleEventType.ThrowDamage);
        Assert.Equal(live.Fighter(1).Health, skipped.State.Fighter(1).Health);
        Assert.Equal(1, skipped.State.ThrowLock!.DamageMask);

        var restored = new BattleState(live.Frame, live.Fighters, live.StateVersion, throwLock: live.ThrowLock);
        var replay = new BattleSimulation(sim.Roster);
        var remaining = new List<BattleEvent>();
        while (live.Frame < 8)
        {
            var input = FrameInput.Empty(live.Frame);
            var next = sim.Step(live, input);
            var copy = replay.Step(restored, input);
            Assert.Equal(next.State.Fighters, copy.State.Fighters);
            Assert.Equal(next.State.ThrowLock, copy.State.ThrowLock);
            Assert.Equal(next.Events, copy.Events);
            remaining.AddRange(next.Events);
            live = next.State;
            restored = copy.State;
        }
        Assert.Equal(46, Assert.Single(remaining, e => e.Type == BattleEventType.ThrowDamage).Amount);
        Assert.Equal(908, live.Fighter(1).Health);
    }
}
