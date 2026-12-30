using NewKOF.AiPolicies;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed partial class ReflectionHelperTests
{
    [Theory]
    [InlineData(0, 1000, 111)]
    [InlineData(1, 1000, 111)]
    [InlineData(0, 100, 100)]
    [InlineData(1, 100, 100)]
    public void HelperCreditRequiresProvenDelayedPaymentAndSurvivesRestore(int seat, int health, int damage)
    {
        string name = seat == 0 ? "hit_p1" : "hit_p2";
        int target = 1 - seat;
        var (roster, state) = Setup(name, enabled: true, health: health);
        var live = Sim(roster);
        var replay = Sim(roster);
        var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(state));
        var baseline = new CreditRound(roster);
        var ledger = new CreditRound(roster, reflections: true);
        var replayLedger = new CreditRound(roster, reflections: true);
        var trajectory = new List<ReflectionStudy.Frame>();

        // Keep the nonlethal trajectory live for one extra frame to catch a second payment.
        for (int frame = 0; frame <= (health == damage ? 44 : 45); frame++)
        {
            // Resume before interception, while queued, in flight and before delayed settlement.
            if (frame is 31 or 32 or 33 or 43 or 44)
            {
                restored = BattleCheckpoint.Read(BattleCheckpoint.Write(restored));
                replay = Sim(roster);
            }
            Assert.Equal(frame, state.Frame);
            var input = Input(name, frame);
            var step = live.Step(state, input);
            var repeated = replay.Step(restored, input);
            CreditAudit.CheckShadow(step, repeated);
            trajectory.Add(new(state, step));
            baseline.Push(state, step);
            ledger.Push(state, step);
            replayLedger.Push(restored, repeated);

            if (frame == 31)
            {
                var incoming = Assert.Single(state.Projectiles);
                Assert.False(incoming.IsHelperReturn);
                Assert.Equal((1, target), (incoming.ProjectileId, incoming.OwnerFighterId));
                var response = Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileReflected);
                Assert.Equal((seat, target), (response.SourceFighterId, response.TargetFighterId));
                Assert.Equal(incoming.ProjectileId, response.ProjectileId);
                Assert.Empty(step.State.Projectiles);
                var helper = Assert.IsType<ReflectionHelperState>(step.State.Fighter(seat).ReflectionHelper);
                Assert.Equal(incoming.ProjectileId, helper.ConsumedProjectileId);
                Assert.Equal(0, helper.Time);
            }
            if (frame == 32)
            {
                var shot = Assert.Single(step.State.Projectiles);
                Assert.True(shot.IsHelperReturn);
                Assert.Equal((2, seat, seat, "shield"), (shot.ProjectileId, shot.OwnerFighterId,
                    shot.DefinitionOwner, shot.SourceMoveId));
                Assert.Equal(state.NextProjectileId, shot.ProjectileId);
            }
            if (frame == 43)
            {
                var hit = Assert.Single(step.Events, e => e.Type == BattleEventType.ProjectileHit);
                Assert.Equal((seat, target, damage), (hit.SourceFighterId, hit.TargetFighterId, hit.Amount));
                Assert.Equal(2, hit.ProjectileId);
                Assert.Equal(hit.ProjectileId, Assert.Single(step.ContactBoxes).ProjectileId);
                Assert.Empty(step.State.Projectiles);
                Assert.Equal(new PendingReturnDamage(seat, 2, "shield", damage), step.State.Fighter(target).PendingReturn);
                Assert.False(step.State.Round.IsFinished);
            }
            if (frame == 44)
            {
                Assert.DoesNotContain(step.Events, e => e.Type == BattleEventType.ProjectileHit);
                Assert.Null(step.State.Fighter(target).PendingReturn);
                Assert.Equal(health == damage, step.State.Round.IsFinished);
                Assert.Throws<InvalidDataException>(() => ledger.Push(state, step));
                if (health == damage)
                {
                    Assert.Equal(seat, step.State.Round.WinnerFighterId);
                    Assert.Equal(RoundEndReason.Knockout, step.State.Round.Reason);
                    AssertCleared(step.State);
                }
            }

            int paid = frame >= 44 ? damage : 0;
            Assert.Equal(health - paid, step.State.Fighter(target).Health);
            Assert.Equal(1500, step.State.Fighter(seat).Health);
            CheckHelperLedger(baseline, seat, paid, credited: false);
            CheckHelperLedger(ledger, seat, paid, credited: true);
            CheckHelperLedger(replayLedger, seat, paid, credited: true);
            Assert.Equal(ledger.Flags.ToArray(), replayLedger.Flags.ToArray());
            state = step.State;
            restored = repeated.State;
        }
        var rewards = RewardStudy.Measure(name, new(roster, trajectory), Sim(roster));
        var debit = Assert.Single(rewards.Facts, f => f.Term == RewardTerm.ReturnDamage);
        Assert.Equal((44, seat, damage), (debit.Frame, debit.Seat, debit.Units));
        Assert.Equal(43, Assert.Single(rewards.Facts, f => f.Term == RewardTerm.HitContacts).Frame);
        Assert.DoesNotContain(rewards.Facts, f => f.Term is RewardTerm.OrdinaryDamage or RewardTerm.OwnershipChanges);
        var result = rewards.Evaluate(new((RewardTerm.ReturnDamage, 2)));
        Assert.Equal(damage * 2L, seat == 0 ? result.P1.Score : result.P2.Score);
        Assert.Empty(ledger.Flags);
        Assert.NotEmpty(baseline.Flags);
    }

    private static void CheckHelperLedger(CreditRound ledger, int seat, int paid, bool credited)
    {
        for (int i = 0; i < 2; i++)
        {
            var counts = ledger.Seats[i];
            int dealt = i == seat ? paid : 0;
            int assigned = credited ? dealt : 0;
            Assert.Equal(dealt, counts.Dealt);
            Assert.Equal(dealt - assigned, counts.UnresolvedDamage);
            Assert.Equal(assigned, counts.MoveDamage);
            Assert.Equal(assigned, counts.ProjectileDamage);
            Assert.Equal(assigned, counts.CommandDamage);
            Assert.Equal(0, counts.BlockDamage);
        }
        if (!credited || paid == 0)
        {
            Assert.Empty(ledger.Returns);
            return;
        }
        var debit = Assert.Single(ledger.Returns);
        Assert.Equal(new MoveKey(1 - seat, 19, "cast"), debit.Cast);
        Assert.Equal(new MoveKey(seat, 12, "shield"), debit.Response);
        Assert.Equal((2, 1, paid), (debit.Entity, debit.Turns, debit.Amount));
        Assert.Equal(1, debit.Consumed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EndingTheRoundBeforeSettlementCancelsTheReturn(bool parentDies)
    {
        string name = parentDies ? "repeat_p1" : "hit_p1";
        var (roster, start) = Setup(name, enabled: true);
        // Only vary the initial rules or HP. Both projectiles and the sensor are
        // produced by the core from the same commands as in the original probes.
        var state = parentDies
            ? new BattleState(0, [start.Fighter(0) with { Health = 40 }, start.Fighter(1)], start.StateVersion)
            : Copy(start, timer: 44);
        var simulation = Sim(roster);
        var replay = Sim(roster);
        var ledger = new CreditRound(roster, reflections: true);
        var events = new List<BattleEvent>();
        var trajectory = new List<ReflectionStudy.Frame>();
        bool inFlight = false;
        while (!state.Round.IsFinished && state.Frame < 45)
        {
            var input = Input(name, state.Frame);
            var step = simulation.Step(state, input);
            var restored = BattleCheckpoint.Read(BattleCheckpoint.Write(state));
            CreditAudit.CheckShadow(step, replay.Step(restored, input));
            ledger.Push(state, step);
            events.AddRange(step.Events);
            trajectory.Add(new(state, step));
            state = step.State;
            inFlight |= state.Projectiles.Any(p => p.IsHelperReturn);
        }
        var result = RewardStudy.Measure(name, new(roster, trajectory), Sim(roster))
            .Evaluate(new((RewardTerm.OrdinaryDamage, 1), (RewardTerm.ReturnDamage, 1)));
        Assert.Equal((0L, 0L), (result.P1.Score, result.P2.Score));
        Assert.Equal(parentDies ? 40 : 0, result.P2.UnassignedOutgoingDamage);
        Assert.Equal(parentDies ? 40 : 0, result.P1.Lines["Taken"].Units);
        Assert.Equal(parentDies ? 0 : 1, result.P1.Lines["HitContacts"].Units);
        Assert.True(inFlight);
        Assert.True(state.Round.IsFinished);
        AssertCleared(state);
        Assert.Single(events, e => e.Type == BattleEventType.ProjectileReflected);
        Assert.Empty(ledger.Returns);
        Assert.Equal(1000, state.Fighter(1).Health);
        Assert.Equal(0, ledger.Seats[0].Dealt);
        Assert.All(ledger.Seats, seat => Assert.Equal(0, seat.BlockDamage));
        if (parentDies)
        {
            Assert.Single(events, e => e.Type == BattleEventType.Knockout);
            Assert.Equal(0, state.Fighter(0).Health);
            Assert.Equal(40, ledger.Seats[1].UnresolvedDamage); // Two definitions on the incoming move.
        }
        else
        {
            Assert.Single(events, e => e.Type == BattleEventType.TimeOver);
            var unpaid = Assert.Single(events, e => e.Type == BattleEventType.ProjectileHit);
            Assert.Equal((43, 111), (unpaid.Frame, unpaid.Amount));
            Assert.Equal(0, ledger.Seats[1].Dealt);
        }
    }

    public enum HelperFault { WrongConsumedId, MissingBirth, WrongHitAmount, MissingContactBox, WrongPending, WrongDebit }

    [Theory]
    [InlineData(HelperFault.WrongConsumedId, 31)]
    [InlineData(HelperFault.MissingBirth, 32)]
    [InlineData(HelperFault.WrongHitAmount, 43)]
    [InlineData(HelperFault.MissingContactBox, 43)]
    [InlineData(HelperFault.WrongPending, 43)]
    [InlineData(HelperFault.WrongDebit, 44)]
    public void HelperCreditNeverGuessesThroughMissingEvidence(HelperFault fault, int damagedFrame)
    {
        const string name = "hit_p1";
        var (roster, state) = Setup(name, enabled: true);
        var live = Sim(roster);
        var baseline = new CreditRound(roster);
        var strict = new CreditRound(roster, reflections: true);
        var priorEvidence = state;
        for (int frame = 0; frame <= 44; frame++)
        {
            // Only alter the audit copy. The simulation continues from its real prior state.
            var step = live.Step(state, Input(name, frame));
            var evidence = step;
            if (frame == damagedFrame)
            {
                evidence = DamageEvidence(step, fault);
                Assert.Throws<InvalidDataException>(() => CreditAudit.CheckShadow(step, evidence));
            }
            baseline.Push(priorEvidence, evidence);
            strict.Push(priorEvidence, evidence);
            int paid = 1000 - evidence.State.Fighter(1).Health;
            Assert.Equal(frame == 44 ? 111 : 0, 1000 - step.State.Fighter(1).Health);
            Assert.Equal(frame == 44 ? (fault == HelperFault.WrongDebit ? 110 : 111) : 0, paid);
            CheckHelperLedger(baseline, 0, paid, credited: false);
            CheckHelperLedger(strict, 0, paid, credited: false);
            priorEvidence = evidence.State;
            state = step.State;
        }
        Assert.NotEmpty(baseline.Flags);
        Assert.True(strict.Flags.GetValueOrDefault("helperReturnUnassigned") > 0);
    }

    private static BattleStepResult DamageEvidence(BattleStepResult step, HelperFault fault)
    {
        var state = step.State;
        var events = step.Events.ToArray();
        var boxes = step.ContactBoxes;
        if (fault is HelperFault.WrongPending or HelperFault.WrongDebit)
        {
            var fighters = state.Fighters.ToArray();
            var victim = fighters[1];
            fighters[1] = fault == HelperFault.WrongPending
                ? victim with { PendingReturn = victim.PendingReturn! with { Damage = 110 } }
                : victim with { Health = victim.Health + 1 };
            state = new BattleState(state.Frame, fighters, state.StateVersion, state.Round,
                state.Projectiles, state.NextProjectileId, state.RoundTimerRemainingFrames, state.PendingThrow,
                state.ScriptedPause, state.ThrowLock, state.SuperPause, state.RoundOutro, state.SourceObjects);
        }
        else if (fault == HelperFault.MissingBirth)
        {
            Assert.True(Assert.Single(state.Projectiles).IsHelperReturn);
            state = new BattleState(state.Frame, state.Fighters, state.StateVersion, state.Round,
                [], state.NextProjectileId, state.RoundTimerRemainingFrames, state.PendingThrow,
                state.ScriptedPause, state.ThrowLock, state.SuperPause, state.RoundOutro, state.SourceObjects);
        }
        else if (fault == HelperFault.MissingContactBox)
        {
            Assert.Equal(2, Assert.Single(boxes).ProjectileId);
            boxes = [];
        }
        else
        {
            bool consumed = fault == HelperFault.WrongConsumedId;
            var type = consumed ? BattleEventType.ProjectileReflected : BattleEventType.ProjectileHit;
            var witness = Assert.Single(events, e => e.Type == type);
            events[Array.IndexOf(events, witness)] = consumed
                ? witness with { ProjectileId = 2 }
                : witness with { Amount = witness.Amount - 1 };
        }
        return new BattleStepResult(step.FrameBefore, step.FrameAfter, step.Input, state, step.Contacts,
            events, step.EventAnchors, boxes, step.ObjectContacts, step.TargetAcquisitions);
    }
}
