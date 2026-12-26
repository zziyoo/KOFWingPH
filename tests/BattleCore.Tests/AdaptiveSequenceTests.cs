using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class AdaptiveSequenceTests
{
    [Fact]
    public void SpacingCuesCountCommittedTicksAndOnlyDelayedOpponentPoses()
    {
        var delay = new TemporalMemory(AiDifficultyProfile.For(AiDifficulty.Normal));
        var memory = new SpacingMemory();
        var history = new SequenceMemory();
        for (int t = 0; t <= 240; t++)
        {
            var raw = new float[Vision.Size];
            raw[6] = -1;
            raw[60] = t is >= 20 and < 40 ? 1 : 0;
            raw[12] = t is >= 20 and < 40 ? 1 : 0;
            raw[13] = t is >= 22 and < 38 ? 1 : 0;
            raw[27] = t is >= 20 and < 40 ? 1 : 0;
            raw[32] = t == 40 ? 1 : 0;
            raw[30] = t == 41 ? 1 : 0;
            history.Advance(raw);
            if (delay.Observe(raw) is not { } delayed) continue;
            memory.Advance(delayed);
            var x = memory.Extend(history.Extend(delayed));
            Assert.Equal(120, x.Length);
            Assert.All(x, v => Assert.InRange(v, -1, 1));
            Assert.Equal(t is >= 35 and < 55 ? (t - 34) / 60f : 0, x[112]);
            Assert.Equal(t is >= 20 and < 200 ? (200 - t) / 180f : 0, x[113]);
            Assert.Equal(t is >= 40 and < 70 ? (70 - t) / 30f : 0, x[114]);
            Assert.Equal(t is >= 20 and < 40 ? Math.Min(12, t - 19) / 12f : 0, x[115]);
            Assert.Equal(t is >= 38 and < 62 ? (62 - t) / 24f : 0, x[116]);
            Assert.Equal(t is >= 55 and < 115 ? (115 - t) / 60f : 0, x[117]);
            Assert.Equal(t == 56 ? 1 : 0, x[119]);
        }
    }

    [Fact]
    public void SpacingControllerConsumesOnlyTheCommittedPlanAcrossALongLink()
    {
        const string id = "TerryStrongRisingTackle";
        var weights = new float[SpacingPolicy.WeightCount];
        weights[SpacingPolicy.OutputBias + SequencePolicy.Edge + 1] = 32;
        weights[SpacingPolicy.OutputBias + 152] = 32;
        var rules = RulesFingerprint.FromJson("{\"fighterId\":\"TerryStrongRisingTackle\"}", 22);
        var model = ModelPackage.CreateSpacing(id, "Default", 1, TrainingKind.Clone, weights, 0, 0, rules);
        var policy = new TemporalController(model, AiDifficulty.Normal, 99);
        var plan = DrillTeacher.Sequence(152, true);
        int committed = 0, starts = 0;
        for (int t = 0; t < 240; t++)
        {
            var raw = new float[Vision.Size];
            raw[6] = raw[27] = 1;
            var keys = policy.Tick(raw);
            if (t < 15) Assert.Equal(None, keys);
            if (policy.Decision is { } d)
            {
                Assert.Equal(0, committed);
                Assert.Equal(Math.Min(60, t - 14) / 60f, d.View[112]);
                starts++;
                committed = plan.Length;
            }
            if (committed > 0) Assert.Equal(plan[plan.Length - committed--], keys);
        }
        Assert.True(starts >= 5);
    }

    [Fact]
    public void OwnRisingEdgesRememberElapsedHoldAndExpireOnEveryTick()
    {
        var memory = new SequenceMemory();
        var seen = new float[TemporalPolicy.Inputs];
        float[] Step(InputBits bits)
        {
            var raw = new float[Vision.Size];
            for (int k = 0; k < 8; k++) raw[58 + k] = ((int)bits >> k) & 1;
            memory.Advance(raw);
            return memory.Extend(seen)[TemporalPolicy.Inputs..];
        }
        Assert.Equal(new float[12], Step(None)[..12]);
        Assert.Equal(new[] { 1f, 0, 0, 0, 1f / 48, .125f }, Step(LightPunch)[..6]);
        Assert.Equal(.25f, Step(Right | LightPunch)[5]);
        var old = Step(None);
        var current = Step(HeavyKick);
        Assert.Equal(1, current[3]);
        Assert.Equal(1, current[6]);
        Assert.Equal(4f / 48, current[10]);
        Assert.Equal(.25f, current[11]);
        for (int t = 0; t < 48; t++) current = Step(None);
        Assert.Equal(new float[12], current[..12]);
        Assert.Equal(3f / 48, old[4]);
    }

    [Fact]
    public void SequenceFeaturesUseDelayedRangeAndEnemyVelocityEvenDuringAnAttackPlan()
    {
        var memory = new SequenceMemory();
        var delay = new TemporalMemory(AiDifficultyProfile.For(AiDifficulty.Normal));
        for (int i = 0; i < 48; i++)
        {
            var v = new float[Vision.Size];
            v[21] = i >= 20 ? .25f : 0;
            v[35] = v[36] = i >= 20 ? -.25f : 0;
            memory.Advance(v);
            if (delay.Observe(v) is not { } seen) continue;
            var x = memory.Extend(seen);
            Assert.Equal(i >= 35 ? .5f : 0, x[1]);
            Assert.Equal(i >= 35 ? .75f : 0, x[^2]);
            Assert.Equal(i >= 35 ? .5f : 0, x[^1]);
        }
    }

    [Fact]
    public void AllDurationPlansReleaseAndRemainLegalIncludingBothFacings()
    {
        foreach (bool right in new[] { true, false })
        foreach (int hold in new[] { 1, 2, 5 })
        for (int a = 0; a < TemporalPolicy.Outputs; a++)
        {
            var plan = SequencePolicy.Execute(a, right, 2, hold);
            Assert.InRange(plan.Length, 2, 32);
            Assert.All(plan, bits => Assert.True(Vision.IsLegal(bits)));
            if (!SequencePolicy.PrimitivePress(a))
                Assert.Equal(TemporalPolicy.Execute(a, right, 2), plan);
            else
            {
                Assert.Equal(hold + 1, plan.Length);
                Assert.All(plan[..hold], bits => Assert.Equal(a, TemporalPolicy.Encode(bits)));
                Assert.Equal(0, (int)plan[^1] & 0xf0);
            }
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => SequencePolicy.Execute(1, true, 6, 1000));
    }

    [Fact]
    public void ExtremeLogitsProduceFiniteNormalizedJointAndHoldDistributions()
    {
        var w = Enumerable.Repeat(32f, SequencePolicy.WeightCount).ToArray();
        var x = Enumerable.Repeat(1f, SequencePolicy.Inputs).ToArray();
        for (int i = 0; i < TemporalPolicy.Outputs; i++)
            if (!SequencePolicy.Attack(i))
                Array.Fill(w, -32f, SequencePolicy.OutputWeights + i * SequencePolicy.Hidden, SequencePolicy.Hidden);
        var p = new float[SequencePolicy.Outputs];
        SequencePolicy.Forward(w, x, new float[SequencePolicy.Hidden], p, true);
        SequencePolicy.Joint(p);
        Assert.All(p, value => Assert.True(float.IsFinite(value) && value is >= 0 and <= 1));
        Assert.Equal(1f, p[..SequencePolicy.Edge].Sum(), 5);
        Assert.Equal(1f, p[SequencePolicy.Duration..].Sum(), 5);
        Assert.Equal(.5f, Enumerable.Range(0, TemporalPolicy.Outputs).Where(SequencePolicy.Attack).Sum(i => p[i]), 5);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 5)]
    public void ControllerActuallyExecutesPredictedDuration(int bucket, int hold)
    {
        const string id = "TerryStrongRisingTackle";
        var weights = new float[SequencePolicy.WeightCount];
        weights[SequencePolicy.OutputBias + SequencePolicy.Edge + 1] = 32;
        weights[SequencePolicy.OutputBias + SequencePolicy.Duration + bucket] = 32;
        weights[SequencePolicy.OutputBias + TemporalPolicy.Encode(Down | HeavyKick)] = 32;
        var rules = RulesFingerprint.FromJson("{\"fighterId\":\"TerryStrongRisingTackle\"}", 22);
        var model = ModelPackage.CreateSequence(id, "Default", 1, TrainingKind.Clone, weights, 0, 0, rules);
        var policy = new TemporalController(model, AiDifficulty.Normal, 99);
        var v = new float[Vision.Size];
        int presses = 0, remaining = 0;
        for (int i = 0; i < 120; i++)
        {
            var keys = policy.Tick(v);
            if (policy.Decision is { } decision)
            {
                Assert.Equal(0, remaining);
                remaining = hold;
                Assert.Equal(hold, decision.Hold);
                presses++;
            }
            if (remaining > 0)
            {
                Assert.Equal(Down | HeavyKick, keys);
                remaining--;
            }
            else Assert.Equal(0, (int)keys & 0xf0);
        }
        Assert.True(presses > 5);
    }
}
