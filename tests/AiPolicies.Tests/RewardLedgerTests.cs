using System.Text;
using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.AiPolicies.ReflectionStudy;
using static NewKOF.AiPolicies.RewardTerm;

namespace NewKOF.AiPolicies.Tests;

public sealed class RewardLedgerTests
{
    private static RewardLedger Read(Scenario scenario) => RewardStudy.Measure(scenario.ToString(), Play(scenario));
    private static long Count(SeatEvaluation seat, RewardTerm term) => seat.Lines[term.ToString()].Units;

    [Fact]
    public void ScoreIsAPureProjectionAndDirectionOfTradeIsNotNetted()
    {
        var ledger = RewardStudy.Measure("Trade", TradeStudy.Play(false));
        var first = ledger.Evaluate();
        Assert.Equal((0L, 0L), (first.P1.Score, first.P2.Score));
        var weights = new RewardWeights((Taken, -1), (OrdinaryDamage, 2), (FrozenFrames, -3));
        var paid = ledger.Evaluate(weights);
        Assert.Equal(first.EvidenceSha256, paid.EvidenceSha256);
        Assert.NotEqual(first.EvaluationSha256, paid.EvaluationSha256);
        Assert.Equal(first.EvaluationSha256, ledger.Evaluate().EvaluationSha256);
        Assert.Equal((37L, 53L), (Count(paid.P1, OrdinaryDamage), Count(paid.P2, OrdinaryDamage)));
        Assert.Equal((9L, 57L), (paid.P1.Score, paid.P2.Score));
        Assert.Equal(8, paid.Frames);
        foreach (var seat in new[] { paid.P1, paid.P2 })
        {
            Assert.Equal(1, Count(seat, HitContacts));
            Assert.Equal(4, Count(seat, FrozenFrames));
            Assert.Equal(4, Count(seat, UnfrozenFrames));
            Assert.Equal(seat.Score, seat.Lines.Values.Sum(x => x.Points));
        }
        Assert.Equal(2, ledger.Facts.Count(f => f.Frame == 1 && f.Term == OrdinaryDamage));
        Assert.All(ledger.Facts.Where(f => f.Frame is >= 2 and <= 5), f => Assert.Equal(FrozenFrames, f.Term));
        Assert.Equal(ledger.Facts.Count, ledger.Facts.DistinctBy(f => (f.Round, f.Frame, f.Seat, f.Term)).Count());
    }

    [Fact]
    public void ReflectedPaymentNeverAppearsInOrdinaryDamageOrOnTheOriginalLauncher()
    {
        var weights = new RewardWeights((OrdinaryDamage, 13), (ReturnDamage, 2), (OwnershipChanges, 3));
        var a = Read(Scenario.Boost).Evaluate(weights);
        var b = Read(Scenario.Mirror).Evaluate(weights);
        Assert.Equal((0L, 123L), (a.P1.Score, a.P2.Score));
        Assert.Equal(a.P1.Lines, b.P2.Lines);
        Assert.Equal(a.P2.Lines, b.P1.Lines);
        var rally = Read(Scenario.Rally).Evaluate(weights);
        Assert.Equal((103L, 3L), (rally.P1.Score, rally.P2.Score));
        var clash = Read(Scenario.TurnClash).Evaluate(weights);
        Assert.Equal(1, clash.P2.ResponsesWithoutConfirmedTurn);
        Assert.Equal(1, clash.Diagnostics["turnAndClashSameTick"]);
        Assert.Equal((0L, 0L), (clash.P1.Score, clash.P2.Score));
        Assert.Equal(0, Count(Read(Scenario.ReturnClash).Evaluate().P2, ReturnDamage));
    }

    [Fact]
    public void GuardDoesNotPayStunAsDamageAndLateInputCannotDuplicateIt()
    {
        var guard = TradeStudy.Play(false, true);
        var corrected = LateInputs.Exercise(guard, 0, 1);
        var weights = new RewardWeights((Guards, 7), (HitContacts, 100), (Taken, -1));
        var direct = RewardStudy.Measure("guard", guard).Evaluate(weights);
        var late = RewardStudy.Measure("guard", corrected.Corrected).Evaluate(weights);
        Assert.Equal(direct.EvaluationSha256, late.EvaluationSha256);
        Assert.Equal((0L, 7L), (late.P1.Score, late.P2.Score));
        var projectile = Read(Scenario.Guard).Evaluate(weights);
        Assert.Equal((7L, 0L), (projectile.P1.Score, projectile.P2.Score));
        Assert.Equal(0, Count(projectile.P1, Taken));
    }

    [Fact]
    public void KnockoutOnlyPaysRemainingLifeAndDoubleKoIsNotASingleWinner()
    {
        var weights = new RewardWeights((Knockouts, 30), (KnockedOut, -18), (DoubleKO, 7));
        var end = Read(Scenario.Knockout).Evaluate(weights);
        Assert.Equal((-18L, 30L), (end.P1.Score, end.P2.Score));
        Assert.Equal(35, Count(end.P2, ReturnDamage));
        Assert.Equal(1, end.RoundsEnded);
        Assert.False(end.MatchEnded);
        Assert.Equal(0, Count(end.P2, RewardTerm.MatchResult));
        var both = RewardStudy.Measure("both", TradeStudy.Play(true)).Evaluate(weights);
        Assert.Equal((7L, 7L), (both.P1.Score, both.P2.Score));
        Assert.Equal((17L, 23L), (Count(both.P1, OrdinaryDamage), Count(both.P2, OrdinaryDamage)));
        Assert.Equal(0, Count(both.P1, RoundResult));
    }

