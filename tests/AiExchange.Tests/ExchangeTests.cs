using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.AiExchange.Tests;

public sealed class ExchangeTests
{
    [Fact]
    public void FullMirrorCanBeImportedAndExportedForEitherSeat()
    {
        var game = Exchange.Generate(new Duel("Kai", "Kai", 15), 42);
        var bytes = game.Encode();
        var replay = Exchange.Import(bytes);
        Assert.Equal(bytes, replay.Encode());
        Assert.Equal(game.Result, replay.Result);
        Assert.InRange(replay.Result.Rounds, 2, 5);
        Assert.NotEqual(MatchOutcome.None, replay.Result.Outcome);
        Assert.True(replay.Result.Restores >= replay.Result.Rounds);
        Assert.True(replay.Result.RestoredFrames > 0);
        var left = replay.Imitation(0).ToArray();
        var right = replay.Imitation(1).ToArray();
        var steps = replay.Reinforcement(0).ToArray();
        var opponents = replay.Reinforcement(1).ToArray();
        Assert.Equal(replay.Result.Frames, steps.Length);
        Assert.True(steps.Length > 600);
        Assert.Equal(replay.Result.Rounds, steps.Count(x => x.RoundEnded));
        Assert.Single(steps, x => x.MatchEnded);
        Assert.True(steps[^1].MatchEnded);
        for (int i = 0; i < steps.Length; i++)
        {
            Assert.Equal(left[i].Observation.Self, right[i].Observation.Opponent);
            Assert.Equal(right[i].Observation.Self, left[i].Observation.Opponent);
            Assert.Equal(replay.Inputs[i].Input.Player1, left[i].Action);
            Assert.Equal(replay.Inputs[i].Input.Player2, right[i].Action);
            Assert.Equal(left[i].Observation, steps[i].Observation);
            Assert.Equal(steps[i].Taken, opponents[i].Dealt);
            Assert.Equal(steps[i].RoundResult, -opponents[i].RoundResult);
            Assert.Equal(steps[i].MatchResult, -opponents[i].MatchResult);
            Assert.Equal(steps[i].RoundEnded, steps[i].Reason != RoundEndReason.None);
            if (!steps[i].RoundEnded) Assert.Equal(left[i+1].Observation, steps[i].Next);
            else Assert.InRange(steps[i].Next.Timer, 0, steps[i].Observation.Timer);
        }
    }

    [Fact]
    public void CommittedInputsRebuildTheSameMatchWithoutAnAiOrUserIdentity()
    {
        var duel = new Duel("Kai", "Rei", 5);
        var ai = Exchange.Generate(duel, 31);
        var local = Exchange.Record(duel, ai.Inputs);
        Assert.Equal(ai.Imitation(1), local.Imitation(1));
        Assert.Equal(ai.Reinforcement(0), Exchange.Import(local.Encode()).Reinforcement(0));
        Assert.Throws<InvalidDataException>(() => Exchange.Record(duel, ai.Inputs.Skip(1)));
        Assert.Throws<InvalidDataException>(() => Exchange.Record(duel, ai.Inputs.SkipLast(1)));
        Assert.Throws<InvalidDataException>(() => Exchange.Record(duel, ai.Inputs.Append(ai.Inputs[0])));
        Assert.Throws<InvalidDataException>(() => Exchange.Record(duel, [new(1, new(0,InputBits.SourceC,0))]));
    }

    [Fact]
    public void LiveCaptureRebindsEveryRoundAndKeepsAllCommittedInputs()
    {
        int opened = 0;
        var game = Exchange.Capture(new Duel("Rei", "Rei", 5), round =>
        {
            Assert.Equal(++opened, round);
            return new InputBuffer();
        });
        Assert.Equal(5, opened);
        Assert.Equal(MatchOutcome.Draw, game.Result.Outcome);
        Assert.Equal(1500, game.Inputs.Count);
        Assert.Equal(5, game.Inputs.Count(x => x.Input.Frame == 0));
        Assert.Equal(game.Encode(), Exchange.Import(game.Encode()).Encode());
        Assert.All(game.Reinforcement(1), step =>
        {
            if (step.RoundEnded) Assert.Equal(RoundEndReason.TimeOverDraw, step.Reason);
            Assert.Equal(0, step.Dealt + step.Taken);
            Assert.Equal(0, step.RoundResult);
            Assert.Equal(0, step.MatchResult);
        });
    }

    private sealed class InvalidSource : IInputSource
    {
        public int Commits { get; private set; }
        public FrameInput Prepare(int frame) => new(frame, InputBits.Start, 0);
        public void Commit(FrameInput input) => Commits++;
    }

    [Fact]
    public void CaptureRejectsNativeInputBeforeCommittingIt()
    {
        var source = new InvalidSource();
        Assert.Throws<InvalidDataException>(() => Exchange.Capture(new Duel("Kai","Kai"), _ => source));
        Assert.Equal(0, source.Commits);
    }

    [Fact]
    public void RuleBoundsAndExpiryApplyToNewRecords()
    {
        Assert.Throws<InvalidDataException>(() => Exchange.Generate(new Duel("Kai","Kai", 5, new DateOnly(2000,1,1)), 7));
        Assert.Throws<InvalidDataException>(() => Exchange.Generate(new Duel("Kai","Kai", 999), 7));
        Assert.Throws<InvalidDataException>(() => Exchange.Generate(new Duel("Kai","Kai"), 0));
        Assert.Throws<InvalidDataException>(() => Exchange.Generate(new Duel("Kai","../Rei"), 7));
    }
}
