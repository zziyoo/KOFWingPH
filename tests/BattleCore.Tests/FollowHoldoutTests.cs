using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class FollowHoldoutTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void HoldoutsUseDelayedPoseAndCommittedSelfHistory(int sign)
    {
        var x = new float[SpacingPolicy.Inputs];
        x[6] = sign;
        x[1] = 75f / 320;
        x[0] = sign * x[1];
        uint seed = 845;
        int Plan(int drill) => HoldoutTeacher.Decide(x, drill, ref seed, out _);
        var forward = sign > 0 ? Right : Left;
        var back = sign > 0 ? Left : Right;

        x[69] = 1; // Seen self block six ticks ago.
        x[30] = 1; // Still see an early opponent attack.
        Assert.Equal(TemporalPolicy.Encode(Down | back), Plan(HoldoutTeacher.LowReversal));
        x[30] = 0;
        Assert.Equal(new[] { Down, Down | back, back | LightPunch, back | LightPunch, None, None },
            SequencePolicy.Execute(Plan(HoldoutTeacher.LowReversal), sign > 0, 6, 2));
        x[69] = 0;
        x[10] = 1;
        Assert.Equal(TemporalPolicy.Encode(Up | forward), Plan(HoldoutTeacher.StaggerJump));
        x[113] = .8f;
        Assert.Equal(TemporalPolicy.Encode(forward), Plan(HoldoutTeacher.StaggerJump));
    }

    [Theory]
    [InlineData(HoldoutTeacher.LowReversal)]
    [InlineData(HoldoutTeacher.StaggerJump)]
    public void NewOpponentCannotObserveEnemyChangesUntilBothDelaysPass(int drill)
    {
        var normal = AiDifficultyProfile.For(AiDifficulty.Normal);
        int delay = normal.ObservationDelayFrames + normal.ReactionDelayFrames;
        var a = new TemporalController(null, AiDifficulty.Normal, 1158, drill);
        var b = new TemporalController(null, AiDifficulty.Normal, 1158, drill);
        bool observed = false;
        for (int i = 0; i < 80 + delay; i++)
        {
            var x = new float[Vision.Size];
            x[6] = 1;
            x[21] = .18f;
            var changed = x.ToArray();
            if (i >= 50) changed[27] = changed[30] = 1;
            var first = a.Tick(x);
            var second = b.Tick(changed);
            Assert.True(Vision.IsLegal(first) && Vision.IsLegal(second));
            if (i < 50 + delay)
            {
                Assert.Equal(first, second);
                Assert.Equal(a.Decision?.View, b.Decision?.View);
            }
            else if (b.Decision is { } decision)
            {
                Assert.Equal(1f, decision.View[30]);
                observed = true;
            }
        }
        Assert.True(observed);
    }
}
