using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using Xunit;

namespace NewKOF.AiPolicies.Tests;

public sealed class EdgeTests
{
    private static Observation View(string id = "Rei", int distance = 40)
    {
        var me = new FighterView(id, 0, 1000, 0, 0, 0, 0, 0, 1, 0, 0, 0);
        return new(1, 0, 300, me, me with { X = (long)distance << 16, Facing = -1 });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ReiEdgeHasLegalMotionReleaseAndConfirmedMoveOnBothSides(int seat)
    {
        var model = new EdgeModel();
        foreach (var row in model.Votes) row[8] = 1;
        var (game, events) = EdgeArena.Play(new(33, "Rei", "Rei", seat, AiDifficulty.Normal,
            AiTactic.Offensive, 5), "commands", model);
        var rows = game.Imitation(seat).Take(6).ToArray();
        var back = seat == 0 ? InputBits.Left : InputBits.Right;
        Assert.Equal(new[] { InputBits.None, InputBits.Down, InputBits.Down | back, back | InputBits.HeavyPunch,
            InputBits.None, InputBits.None }, rows.Select(r => r.Action));
        var start = events.Single(e => e.RoundNumber == 1 && e.Type == BattleEventType.MoveStarted &&
            e.RoundEvent.Frame == 3 && e.RoundEvent.SourceFighterId == seat);
        Assert.Equal("SweepPrototype", start.RoundEvent.MoveId);
        Assert.Equal((0, 8), CommandLearning.Align(rows, 3, "SweepPrototype"));
        Assert.Null(CommandLearning.Align(rows, 3, "Fireball"));
        rows[1] = rows[1] with { Action = InputBits.None };
        Assert.Null(CommandLearning.Align(rows, 3, "SweepPrototype"));
        Assert.Equal(game.Encode(), Exchange.Import(game.Encode()).Encode());
    }

    [Fact]
    public void AbsentMovesAndBusyStatesCannotIssueAnAttack()
    {
        var kai = View("Kai");
        var rei = View();
        Assert.Equal(0, MoveScripts.Mask(kai) & (1 << 8));
        Assert.Equal(0, MoveScripts.Mask(rei) & ((1 << 7) | (1 << 9)));
        var m = new EdgeModel();
        foreach (var row in m.Votes) row[8] = 9;
        var state = new Cursor(0, 0, 0, 41);
        Assert.Equal(0, m.Step(kai, state, true, 0).Next.Choice);
        var first = m.Step(rei, state, true, 0);
        Assert.Equal(first, m.Step(rei, state, true, 0));
        Assert.Equal(8, first.Next.Choice);
        var frozen = rei with { Frame = 1, Self = rei.Self with { Hitstop = 2 } };
        var cancel = m.Step(frozen, first.Next, true, 0);
        Assert.Equal(InputBits.None, cancel.Bits);
        Assert.Equal(0, cancel.Next.Choice);
        Assert.Equal(InputBits.None, m.Step(rei with { Frame = 3 }, cancel.Next, true, 0).Bits);
    }

    [Fact]
    public void TrainingPrioritizesUntriedThrowsOnlyWhenOffered()
    {
        var model = new EdgeModel();
        var cursor = new Cursor(0, 0, 0, 41);
        Assert.Equal(5, model.Step(View(), cursor, false, 45).Next.Choice);
        Assert.Equal(0, model.Step(View(), cursor, false, 0).Next.Choice);
        Assert.NotEqual(5, model.Step(View(distance: 200), cursor, false, 45).Next.Choice);
    }

    [Fact]
    public void ExtendedRewardsUseOnlyLegalFutureOptionsAndStopAtRoundEnd()
    {
        var model = new EdgeModel();
        var opening = new Curriculum.Block(View(), 1) { Length = 7 };
        var end = new Curriculum.Block(View(), 2) { Length = 1, Terminal = true, Reward = 4 };
        model.Q[opening.Key][7] = 100000; // Rei cannot use 623A
        model.Q[opening.Key][8] = 4000;
        Curriculum.Update(model, [opening, end]);
        Assert.Equal(1000, model.Q[end.Key][2]);
        Assert.Equal(810, model.Q[opening.Key][1]);
        Assert.Equal(1, model.Visits[opening.Key][1]);
    }

    [Fact]
    public void LaunchCreditConservesVerifiedRewardWithoutUpdatingThePolicy()
    {
        var model = new EdgeModel();
        var before = EdgeFile.Encode(model);
        var audit = new Curriculum();
        foreach (var id in EdgePlan.Fighters)
        {
            var f = EdgePlan.Lesson(0, id, 0);
            var (game, events) = EdgeArena.Play(f, "curriculum", model, epsilon: 45);
            var blocks = audit.Read(model, f, 45, game, events);
            var expected = game.Reinforcement(f.Seat)
                .Sum(t => t.Dealt - t.Taken + 100 * t.RoundResult + 200 * t.MatchResult);
            Assert.Equal(expected, blocks.Sum(b => b.Reward));
            Assert.Equal(game.Result.Rounds, blocks.Count(b => b.Terminal));
            Assert.All(blocks, b => Assert.NotEqual(0, b.Mask & (1 << b.Choice)));
        }
        Assert.True(audit.Transferred > 0);
        Assert.Equal(audit.AcrossBlocks, 2 * audit.Transferred);
        Assert.True(audit.MaxDelay >= 6);
        Assert.Equal(0, audit.UnlinkedDamage);
        Assert.Equal(before, EdgeFile.Encode(model));
    }

    [Fact]
    public void AllFreshSchedulesRemainPairedAndSeparate()
    {
        uint[] seeds = [.. EdgePlan.Teachers, .. EdgePlan.Training, .. EdgePlan.Development, .. EdgePlan.Final,
            .. Plan.Development, .. Plan.Final, .. Experiment.ImitationSeeds, .. Experiment.TrainingSeeds,
            .. Experiment.Development, .. Experiment.HeldOut];
        Assert.Equal(seeds.Length, seeds.Distinct().Count());
        var all = EdgePlan.Fixtures(false).ToArray();
        Assert.Equal(32, all.Distinct().Count());
        Assert.All(all, f => Assert.Contains(f with { Seat = 1 - f.Seat }, all));
        var lessons = Enumerable.Range(0, 8).Select(i => EdgePlan.Lesson(i, "Kai", 0));
        Assert.Equal(8, lessons.Select(f => (f.Difficulty, f.Tactic, f.Rival)).Distinct().Count());
    }

    [Fact]
    public void InvalidWeightsAreRejectedEvenWithFreshChecksum()
    {
        var model = new EdgeModel();
        var bytes = EdgeFile.Encode(model);
        Assert.Equal(bytes, EdgeFile.Encode(EdgeFile.Decode(bytes)));
        model.Votes[0][8] = -1;
        Assert.Throws<InvalidDataException>(() => EdgeFile.Decode(EdgeFile.Encode(model)));
        model.Votes[0][8] = 1;
        model.Q[0] = [99];
        Assert.Throws<InvalidDataException>(() => EdgeFile.Decode(EdgeFile.Encode(model)));
    }
}
