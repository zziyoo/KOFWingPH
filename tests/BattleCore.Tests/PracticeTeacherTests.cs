using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class PracticeTeacherTests
{
    private static float[] At(float dx)
    {
        var view = new float[Inputs];
        view[0] = dx / 320;
        view[1] = MathF.Abs(view[0]);
        view[6] = MathF.Sign(dx);
        return view;
    }

    private static (int action, int hold) Label(float[] view, uint seed = 1)
    {
        int action = PracticeTeacher.Decide(view, 6, ref seed, out int hold);
        return (action, hold);
    }

    [Fact]
    public void ProbeThenReleaseAndCloseWithoutRepeatingThePress()
    {
        var view = At(100);
        Assert.Equal((Encode(LightKick), 1), Label(view));
        view[13] = 1; // Own move in progress.
        Assert.Equal((Encode(None), 2), Label(view));
        view[13] = 0;
        view[67] = 1; // Own move six ticks ago.
        Assert.Equal((Encode(Right), 2), Label(view));
        view[67] = 0;
        view[79] = 1; // Twelve ticks ago.
        Assert.Equal((Encode(Right), 2), Label(view));
        Assert.Equal((Encode(Left | HeavyPunch), 2), Label(At(-37)));
        Assert.Equal((152, 2), Label(At(48))); // Strong cancel.
        Assert.Equal((151, 2), Label(At(65))); // Normal chain.
    }

    [Fact]
    public void JumpAndInterceptionUseVisibleTravelAndCurrentFacing()
    {
        Assert.Equal((Encode(Up | Right), 2), Label(At(140)));
        Assert.Equal((Encode(Up | Left), 2), Label(At(-140)));
        var view = At(80);
        view[12] = 1;
        view[19] = .25f;
        Assert.Equal((Encode(None), 2), Label(view));
        view[19] = -.25f;
        Assert.Equal((Encode(HeavyKick), 5), Label(view));

        view = At(-110);
        view[29] = 1;
        view[35] = 3.5f / 12; // Approaching from the left.
        Assert.Equal((149, 2), Label(view));
        Assert.Equal(Label(view), Label(view, 98765));
        view[36] = -.55f; // Too late to launch. Guard high.
        Assert.Equal((Encode(Right), 2), Label(view));
    }

    [Fact]
    public void InvalidDrillsAndIncompleteHistoryAreRejected()
    {
        uint seed = 123;
        Assert.Throws<ArgumentOutOfRangeException>(() => PracticeTeacher.Decide(At(100), 5, ref seed, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => PracticeTeacher.Decide(At(100), 10, ref seed, out _));
        Assert.Throws<ArgumentException>(() => Label(new float[Inputs - 1]));
    }

    [Fact]
    public void RealRoundsGenerateSuccessfulExamplesBeyondActionLabels()
    {
        var roster = TrainingArena.Load(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../")));
        var samples = new List<CombatMetrics>();
        var holds = new HashSet<int>();
        // Regression fixtures for a throw vs guard, a grounded intercept and a normal chain.
        foreach (var (opponent, seat, seed) in new[] { (7, 1, 732997u), (8, 0, 732860u), (4, 1, 733271u) })
        {
            int throws = 0;
            var arena = new TrainingArena(roster, 20);
            arena.Reset(seed);
            var teacher = new TemporalController(null, AiDifficulty.Normal, seed ^ 0xBAC5397Du, 6);
            var rival = new TemporalController(null, AiDifficulty.Normal, seed ^ 0xA511E9B3u, opponent);
            var metrics = new CombatMetrics(roster, seat);
            samples.Add(metrics);
            while (!arena.Done)
            {
                var before = arena.State;
                var a = Vision.Mirror(teacher.Tick(arena.Observe(seat)), seat);
                var b = Vision.Mirror(rival.Tick(arena.Observe(1 - seat)), 1 - seat);
                Assert.True(Vision.IsLegal(a) && Vision.IsLegal(b));
                if (teacher.Decision is { } decision && SequencePolicy.PrimitivePress(decision.Action))
                    holds.Add(decision.Hold);
                if (seat == 0) arena.Step(a, b);
                else arena.Step(b, a);
                metrics.Add(before, a, arena.State, arena.Events);
                throws += arena.Events.Count(e => e.Type == BattleEventType.ThrowHit && e.SourceFighterId == seat);
            }
            if (opponent == 7) Assert.True(throws > 0);
            if (opponent == 8) Assert.True(metrics.AntiAirs > 0);
            if (opponent == 4) Assert.True(metrics.NormalCombos > 0);
        }
        Assert.Equal(new[] { 1, 2, 5 }, holds.Order());
        Assert.Contains(samples, s => s.ShortHolds > 0 && s.LongHolds > 0);
        Assert.Contains(samples, s => s.OwnJumps > 0);
        Assert.Contains(samples, s => s.Pokes > 0 && s.Stops > 0);
        Assert.Contains(samples, s => s.Cancels > 0);
    }
}
