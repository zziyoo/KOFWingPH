using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using Xunit;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class TimingPolicyTests
{
    private static float[] At(int gap, int sign = 1)
    {
        var x = new float[SpacingPolicy.Inputs];
        x[1] = gap / 320f;
        x[0] = x[1] * sign;
        x[6] = sign;
        return x;
    }

    private static int Plan(float[] x)
    {
        uint seed = 9001;
        return TimingTeacher.Decide(TimingPolicy.Extend(x), ref seed, out _);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void TimingDependsOnSeenApproachAndFall(int sign)
    {
        var x = At(111, sign);
        x[29] = 1;
        x[35] = -sign * 3f / 12;
        x[36] = .22f;
        var early = TimingPolicy.Extend(x);
        Assert.True(early[129] > 0);
        Assert.False(early[130] > 0);
        Assert.Equal(149, Plan(x));
        x[36] = -.42f;
        Assert.Equal(Encode(sign > 0 ? Left : Right), Plan(x));
        x[35] = 0;
        Assert.Equal(Encode(sign > 0 ? Right : Left), Plan(x));
        Assert.Equal(0f, TimingPolicy.Extend(x)[129]);
    }

    [Fact]
    public void NoAssumedThrowIntoVisibleStunOrDuringOwnRecovery()
    {
        var x = At(38);
        Assert.Equal(Encode(Right | HeavyPunch), Plan(x));
        foreach (var bit in new[] { 12, 13, 14, 15, 16, 29, 31, 32, 33 })
        {
            x[bit] = 1;
            Assert.Equal(0f, TimingPolicy.Extend(x)[122]);
            Assert.NotEqual(Encode(Right | HeavyPunch), Plan(x));
            x[bit] = 0;
        }
        x = At(71);
        Assert.Equal(Encode(LightKick), Plan(x));
        x[112] = .5f;
        Assert.Equal(Encode(Right), Plan(x));
        Assert.Throws<ArgumentException>(() => TimingPolicy.Extend(new float[TimingPolicy.Inputs]));
    }

    [Theory]
    [InlineData(TimingTeacher.Teacher)]
    [InlineData(HoldoutTeacher.GuardBreakout)]
    [InlineData(HoldoutTeacher.FeintJump)]
    public void CurrentEnemyCannotInfluencePlanBeforeBothDelays(int drill)
    {
        var profile = AiDifficultyProfile.For(AiDifficulty.Normal);
        int delay = profile.ObservationDelayFrames + profile.ReactionDelayFrames;
        var a = new TemporalController(null, AiDifficulty.Normal, 1327, drill);
        var b = new TemporalController(null, AiDifficulty.Normal, 1327, drill);
        bool decided = false;
        for (int i = 0; i < 60 + delay; i++)
        {
            var view = new float[Vision.Size];
            view[6] = 1;
            view[21] = .12f;
            var altered = view.ToArray();
            if (i >= 60)
            {
                altered[21] = -.28f;
                altered[29] = altered[30] = 1;
                altered[35] = .3f;
            }
            var keys = a.Tick(view);
            Assert.Equal(keys, b.Tick(altered));
            Assert.True(Vision.IsLegal(keys));
            if (a.Decision != null)
            {
                Assert.Equal(a.Decision.View, b.Decision!.View);
                decided = true;
            }
        }
        Assert.True(decided);
    }
}
