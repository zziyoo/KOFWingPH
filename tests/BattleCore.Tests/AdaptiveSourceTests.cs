using System.Text.Json;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.AI;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

public sealed class AdaptiveSourceTests : IDisposable
{
    private const string Fighter = "TerryStrongRisingTackle";
    private static readonly Lazy<FightRoster> Terry = new(() => TrainingArena.Load(
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../")), Fighter, Fighter));
    private readonly string _match = Guid.NewGuid().ToString("N");
    private string FileName => Path.Combine(AppContext.BaseDirectory, _match + ".nklog");

    public void Dispose() => File.Delete(FileName);

    private LocalRecorder Recorder(int seat) => new(AppContext.BaseDirectory, seat, Fighter, "Default", _match);
    private static ModelPackage Model(float[] weights) => new(Fighter, "Default", 0, TrainingKind.Initial, weights);

    private static BattleSession Session()
    {
        var arena = new TrainingArena(Terry.Value);
        return new BattleSession(arena.State, simulation: new BattleSimulation(arena.Roster, arena.Stage.Bounds));
    }

    [Theory]
    [InlineData(AiDifficulty.Easy, 22)]
    [InlineData(AiDifficulty.Normal, 15)]
    [InlineData(AiDifficulty.Hard, 9)]
    [InlineData(AiDifficulty.Expert, 5)]
    public void RangeMoveProjectileAndPoseAllWaitButSelfIsImmediate(AiDifficulty difficulty, int delay)
    {
        var memory = new TemporalMemory(AiDifficultyProfile.For(difficulty));
        for (int t = 0; t <= 2 * delay; t++)
        {
            float flag = t >= delay ? 1 : 0;
            float[] raw = new float[Vision.Size];
            raw[4] = -.1f * flag;
            raw[21] = .2f * flag;
            raw[0] = raw[1] = .6f * flag;
            raw[13] = raw[41] = raw[42] = raw[65] = flag;
            raw[27] = raw[30] = raw[38] = raw[50] = flag;
            var seen = memory.Observe(raw);
            if (t < delay) { Assert.Null(seen); continue; }
            foreach (int index in new[] { 13, 41, 42, 65 }) Assert.Equal(1, seen![index]);
            foreach (int index in new[] { 27, 30, 38, 50 }) Assert.Equal(t == 2 * delay ? 1 : 0, seen![index]);
            Assert.Equal(t == 2 * delay ? .6f : .2f, seen![1], 4);
        }
    }

    [Fact]
    public void TemporalExecutionIsCommittedOncePerTickWithPhysicalReleaseAndHumanCadence()
    {
        float[] weights = new float[TemporalPolicy.WeightCount];
        weights[TemporalPolicy.OutputBias + 144] = 32;
        var rules = RulesFingerprint.FromJson("{\"fighterId\":\"TerryStrongRisingTackle\"}", 22);
        var model = new ModelPackage(Fighter, "Default", 1, TrainingKind.Clone, weights, 18, 21, rules);
        var session = Session();
        var source = new AdaptiveSource(() => session.CurrentState, Terry.Value, new InputBuffer(), model, null, null);
        List<int> starts = [];
        bool recognized = false;
        for (int t = 0; t < 160; t++)
        {
            var input = source.Prepare(t);
            Assert.Equal(input, source.Prepare(t));
            Assert.True(Vision.IsLegal(input.Player1));
            if (t < 24) Assert.Equal(None, input.Player1);
            if (input.Player1 == Down) starts.Add(t);
            if (starts.Count > 0 && t - starts[^1] is >= 1 and <= 5)
                Assert.Equal(DrillTeacher.Sequence(144, true)[t - starts[^1]], input.Player1);
            session.StepExact(1, inputSource: source);
            recognized |= session.CurrentState.Fighter(0).MoveId == "TerryPowerWave1000";
        }
        Assert.True(recognized);
        Assert.True(starts.Count >= 4);
        Assert.All(starts.Zip(starts.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 17));
    }

    [Fact]
    public void ZeroHistoryDoesNotRevealTheCurrentEnemyOrCrossRoundBoundaries()
    {
        var profile = AiDifficultyProfile.For(AiDifficulty.Expert);
        var memory = new TemporalMemory(profile);
        for (int i = 0; i < 18; i++)
        {
            var v = new float[Vision.Size];
            if (i == 0) v[30] = 1;
            var seen = memory.Observe(v);
            if (i < 5) continue;
            Assert.Equal(i == 5 ? 1 : 0, seen![30]);
            Assert.Equal(i == 11 ? 1 : 0, seen[Vision.Size + 5]);
            Assert.Equal(i == 17 ? 1 : 0, seen[Vision.Size + 17]);
        }
        Assert.Null(new TemporalMemory(profile).Observe(new float[Vision.Size]));
    }

    [Fact]
    public void LegacyReactionKeepsTheFourFrameM1Window()
    {
        // The active neuron reads only the opponent's visible crouch flag.
        float[] weights = new float[ModelPackage.WeightCount];
        weights[27] = 16;
        weights[PolicyActions.HiddenBias] = -8;
        weights[PolicyActions.OutputWeights + 3 * ModelPackage.Hidden] = 32;
        weights[PolicyActions.OutputWeights + 6 * ModelPackage.Hidden] = -32;
        weights[PolicyActions.OutputBias + PolicyActions.Directions] = 32;
        var session = Session();
        var human = new InputBuffer();
        var source = new AdaptiveSource(() => session.CurrentState, Terry.Value, human, Model(weights), null, null);
        int? firstCrouch = null, firstRetreat = null;
        for (int frame = 0; frame < 50; frame++)
        {
            human.Sample(None, frame >= 7 ? Down : None);
            if (session.CurrentState.Fighter(1).LogicState == FighterLogicState.Crouching)
                firstCrouch ??= frame;
            if (source.Prepare(frame).Player1 == Left) firstRetreat ??= frame;
            session.StepExact(1, inputSource: source);
        }
        Assert.True(firstCrouch > 7);
        Assert.Equal(PolicyActions.Delay, firstRetreat!.Value - firstCrouch!.Value);
    }

    [Fact]
    public void LegacyBothSeatsMatchOriginalSamplerAndClockEveryFrame()
    {
        const uint seed = 234567;
        var legacy = Model(new float[ModelPackage.WeightCount]);
        var session = Session();
        var source = new AdaptiveSource(() => session.CurrentState, Terry.Value, new InputBuffer(),
            legacy, legacy, null, seed, AiDifficulty.Easy);
        uint[] random = [seed, seed ^ 0xA511E9B3u];
        for (int t = 0; t < 120; t++)
        {
            var actual = source.Prepare(t);
            for (int seat = 0; seat < 2; seat++)
            {
                var expected = t < 4 ? None : Vision.Mirror(
                    PolicyActions.Sample(legacy, new float[Vision.Size], ref random[seat]), seat);
                Assert.Equal(expected, actual.ForPlayer(seat));
            }
            session.StepExact(1, inputSource: source);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LearnedReactionIsTimedFromTheVisibleOpponentPose(bool sequence)
    {
        // A direction controlled by only the delayed opponent crouch flag.
        int bias = sequence ? SequencePolicy.HiddenBias : TemporalPolicy.HiddenBias;
        int output = sequence ? SequencePolicy.OutputWeights : TemporalPolicy.OutputWeights;
        var weights = new float[sequence ? SequencePolicy.WeightCount : TemporalPolicy.WeightCount];
        weights[27] = 16;
        weights[bias] = -8;
        weights[output + 48 * TemporalPolicy.Hidden] = 32;
        weights[output + 96 * TemporalPolicy.Hidden] = -32;
        if (sequence) weights[SequencePolicy.OutputBias + SequencePolicy.Edge] = 32;
        var rules = RulesFingerprint.FromJson("{\"fighterId\":\"TerryStrongRisingTackle\"}", 22);
        var model = sequence
            ? ModelPackage.CreateSequence(Fighter, "Default", 1, TrainingKind.Clone, weights, 0, 0, rules)
            : new ModelPackage(Fighter, "Default", 1, TrainingKind.Clone, weights, 0, 0, rules);
        var policy = new TemporalController(model, AiDifficulty.Normal, 101);
        int? first = null;
        for (int t = 0; t < 65; t++)
        {
            var view = new float[Vision.Size];
            if (t >= 17) view[27] = 1;
            var keys = policy.Tick(view);
            if (t < 15) Assert.Equal(None, keys);
            if (policy.Decision != null && keys == Left) first ??= t;
        }
        Assert.InRange(first!.Value - 17, 15, 29);
    }

    [Fact]
    public void CommitRejectionAndRetriesDoNotConsumeHumanInputOrRandomDraws()
    {
        var model = Model(new float[ModelPackage.WeightCount]);
        FrameInput[] Run(bool retry)
        {
            var session = Session();
            var human = new InputBuffer();
            human.Sample(Right, HeavyKick);
            var source = new AdaptiveSource(() => session.CurrentState, Terry.Value, human, null, model, null, 42);
            var trace = new FrameInput[32];
            for (int t = 0; t < trace.Length; t++)
            {
                var candidate = trace[t] = source.Prepare(t);
                Assert.Equal(Right, candidate.Player1);
                Assert.True(Vision.IsLegal(candidate.Player2));
                if (retry)
                {
                    Assert.Throws<InvalidOperationException>(() => source.Prepare(t + 1));
                    Assert.Throws<InvalidOperationException>(() => source.Commit(candidate with { Player1 = Left }));
                    human.ResynchronizeHeld(Left, None, None);
                    Assert.Throws<InvalidOperationException>(() => session.StepExact(1, inputSource: source));
                    Assert.Equal(t, session.CurrentState.Frame);
                    Assert.Equal(t, human.History.Count);
                    human.ResynchronizeHeld(Right, HeavyKick, None);
                    Assert.Equal(candidate, source.Prepare(t));
                }
                session.StepExact(1, inputSource: source);
                Assert.Equal(new FrameInput(t, Right, HeavyKick), human.LastInput);
                Assert.Throws<InvalidOperationException>(() => source.Commit(candidate));
            }
            return trace;
        }

        var clean = Run(false);
        Assert.True(clean.Select(x => x.Player2).Distinct().Count() > 1);
        Assert.Equal(clean, Run(true));
    }

    [Fact]
    public void DisabledCaptureWritesNothingAndResumeDoesNotRevealUnrecordedKeys()
    {
        var session = Session();
        var human = new InputBuffer();
        using (var recorder = Recorder(1))
        {
            recorder.Enabled = false;
            var source = new AdaptiveSource(() => session.CurrentState, Terry.Value, human, null, null, recorder);
            void Tick(InputBits p2)
            {
                int frame = session.CurrentState.Frame;
                human.Sample(HeavyKick, p2);
                var candidate = source.Prepare(frame);
                Assert.Equal(new FrameInput(frame, HeavyKick, p2), candidate);
                Assert.Equal(candidate, source.Prepare(frame));
                session.StepExact(1, inputSource: source);
            }
            Tick(HeavyPunch);
            Assert.False(File.Exists(FileName));
            recorder.Enabled = true;
            Tick(Left | LightPunch);
            Tick(None);
            recorder.Enabled = false;
            Tick(HeavyPunch);
            recorder.Enabled = true;
            Tick(Down);
            Assert.Null(recorder.Error);
        }

        string[] rows = File.ReadAllLines(FileName);
        Assert.Equal(4, rows.Length);
        Assert.Equal(new CaptureHeader(LocalRecorder.Version, _match, Fighter, "Default", 1, Fighter),
            JsonSerializer.Deserialize<CaptureHeader>(rows[0]));
        var frames = rows.Skip(1).Select(row => JsonSerializer.Deserialize<CaptureFrame>(row)!).ToArray();
        Assert.Equal(new[] { 1, 2, 4 }, frames.Select(f => f.Frame));
        Assert.Equal(new[] { true, false, true }, frames.Select(f => f.SegmentStart));
        Assert.Equal(new[] { Left | LightPunch, None, Down }, frames.Select(f => (InputBits)f.Bits));
        foreach (var f in frames.Where(f => f.SegmentStart))
            Assert.All(f.Observation[^8..], value => Assert.Equal(0f, value));
        // Absolute P2 Left is canonical Right. The opponent's held HeavyKick is never recorded.
        Assert.Equal(new float[] { 0, 0, 0, 1, 1, 0, 0, 0 }, frames[1].Observation[^8..]);
    }

    [Fact]
    public void FailedCapturePreservesExistingFileAndLiveSimulation()
    {
        File.WriteAllText(FileName, "existing");
        var session = Session();
        using var recorder = Recorder(0);
        var source = new AdaptiveSource(() => session.CurrentState, Terry.Value, new InputBuffer(), null, null, recorder);
        session.StepExact(8, inputSource: source);
        Assert.Equal(8, session.CurrentState.Frame);
        Assert.NotNull(recorder.Error);
        Assert.False(recorder.Enabled);
        Assert.Equal("existing", File.ReadAllText(FileName));
    }

    [Fact]
    public void CannotRecordAnAiSeatOrAttachAProfileToAnotherFighter()
    {
        var session = Session();
        using var recorder = Recorder(0);
        float[] weights = new float[ModelPackage.WeightCount];
        var other = new ModelPackage("Other", "Default", 0, TrainingKind.Initial, weights);
        Assert.Throws<ArgumentException>(() => new AdaptiveSource(
            () => session.CurrentState, Terry.Value, new InputBuffer(), Model(weights), null, recorder));
        Assert.Throws<ArgumentException>(() => new AdaptiveSource(
            () => session.CurrentState, Terry.Value, new InputBuffer(), null, other, null));
        Assert.False(File.Exists(FileName));
    }

    [Fact]
    public void ExtremeAllowedWeightsStillProduceTwoNormalizedDistributions()
    {
        var weights = Enumerable.Repeat(32f, ModelPackage.WeightCount).ToArray();
        var observation = Enumerable.Repeat(1f, Vision.Size).ToArray();
        var p = new float[ModelPackage.Outputs];
        PolicyActions.Forward(weights, observation, new float[ModelPackage.Hidden], p);
        Assert.All(p, value => Assert.True(float.IsFinite(value) && value is >= 0 and <= 1));
        Assert.Equal(1f, p[..9].Sum(), 5);
        Assert.Equal(1f, p[9..].Sum(), 5);
        Assert.False(PolicyActions.TryEncode(Left | Right, out _, out _));
        Assert.False(PolicyActions.TryEncode(Taunt, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => PolicyActions.Decode(9, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PolicyActions.Decode(0, 16));
    }
}
