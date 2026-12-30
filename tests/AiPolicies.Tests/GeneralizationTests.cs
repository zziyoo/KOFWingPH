using NewKOF.AiExchange;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.AiPolicies.Tests;

public sealed class GeneralizationTests
{
    private static Observation View(int frame = 0, bool busy = false, int distance = 120, int own = 0)
    {
        var p = new FighterView("Kai", 0, 1000, 0, 0, 0, 0, 0, 1,
            (int)(busy ? FighterLogicState.Recovery : FighterLogicState.Standing), 0, own);
        return new(1, frame, 300-frame, p, p with { X = (long)distance << 16, Facing = -1, Projectiles = 0 });
    }

    private static Weights ModelWith(InputBits bits = 0) => new()
    {
        Masks = Enumerable.Range(0, 4).Select(_ => Enumerable.Repeat(bits, Features.Count).ToArray()).ToArray()
    };

    [Fact]
    public void TemporalInputRespectsReleaseRecoveryAndNewRounds()
    {
        var rows = ModelWith(InputBits.LightKick).Masks;
        var opening = Temporal.Predict(rows, View(), 0, 0);
        Assert.Equal(InputBits.None, opening.Bits);
        var first = Temporal.Predict(rows, View(1), opening.Age, opening.Unlock);
        Assert.Equal(InputBits.LightKick, first.Bits);
        Assert.Equal(InputBits.None, Temporal.Predict(rows, View(11), 3, first.Unlock).Bits);
        Assert.Equal(InputBits.LightKick, Temporal.Predict(rows, View(13), 1, first.Unlock).Bits);
        Assert.Equal(InputBits.None, Temporal.Predict(rows, View(13, busy: true), 1, 0).Bits);
        Assert.Equal(InputBits.None, Temporal.Predict(rows, View(13, own: 1), 1, 0).Bits);
        Assert.Equal(opening, Temporal.Predict(rows, View(), 3, 301));
        Assert.Equal(InputBits.None, Temporal.Predict(ModelWith(InputBits.HeavyPunch).Masks, View(1), 1, 0).Bits);
    }

    [Fact]
    public void AvailabilityIsSharedByExplorationAndGreedySelection()
    {
        var table = ModelWith();
        var far = View(own: 1);
        Assert.NotEqual(Weights.Key(far), Weights.Key(View()));
        Assert.Equal(0, Availability.Mask(far) & 0b110000);
        Assert.Equal(0b110000, Availability.Mask(View(distance: 70)) & 0b110000);
        table.Q[Weights.Key(far)][4] = 11111;
        table.Q[Weights.Key(far)][5] = 22222;
        for (uint seed = 1; seed < 50; seed++)
            foreach (int epsilon in new[] { 0, 10, 100 })
                Assert.DoesNotContain(table.Choose(far, seed, epsilon).Choice, new[] { 4, 5 });
        Assert.Throws<InvalidOperationException>(() => table.Choose(View(busy: true), 1, 0));
    }

    [Fact]
    public void CreditWaitsThroughRecoveryAndMasksUnreachableFutureValues()
    {
        var w = ModelWith();
        var steps = Enumerable.Range(0, 10).Select(f => new Transition(
            View(f, f is >= 1 and <= 8), f == 0 ? InputBits.LightKick : 0,
            View(f+1, f < 8), f == 7 ? 40 : 0, 0,
            f == 9, f == 9, f == 9 ? RoundEndReason.TimeOver : RoundEndReason.None, 0, 0)).ToArray();
        var blocks = Weights.Read(steps);
        Assert.Equal(2, blocks.Count);
        Assert.Equal((9, 4, 40), (blocks[0].Length, blocks[0].Action, blocks[0].LateDamage));
        var q = w.Q[blocks[0].Key];
        q[5] = 999999; // throw out of range
        q[1] = 10000;
        w.Update(blocks);
        Assert.Equal(0, q[0]); // terminal, no cross-round bootstrap
        Assert.Equal((40000 + 8100) / 4, q[4]);
        steps[6] = steps[6] with { Action = InputBits.Right };
        Assert.Throws<InvalidDataException>(() => Weights.Read(steps));
    }

    [Fact]
    public void ProtocolAndSeedSetsRemainDisjointAndPaired()
    {
        uint[] seeds = [.. Experiment.ImitationSeeds, .. Experiment.TrainingSeeds, .. Experiment.Development,
            .. Experiment.HeldOut, .. Plan.Development, .. Plan.Final];
        Assert.Equal(seeds.Length, seeds.Distinct().Count());
        var fixtures = Plan.Fixtures(false).ToArray();
        Assert.Equal(32, fixtures.Distinct().Count());
        Assert.All(fixtures, f => Assert.Contains(f with { Seat = 1 - f.Seat }, fixtures));
        foreach (var group in fixtures.GroupBy(x => (x.Difficulty, x.Tactic)))
        {
            Assert.Equal(4, group.Count(f => f.Player == f.Rival));
            Assert.Equal(4, group.Count(f => f.Player != f.Rival));
        }
        var w = ModelWith();
        var v2 = PolicyFile.Encode(w);
        Assert.Equal(v2, PolicyFile.Encode(PolicyFile.Decode(v2)));
        w.Masks[0][0] = InputBits.Start;
        Assert.Throws<InvalidDataException>(() => PolicyFile.Decode(PolicyFile.Encode(w)));
    }

    [Fact]
    public void SubmittedCoreMovesCanBeCountedWithoutChangingTheReplay()
    {
        var f = new Fixture(31001, "Kai", "Rei", 1, AiDifficulty.Normal, AiTactic.Offensive, 5);
        var w = ModelWith();
        foreach (var q in w.Q) q[4] = 20;
        var d = new Diagnostics();
        var game = Trials.Play(f, "adaptive", null, w, d);
        var blocks = Weights.Read(game.Reinforcement(1));
        Assert.True(d.Starts.GetValueOrDefault("Fireball") > 0);
        Assert.Contains(blocks, b => b.Length > Actions.Span);
        var second = Trials.Play(f, "adaptive", null, PolicyFile.Decode(PolicyFile.Encode(w)), new());
        Assert.Equal(game.Encode(), second.Encode());
    }
}
