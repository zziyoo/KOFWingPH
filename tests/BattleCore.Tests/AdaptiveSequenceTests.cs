using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class AdaptiveSequenceTests
{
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
