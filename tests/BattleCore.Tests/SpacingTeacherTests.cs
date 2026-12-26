using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Adaptive.SpacingTeacher;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class SpacingTeacherTests
{
    private static float[] At(float dx)
    {
        var view = new float[SpacingPolicy.Inputs];
        view[0] = dx / 320;
        view[1] = MathF.Abs(view[0]);
        view[6] = MathF.Sign(dx);
        return view;
    }

    private static (int action, int hold) Choice(float[] view, int drill = Teacher, uint seed = 123)
    {
        int action = Decide(view, drill, ref seed, out int hold);
        return (action, hold);
    }

    [Fact]
    public void SameRangeCanCallForAProbeAPauseOrAWalk()
    {
        var view = At(88);
        Assert.Equal((Encode(LightKick), 1), Choice(view));
        view[115] = 1; // Already advanced for twelve ticks.
        Assert.Equal((Encode(None), 2), Choice(view));
        view[27] = 1;
        view[112] = 18 / 60f;
        Assert.Equal((Encode(Right), 2), Choice(view));
        view = At(88);
        view[92] = 1;
        view[94] = 6 / 48f; // Recently pressed but no visible move.
        Assert.Equal((Encode(Down | Left), 2), Choice(view));
        view[94] = 32 / 48f;
        Assert.Equal((Encode(Right), 2), Choice(view));
    }

    [Fact]
    public void RepeatTakeoffAndLandingMashAreSuppressed()
    {
        var view = At(-156);
        Assert.Equal((Encode(Up | Left), 2), Choice(view));
        view[113] = .5f;
        Assert.Equal((Encode(Left), 2), Choice(view));
        view[114] = .95f;
        Assert.Equal((Encode(Down | Right), 2), Choice(view));
        view = At(69);
        view[12] = 1;
        view[5] = 54 / 240f;
        view[19] = -.4f;
        Assert.Equal((Encode(HeavyKick), 5), Choice(view));
        view[5] = 12 / 240f;
        Assert.Equal((Encode(None), 2), Choice(view));
    }

    [Fact]
    public void InterceptionGuardThrowsAndLinksUseVisiblePose()
    {
        var view = At(-118);
        view[29] = 1;
        view[35] = 3.5f / 12;
        Assert.Equal((149, 2), Choice(view));
        view[36] = -.5f;
        Assert.Equal((Encode(Right), 2), Choice(view)); // Late, guard high.
        view = At(-37);
        Assert.Equal((Encode(Left | HeavyPunch), 2), Choice(view));
        view[32] = 1; // Cannot throw while blockstun is visible.
        Assert.Equal((Encode(Down | Right), 2), Choice(view));
        Assert.Equal((152, 2), Choice(At(50)));
        Assert.Equal((151, 2), Choice(At(62)));
        view = At(85);
        view[30] = 1;
        Assert.Equal((Encode(Down | Left), 2), Choice(view));
    }

    [Fact]
    public void HeldOutPartnersRespondDifferentlyToTheSameRecovery()
    {
        var view = At(91);
        view[30] = 1;
        view[34] = 21 / 60f;
        Assert.Equal((Encode(Down | HeavyKick), 2), Choice(view, LowCounter));
        Assert.Equal((146, 2), Choice(view, BaitRush));
        view = At(110);
        Assert.Equal((Encode(Left), 2), Choice(view, BaitRush));
        view[60] = 1;
        Assert.Equal((153, 2), Choice(view, BaitRush));
        Assert.Throws<ArgumentException>(() => Choice(new float[SpacingTeacher.Inputs - 1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Choice(view, Teacher - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Choice(view, BaitRush + 1));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(51423, true)]
    public void ApproachAndThrowAgainstHeldLowGuardThroughRealControlsOnBothSeats(int seed, bool jump)
    {
        var roster = TrainingArena.Load(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../")));
        for (int seat = 0; seat < 2; seat++)
        {
            var arena = new TrainingArena(roster, 6);
            var controller = new TemporalController(null, AiDifficulty.Normal, (uint)seed, Teacher);
            bool walked = false, grabbed = false, crouchSeen = false, jumped = false;
            var trace = new List<string>();
            while (!arena.Done && !grabbed)
            {
                var keys = controller.Tick(arena.Observe(seat));
                var guard = arena.Observe(1 - seat)[6] > 0 ? Down | Left : Down | Right;
                guard = Vision.Mirror(guard, 1 - seat);
                if (controller.Decision is { } decision)
                {
                    Assert.Equal(SpacingPolicy.Inputs, decision.View.Length);
                    var view = decision.View;
                    trace.Add($"{arena.State.Frame} d={view[1] * 320:F0} crouch={view[112] * 60:F0} a={decision.Action}");
                    if (view[112] >= .2f) crouchSeen = true;
                    if (decision.Action == Encode(view[6] > 0 ? Right : Left) && crouchSeen) walked = true;
                    if (view[12] > 0) jumped = true;
                }
                if (seat == 0) arena.Step(keys, guard);
                else arena.Step(guard, Vision.Mirror(keys, seat));
                grabbed = arena.Events.Any(e => e.SourceFighterId == seat && e.Type == BattleEventType.ThrowHit);
            }
            Assert.True((jump ? jumped : walked) && crouchSeen && grabbed, string.Join(", ", trace));
        }
    }
}