    [Fact]
    public void MissingBoxDuplicateFrameAndInvalidBitsAreRejected()
    {
        var trial = Play(Scenario.Boost);
        var last = trial.Frames.Single(f => f.Step.Events.Any(e => e.Type == BattleEventType.ProjectileHit));
        var step = last.Step;
        trial.Frames[step.FrameBefore] = last with { Step = new BattleStepResult(step.FrameBefore, step.FrameAfter,
            step.Input, step.State, step.Contacts, step.Events, step.EventAnchors, [], step.ObjectContacts, step.TargetAcquisitions) };
        Assert.Throws<InvalidDataException>(() => RewardStudy.Measure("damaged", trial));
        trial.Frames[step.FrameBefore] = last;
        trial.Frames.Insert(3, trial.Frames[2]);
        Assert.Throws<InvalidDataException>(() => RewardStudy.Measure("duplicate", trial));

        var conflict = RewardStudy.Conflicts();
        var report = RewardStudy.Measure("socd", conflict).Evaluate(new((DirectionConflicts, -9)));
        Assert.Equal((-9L, -9L), (report.P1.Score, report.P2.Score));
        Assert.Equal("unknown", report.InvalidActionIntent);
        var initial = conflict.Frames[0].Before;
        var bad = new BattleSimulation(conflict.Roster).Step(initial, new(0, InputBits.SourceC, 0));
        conflict.Frames[0] = new(initial, bad);
        Assert.Throws<InvalidDataException>(() => RewardStudy.Measure("invalid", conflict));
    }

    [Fact]
    public void CommittedExchangeHasNoImputedLabelsOrPolicySeedAndTimeoutCannotBecomeKo()
    {
        var game = Exchange.Record(new("Kai", "Rei", 5),
            Enumerable.Range(1, 5).SelectMany(round => Enumerable.Range(0, 300)
                .Select(f => new CommittedInput(round, FrameInput.Empty(f)))));
        var data = game.Encode();
        var result = RewardLedger.ReadExchange(data);
        var report = result.Evaluate(new((UnfrozenFrames, 1), (Knockouts, 100)));
        Assert.Equal("unavailable", report.PlayerActionLabels);
        Assert.Null(report.Source.PolicySeed);
        Assert.Equal("committed", report.Source.Id);
        Assert.True(report.MatchEnded);
        Assert.Equal(5, report.RoundsEnded);
        Assert.Equal((1500L, 1500L), (report.P1.Score, report.P2.Score));
        Assert.Equal(0, Count(report.P1, Knockouts));
        Assert.Equal(5, result.Facts.Count(f => f.Frame == 0 && f.Seat == 1));
        data[100] ^= 1;
        Assert.Throws<InvalidDataException>(() => RewardLedger.ReadExchange(data));
    }

    [Fact]
    public void FactsJoinTheVerifiedTransitionStreamByRoundFrameAndSeat()
    {
        const uint seed = 63501;
        var match = Exchange.Generate(new("Kai", "Rei", 5), seed);
        var ledger = RewardLedger.ReadMatch(match);
        var weights = new RewardWeights((OrdinaryDamage, 1), (ReturnDamage, 1), (Taken, -1),
            (RoundResult, 100), (RewardTerm.MatchResult, 200));
        var report = ledger.Evaluate(weights);
        Assert.Equal(seed, report.Source.PolicySeed);
        Assert.Equal("unavailable", report.PlayerActionLabels);
        var lookup = ledger.Facts.ToLookup(f => (f.Round, f.Frame, f.Seat));
        foreach (int seat in new[] { 0, 1 })
        {
            long total = 0;
            foreach (var t in match.Reinforcement(seat))
            {
                var facts = lookup[(t.Observation.Round, t.Observation.Frame, seat)];
                Assert.Single(facts, f => f.Term is UnfrozenFrames or FrozenFrames);
                long expected = t.Dealt - t.Taken + 100 * t.RoundResult + 200 * t.MatchResult;
                Assert.Equal(expected, facts.Sum(f => f.Points(weights)));
                total += expected;
            }
            Assert.Equal(total, seat == 0 ? report.P1.Score : report.P2.Score);
        }
    }

    [Fact]
    public void WeightNormalizationAndIntegerBoundsAreExplicit()
    {
        var a = RewardWeights.Parse("""{"version":1,"weights":{"Taken":-1,"Guards":0,"ReturnDamage":2}}"""u8.ToArray());
        var b = new RewardWeights((ReturnDamage, 2), (Taken, -1));
        Assert.Equal(a.Sha256, b.Sha256);
        Assert.Throws<ArgumentException>(() => new RewardWeights((Guards, 1), (Guards, 2)));
        Assert.Throws<ArgumentException>(() => new RewardWeights((Guards, -1001)));
        Assert.Throws<InvalidDataException>(() => RewardWeights.Parse(new byte[4097]));
    }

    [Theory]
    [InlineData("""{"version":0,"weights":{}}""")]
    [InlineData("""{"version":1,"weights":{"InvalidIntent":1}}""")]
    [InlineData("""{"version":1,"weights":{"Guards":1.5}}""")]
    [InlineData("""{"version":1,"weights":{"0":1}}""")]
    [InlineData("""{"version":1,"weights":{},"actionLabels":["HP"]}""")]
    [InlineData("""{"version":1,"version":1,"weights":{}}""")]
    public void RejectStaleSchemaInventedLabelsAndNonIntegerWeights(string json) =>
        Assert.Throws<InvalidDataException>(() => RewardWeights.Parse(Encoding.UTF8.GetBytes(json)));
}
