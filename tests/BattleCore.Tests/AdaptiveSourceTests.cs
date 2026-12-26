using System.Text.Json;
using NewKOF.BattleCore.Adaptive;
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

    [Fact]
    public void LiveSeatsWaitFourFramesForChangedObservationsAndUseRealCommandRecognition()
    {
        // A single hidden neuron reacts to the *observed* previous forward bit.
        // Use forward + jab until it is seen, then down until release is seen.
        float[] weights = new float[ModelPackage.WeightCount];
        weights[Vision.Size - 5] = 32;
        weights[PolicyActions.HiddenBias] = -16;
        void Activate(InputBits action, float sign)
        {
            Assert.True(PolicyActions.TryEncode(action, out int direction, out int buttons));
            weights[PolicyActions.OutputWeights + ModelPackage.Hidden * direction] = sign;
            weights[PolicyActions.OutputWeights + ModelPackage.Hidden * (PolicyActions.Directions + buttons)] = sign;
        }
        Activate(Right | LightPunch, -32);
        Activate(Down, 32);
        var model = Model(weights);
        var session = Session();
        var source = new AdaptiveSource(() => session.CurrentState, Terry.Value, new InputBuffer(), model, model, null);
        for (int t = 0; t < 19; t++)
        {
            var input = source.Prepare(t);
            // First press is at t=4. Observation t=5 includes it and reaches the model at t=9.
            var expected = t switch { < 4 => None, < 9 => Right | LightPunch, < 14 => Down, _ => Right | LightPunch };
            Assert.Equal(expected, input.Player1);
            Assert.Equal(Vision.Mirror(expected, 1), input.Player2);
            session.StepExact(1, inputSource: source);
            if (t == 4)
            {
                Assert.True(session.CurrentState.Fighter(0).IsInMove);
                Assert.True(session.CurrentState.Fighter(1).IsInMove);
            }
        }
    }

    [Fact]
    public void ReactionIsTimedFromTheVisibleOpponentPose()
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
        for (int frame = 0; frame < 24; frame++)
        {
            human.Sample(None, frame >= 7 ? Down : None);
            if (session.CurrentState.Fighter(1).LogicState == FighterLogicState.Crouching)
                firstCrouch ??= frame;
            if (source.Prepare(frame).Player1 == Left) firstRetreat ??= frame;
            session.StepExact(1, inputSource: source);
        }
        Assert.True(firstCrouch > 7);
        Assert.Equal(firstCrouch + 4, firstRetreat);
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
