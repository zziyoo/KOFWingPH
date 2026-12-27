using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Adaptive.TemporalPolicy;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class FollowPolicyTests
{
    private static readonly AiDifficultyProfile Normal = AiDifficultyProfile.For(AiDifficulty.Normal);
    private static readonly int Delay = Normal.ObservationDelayFrames + Normal.ReactionDelayFrames;

    private sealed class Stream
    {
        private readonly TemporalMemory _sight = new(Normal);
        private readonly SequenceMemory _sequence = new();
        private readonly SpacingMemory _spacing = new();
        private readonly FollowMemory _memory = new(Delay);

        public float[]? Observe(float[] raw)
        {
            var seen = _sight.Observe(raw);
            _sequence.Advance(raw);
            if (seen == null) return null;
            _spacing.Advance(seen);
            _memory.Advance(seen);
            return _memory.Extend(TimingPolicy.Extend(_spacing.Extend(_sequence.Extend(seen))));
        }
    }

    // Age 0 is the decision to press. Age 1 first sees that committed input.
    // Change the enemy pose in the raw view, before either delay queue.
    private static float[][] Trace(Action<int, float[]>? change = null, int facing = 1)
    {
        var stream = new Stream();
        var result = new float[44][];
        for (int age = -Delay; age < result.Length; age++)
        {
            var raw = new float[Vision.Size];
            raw[6] = facing;
            raw[21] = facing * 53 / 640f;
            if (age is >= 1 and <= 22) raw[13] = 1;
            if (age is 1 or 2) raw[63] = 1;
            change?.Invoke(age, raw);
            var view = stream.Observe(raw);
            if (age < 0) Assert.Null(view);
            else result[age] = Assert.IsType<float[]>(view);
        }
        return result;
    }

    private static int Plan(float[] view)
    {
        uint seed = 1327;
        return FollowTeacher.Decide(view, ref seed, out _);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void SamePressBranchesOnlyAfterDelayedPoseChange(int facing)
    {
        var hit = Trace((t, x) => { if (t == 4) x[31] = 1; }, facing);
        var block = Trace((t, x) => { if (t == 4) x[32] = 1; }, facing);
        var quiet = Trace(facing: facing);
        int arrival = 4 + Delay;
        Assert.Equal(Encode(HeavyPunch), Plan(hit[0]));
        for (int t = 0; t < arrival; t++)
        {
            Assert.Equal(quiet[t], hit[t]);
            Assert.Equal(quiet[t], block[t]);
            Assert.NotEqual(146, Plan(hit[t]));
        }
        var back = facing == 1 ? Left : Right;
        Assert.Equal(146, Plan(hit[arrival]));
        Assert.Equal(Encode(Down | back), Plan(block[arrival]));
        Assert.NotEqual(146, Plan(quiet[arrival]));
        // The one-frame cue can occur between two decisions.
        Assert.Equal(146, Plan(hit[arrival + 5]));
        Assert.Equal(Encode(Down | back), Plan(block[arrival + 5]));
        Assert.Equal(0f, hit[arrival + 12][140]);
        Assert.Equal(0f, block[arrival + 12][141]);
        Assert.NotEqual(146, Plan(hit[arrival + 12]));
    }

    [Fact]
    public void CrouchAloneDoesNotAssumeABlockButRecentBlockChangesApproach()
    {
        var x = Trace()[0];
        x[27] = x[124] = 1;
        Assert.Equal(Encode(HeavyPunch), Plan(x));
        x[117] = .8f;
        Assert.Equal(Encode(Right), Plan(x));
        x[122] = 1;
        x[1] = 38f / 320;
        Assert.Equal(Encode(Right | HeavyPunch), Plan(x));
    }

    [Fact]
    public void NoVisibleReactionNeedsTimeAndCanStillBeRevised()
    {
        int threshold = Delay + 12;
        var x = Trace((t, v) => { if (t == 13) v[32] = 1; });
        for (int i = 1; i < threshold; i++)
        {
            Assert.Equal(1f, x[i][135]);
            Assert.Equal(0f, x[i][138] + x[i][142]);
        }
        Assert.Equal(1f, x[threshold][138]);
        Assert.Equal(1f, x[threshold][142]);
        Assert.Equal(Encode(Right), Plan(x[threshold]));
        Assert.Equal(0f, x[threshold + 1][138]);
        Assert.Equal(1f, x[threshold + 1][141]);
        Assert.Equal(Encode(Down | Left), Plan(x[threshold + 1]));
        Assert.Equal(0f, x[43][132]);
    }

    [Fact]
    public void OldHitPoseAndOtherInputsDoNotConfirmHeavyPunch()
    {
        var old = Trace((t, x) => { if (t >= 0) x[31] = 1; });
        Assert.All(old, v => Assert.Equal(0f, v[136]));
        var jab = Trace((t, x) =>
        {
            if (t is 1 or 2) { x[63] = 0; x[62] = 1; }
            if (t == 4) x[31] = 1;
        });
        Assert.Equal(1f, jab[Delay + 4][136]);
        Assert.NotEqual(146, Plan(jab[Delay + 4]));
        var directional = Trace((t, x) => { if (t == 1) x[61] = 1; });
        Assert.All(directional, v => Assert.Equal(0f, v[132]));
    }

    [Theory]
    [InlineData(12)] // own takeoff
    [InlineData(14)] // hit
    [InlineData(15)] // guard
    [InlineData(16)] // knockdown
    [InlineData(41)] // competing projectile
    public void InterruptedCheckCannotResumeFromAStaleCue(int field)
    {
        var trace = Trace((t, x) =>
        {
            if (t == 4) x[31] = 1;
            if (t == Delay + 5) x[field] = 1;
        });
        Assert.Equal(146, Plan(trace[Delay + 4]));
        for (int i = Delay + 5; i <= 30; i++)
        {
            Assert.Equal(0f, trace[i][132]);
            Assert.NotEqual(146, Plan(trace[i]));
        }
    }

    [Fact]
    public void NetworkConsumesTheNewCueAndRejectsThePreviousShape()
    {
        var weights = new float[FollowPolicy.WeightCount];
        weights[140] = 1;
        weights[FollowPolicy.OutputWeights + 146 * FollowPolicy.Hidden] = 1;
        var hidden = new float[FollowPolicy.Hidden];
        var p = new float[FollowPolicy.Outputs];
        var x = new float[FollowPolicy.Inputs];
        FollowPolicy.Forward(weights, x, hidden, p);
        float before = p[146];
        x[140] = 1;
        FollowPolicy.Forward(weights, x, hidden, p);
        Assert.True(p[146] > before);
        Assert.Throws<ArgumentException>(() =>
            FollowPolicy.Forward(weights, new float[TimingPolicy.Inputs], hidden, p));
        Assert.Throws<ArgumentException>(() => new FollowMemory(Delay).Advance(new float[Vision.Size]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void VisibleHeavyHitProducesAnOrdinaryMirroredMotionOnBothSeats(int seat)
    {
        var roster = TrainingArena.Load(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../")));
        var arena = new TrainingArena(roster, 3);
        var metrics = new CombatMetrics(roster, seat);
        var stream = new Stream();
        var starts = new List<string>();
        InputBits[] motion = [];
        for (int age = -40; age < 90; age++)
        {
            var view = stream.Observe(arena.Observe(seat));
            if (age == 3) Assert.Equal(1f, view![132]);
            if (age == 20) Assert.Equal(0f, view![140]);
            if (age == 21) Assert.Equal(1f, view![140]);
            // Fixed opportunity to decide. Never use battle events to schedule a key.
            if (age == 24)
            {
                Assert.NotNull(view);
                Assert.Equal(146, Plan(view));
                motion = SequencePolicy.Execute(Plan(view), view[6] > 0, 6, 2);
            }
            var key = age < 0 ? Right : age < 2 ? HeavyPunch :
                age >= 24 && age - 24 < motion.Length ? motion[age - 24] : None;
            var absolute = Vision.Mirror(key, seat);
            Assert.True(Vision.IsLegal(absolute));
            var before = arena.State;
            if (seat == 0) arena.Step(absolute, None);
            else arena.Step(None, absolute);
            metrics.Add(before, absolute, arena.State, arena.Events);
            foreach (var e in arena.Events)
                if (e.SourceFighterId == seat && e.Type == BattleEventType.MoveStarted) starts.Add(e.MoveId!);
        }
        Assert.Contains("TerryBurnKnuckle1100", starts);
        Assert.Equal(new[] { Down, Down | Left, Left | LightPunch, Left | LightPunch, None, None }, motion);
        Assert.Equal(1, metrics.AfterHit.CommandStarts);
        Assert.Equal(1, metrics.AfterHit.CommandHits);
        Assert.True(arena.State.Fighter(1 - seat).Health < 1000);
    }
}
