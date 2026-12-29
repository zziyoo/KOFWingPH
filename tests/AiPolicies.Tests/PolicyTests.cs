using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.AiPolicies.Tests;

public class PolicyTests
{
    private static Observation View(int facing = 1, int frame = 0)
    {
        var self = new FighterView("Kai", 0, 1000, 0, 0, 0, 0, 0, facing, 0, 0, 0);
        return new(1, frame, 300 - frame, self, self with { X = facing * 80L * 65536, Facing = -facing });
    }

    [Fact]
    public void ImitationLearnsRelativeVotesWithoutOpposingInputs()
    {
        var trainer = new Votes();
        trainer.Add(new(View(), InputBits.Right));
        trainer.Add(new(View(-1), InputBits.Left));
        trainer.Add(new(View(), InputBits.None));
        var table = trainer.Fit();
        Assert.Equal(InputBits.Right, table.Predict(View()));
        Assert.Equal(InputBits.Left, table.Predict(View(-1)));
        Assert.Throws<InvalidDataException>(() => trainer.Add(new(View(), InputBits.Taunt)));
        Assert.Throws<InvalidDataException>(() => trainer.Add(new(View(), InputBits.Left | InputBits.Right)));
    }

    [Fact]
    public void TrainingCountsAloneBalanceRareAttacks()
    {
        var trainer = new Votes();
        trainer.Add(new(View(), InputBits.HeavyKick));
        for (int i = 0; i < 3; i++) trainer.Add(new(View(), InputBits.None));
        trainer.Add(new(View() with { Self = View().Self with { Fighter = "Rei" } }, InputBits.None));
        var table = trainer.Fit();
        Assert.Equal(InputBits.None, table.Predict(View(), majority: true));
        Assert.Equal(InputBits.HeavyKick, table.Predict(View()));
    }

    [Fact]
    public void TerminalBackupHasNoCrossRoundValue()
    {
        var table = new Tables();
        var stop = new Transition(View(), InputBits.None, View(frame: 1), 0, 0,
            true, false, RoundEndReason.TimeOverDraw, 0, 0);
        table.Q[Features.Key(View())][1] = 123456;
        Assert.Equal(0, table.Learn([stop]).Reward);
        Assert.Equal(0, table.Q[Features.Key(View())][0]);
    }

    [Fact]
    public void ShortFinalBlockUsesSignedRewardsAndEarlierBlockBootstraps()
    {
        var table = new Tables();
        var tape = Enumerable.Range(0, Actions.Span + 1).Select(f =>
        {
            bool done = f == Actions.Span;
            return new Transition(View(frame: f), done ? InputBits.Right : InputBits.None,
                View(frame: f + 1), done ? 105 : 0, done ? 5 : 0,
                done, done, done ? RoundEndReason.Knockout : RoundEndReason.None,
                done ? 1 : 0, done ? 1 : 0);
        }).ToArray();
        Assert.Equal((400, 2), table.Learn(tape));
        int key = Features.Key(View());
        Assert.Equal(100000, table.Q[key][1]);
        Assert.Equal(22500, table.Q[key][0]);
        tape[^1] = tape[^1] with { RoundResult = -1, MatchResult = -1, Dealt = 5, Taken = 105 };
        Assert.Equal((-400, 2), new Tables().Learn(tape));
    }

    [Fact]
    public void ActionScriptsMirrorAndReleaseBothFightersCommonAttacks()
    {
        var first = new HashSet<InputBits>();
        for (int i = 0; i < Actions.Count; i++)
        {
            Assert.True(first.Add(Actions.At(i, 0, 1)));
            for (int frame = 0; frame < Actions.Span; frame++)
            {
                var right = Actions.At(i, frame, 1);
                Assert.Equal(Features.Orient(right, -1), Actions.At(i, frame, -1));
            }
            Assert.Equal(0, (int)Actions.At(i, Actions.Span - 1, 1) & 0xf0);
        }
        Assert.Equal(InputBits.Left | InputBits.LightPunch, Actions.At(6, 2, -1));
    }

    [Fact]
    public void EvaluationSeedsAreDisjoint()
    {
        uint[] seeds = [.. Experiment.ImitationSeeds, .. Experiment.TrainingSeeds, .. Experiment.Development, .. Experiment.HeldOut];
        Assert.DoesNotContain(0u, seeds);
        Assert.Equal(seeds.Length, seeds.Distinct().Count());
    }

    [Fact]
    public void ModelRejectsIllegalActionsAndMisshapedOrUnboundedTablesEvenWithFreshChecksum()
    {
        var tables = new Tables();
        byte[] valid = Model.Encode(tables);
        Assert.Equal(valid, Model.Encode(Model.Decode(valid)));
        Assert.Throws<InvalidDataException>(() => Model.Decode([.. valid, 32]));
        tables.Imitation[0] = InputBits.Start;
        Assert.Throws<InvalidDataException>(() => Model.Decode(Model.Encode(tables)));
        tables.Imitation[0] = 0;
        tables.Q[17][1] = int.MaxValue;
        Assert.Throws<InvalidDataException>(() => Model.Decode(Model.Encode(tables)));
        tables.Q[17] = [42];
        Assert.Throws<InvalidDataException>(() => Model.Decode(Model.Encode(tables)));
    }

    [Fact]
    public void SeededExplorationIsRepeatableAndEvaluationIsReadOnly()
    {
        var tables = new Tables();
        var first = Arena.Duel(tables, "reinforcement", "Kai", 1, 23, 80);
        Assert.Equal(first.Encode(), Arena.Duel(tables, "reinforcement", "Kai", 1, 23, 80).Encode());
        var updated = tables.Learn(first.Reinforcement(1));
        Assert.True(updated.Updates > 0);
        Assert.NotEqual(Model.Encode(new Tables()), Model.Encode(tables));
        var bytes = Model.Encode(tables);
        var loaded = Model.Decode(bytes);
        var before = Arena.Duel(tables, "reinforcement", "Kai", 0, 42);
        Assert.Equal(before.Encode(), Arena.Duel(loaded, "reinforcement", "Kai", 0, 42).Encode());
        Assert.Equal(bytes, Model.Encode(tables));
        Assert.Equal(bytes, Model.Encode(loaded));
    }
}
