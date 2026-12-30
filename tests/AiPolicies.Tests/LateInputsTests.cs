using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;
using static NewKOF.BattleCore.Simulation.BattleEventType;

namespace NewKOF.AiPolicies.Tests;

public sealed class LateInputsTests
{
    private static BattleEvent[] Events(ReflectionStudy.Trial trial) =>
        trial.Frames.SelectMany(f => f.Step.Events).ToArray();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LatePunchRestoresBothHitsExactlyOnce(int remoteSeat)
    {
        var truth = TradeStudy.Play(false);
        var (corrected, replayed, duplicates) = LateInputs.Exercise(truth, 0, remoteSeat);
        Assert.Equal((8, 8), (replayed, duplicates));
        Assert.Equal(truth.Frames.Count, corrected.Frames.Count);
        foreach (var (expected, actual) in truth.Frames.Zip(corrected.Frames))
        {
            Assert.NotSame(expected.Step, actual.Step);
            CreditAudit.CheckShadow(expected.Step, actual.Step);
        }
        var events = Events(corrected);
        Assert.Equal(2, events.Count(e => e.Type == Hit));
        Assert.Equal(events.Length, events.Select(e => e.EventId).Distinct().Count());
    }

    [Fact]
    public void LateCounterpartChangesPredictedWinnerToDoubleKnockout()
    {
        var (corrected, replayed, duplicates) = LateInputs.Exercise(TradeStudy.Play(true), 0, 1);
        Assert.Equal((2, 2), (replayed, duplicates));
        var events = Events(corrected);
        Assert.Single(events, e => e.Type == DoubleKnockout);
        Assert.Single(events, e => e.Type == RoundEnded);
        Assert.DoesNotContain(events, e => e.Type == Knockout);
        Assert.Equal(RoundOutcome.DoubleKO, corrected.Frames[^1].Step.State.Round.Outcome);
    }

    [Fact]
    public void EachGuardSampleCorrectsOnlyTheRemainingNeutralPredictions()
    {
        var truth = TradeStudy.Play(false, true);
        var (corrected, replayed, duplicates) = LateInputs.Exercise(truth, 0, 1);
        Assert.Equal(8 + 7 + 6 + 5 + 4 + 3 + 2 + 1, replayed);
        Assert.Equal(8, duplicates);
        var events = Events(corrected);
        Assert.Single(events, e => e.Type == Blocked);
        Assert.DoesNotContain(events, e => e.Type == Hit);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LateReflectionChangesDamageBeyondTheEightFrameWindow(int remoteSeat)
    {
        var truth = ReflectionStudy.Play(remoteSeat == 1 ? ReflectionStudy.Scenario.Boost : ReflectionStudy.Scenario.Mirror);
        var (corrected, replayed, duplicates) = LateInputs.Exercise(truth, 15, remoteSeat);
        Assert.Equal((8, 8), (replayed, duplicates));
        var events = Events(corrected);
        Assert.Single(events, e => e.Type == ProjectileReflected);
        var hit = Assert.Single(events, e => e.Type == ProjectileHit);
        Assert.True(hit.Frame >= 23);
        Assert.Equal((remoteSeat, 1 - remoteSeat, 60), (hit.SourceFighterId, hit.TargetFighterId, hit.Amount));
        Assert.NotSame(truth.Frames[^1].Step, corrected.Frames[^1].Step);
    }

    private static LateInputs.Round LowHealth()
    {
        var fixture = TradeStudy.Play(true);
        return new(fixture.Roster, fixture.Frames[0].Before, remoteSeat: 1);
    }

    [Fact]
    public void LateGuardRevokesPredictedKnockoutBeforeAnyEffectsArePublished()
    {
        var round = LowHealth();
        round.Predict(LightPunch);
        round.Predict(None);
        Assert.True(round.Latest.Round.IsFinished);
        Assert.Equal(0, round.ConfirmedCount);
        Assert.Throws<InvalidDataException>(() => round.Finish());
        Assert.Throws<InvalidDataException>(() => round.Predict(None));

        round.Confirm(new(0, LightPunch, None));
        var guard = new FrameInput(1, None, Right);
        round.Confirm(guard);
        round.Confirm(guard);
        Assert.False(round.Latest.Round.IsFinished);
        round.Confirm(FrameInput.Empty(2));
        Assert.Equal((3, 1, 1), (round.ConfirmedCount, round.Replayed, round.Duplicates));
        var events = Events(round.Finish());
        Assert.Single(events, e => e.Type == Blocked);
        Assert.DoesNotContain(events, e => e.Type is Hit or Knockout or RoundEnded);
    }

    [Fact]
    public void EarlierActualKnockoutDiscardsEveryLaterPrediction()
    {
        var round = LowHealth();
        for (int f = 0; f < 8; f++) round.Predict(None);
        Assert.Equal(8, round.Latest.Frame);
        round.Confirm(new(0, None, LightPunch));
        Assert.Equal(2, round.Latest.Frame);
        Assert.Equal(1, round.ConfirmedCount);
        round.Confirm(FrameInput.Empty(1));
        round.Confirm(FrameInput.Empty(1));
        Assert.Throws<InvalidDataException>(() => round.Confirm(FrameInput.Empty(2)));
        Assert.Equal(2, round.Replayed);
        Assert.Equal(2, round.ConfirmedCount);
        Assert.Equal(RoundOutcome.P2Win, round.Latest.Round.Outcome);
        var events = Events(round.Finish());
        Assert.Single(events, e => e.Type == Knockout);
        Assert.Single(events, e => e.Type == RoundEnded);
    }

    [Fact]
    public void RejectsWindowOverflowGapsAndConflictsWithoutChangingConfirmedHistory()
    {
        var round = LowHealth();
        for (int f = 0; f < 8; f++) round.Predict(None);
        Assert.Throws<InvalidDataException>(() => round.Predict(None));
        Assert.Throws<InvalidDataException>(() => round.Confirm(FrameInput.Empty(-1)));
        Assert.Throws<InvalidDataException>(() => round.Confirm(FrameInput.Empty(1)));
        Assert.Throws<InvalidDataException>(() => round.Confirm(new(0, LightPunch, None)));
        Assert.Equal(0, round.ConfirmedCount);
        for (int f = 0; f < 8; f++) round.Confirm(FrameInput.Empty(f));
        Assert.Throws<InvalidDataException>(() => round.Confirm(new(0, None, LightPunch)));
        round.Confirm(FrameInput.Empty(0));
        Assert.Equal((8, 0, 1), (round.ConfirmedCount, round.Replayed, round.Duplicates));
        Assert.All(round.Finish().Frames, frame => Assert.Equal(FrameInput.Empty(frame.Before.Frame), frame.Step.Input));
    }

    [Fact]
    public void TruncatedWindowAndOracleValidationAreIndependentOfPrediction()
    {
        var truth = TradeStudy.Play(false);
        var (_, replayed, duplicates) = LateInputs.Exercise(truth, 7, 1);
        Assert.Equal((0, 1), (replayed, duplicates));
        Assert.Throws<ArgumentOutOfRangeException>(() => LateInputs.Exercise(truth, 8, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => LateInputs.Exercise(truth, 0, 2));
        truth.Frames[3] = truth.Frames[3] with { Before = truth.Frames[2].Before };
        Assert.Throws<InvalidDataException>(() => LateInputs.Exercise(truth, 0, 1));
    }
}
