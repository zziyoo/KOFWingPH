using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Adaptive;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using Xunit;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF.BattleCore.Tests;

/// <summary>Integration contracts for the local challenger. All input samples and weights are synthetic.</summary>
public sealed class AdaptiveIntegrationTests : IDisposable
{
    private const string Fighter = "TerryStrongRisingTackle", Mode = "Default";
    private readonly string _match = Guid.NewGuid().ToString("N");
    private string ModelFile => Path.Combine(AppContext.BaseDirectory, _match + ".nkai");
    private string LogFile => Path.Combine(AppContext.BaseDirectory, _match + ".nklog");
    private static readonly Lazy<(FightRoster Roster, RulesFingerprint Rules)> Fixture = new(() => LoadFixture());

    private static (FightRoster, RulesFingerprint) LoadFixture([System.Runtime.CompilerServices.CallerFilePath] string file = "")
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "../.."));
        string json = "";
        var roster = TrainingArena.Load(root, Fighter, Fighter, s => json = s);
        return (roster, RulesFingerprint.FromJson(json, roster.AirTechAnimationFramesFor(0),
            roster.ActionBufferFramesFor(0)));
    }

    public void Dispose()
    {
        File.Delete(ModelFile);
        File.Delete(LogFile);
    }

    [Fact]
    public void SimulationAndInferenceDoNotDependOnTheGameOrOfflineTrainer()
    {
        var simulation = typeof(BattleSession).Assembly;
        var inference = typeof(AdaptiveSource).Assembly;
        Assert.NotSame(simulation, inference);
        Assert.DoesNotContain(simulation.GetReferencedAssemblies(), a => a.Name == inference.GetName().Name);
        Assert.Contains(inference.GetReferencedAssemblies(), a => a.Name == simulation.GetName().Name);
        foreach (var runtime in new[] { simulation, inference })
            Assert.DoesNotContain(runtime.GetReferencedAssemblies(),
                a => a.Name is "AdaptiveLab" or "NewKOF" || a.Name!.StartsWith("Godot", StringComparison.Ordinal));
    }

    private static ModelPackage Wave(bool follow = false)
    {
        var weights = new float[follow ? FollowPolicy.WeightCount : TimingPolicy.WeightCount];
        int bias = follow ? FollowPolicy.OutputBias : TimingPolicy.OutputBias;
        weights[bias + 144] = 32; // 236A relative to current facing
        weights[bias + SequencePolicy.Edge + 1] = 32;
        if (follow) return ModelPackage.CreateFollow(Fighter, Mode, 1, TrainingKind.Clone, weights, Fixture.Value.Rules);
        return ModelPackage.CreateTiming(Fighter, Mode, 1, TrainingKind.Clone, weights, 0, 0, Fixture.Value.Rules);
    }

    private static (BattleSession Session, InputBuffer Keyboard) OpenRound()
    {
        var arena = new TrainingArena(Fixture.Value.Roster, 4);
        arena.Reset(771023);
        var session = new BattleSession(arena.State, new FixedStepScheduler(paused: true),
            simulation: new BattleSimulation(arena.Roster, arena.Stage.Bounds));
        var keyboard = new InputBuffer();
        // Same handoff as BattleScene.CompleteOpeningInput. AI perception starts after READY.
        session.PrimeOpeningInputs(Enumerable.Range(0, 11).Select(FrameInput.Empty).ToArray(), keyboard);
        session.Scheduler.Resume();
        return (session, keyboard);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedImportDuringDuelLeavesBothPoliciesPinnedAndCommittedInputsReplayExactly(bool follow)
    {
        var original = Wave(follow);
        original.Save(ModelFile);
        ModelPackage Load() => ModelPackage.Load(ModelFile, Fighter, Mode, Fixture.Value.Rules);
        var loaded = Load();
        var (live, keyboard) = OpenRound();
        var (playback, _) = OpenRound();
        IInputSource source = new AdaptiveSource(() => live.CurrentState, Fixture.Value.Roster,
            keyboard, loaded, loaded, null, seed: 87331);
        var recognized = new HashSet<int>();
        while (!live.CurrentState.Round.IsFinished)
        {
            int frame = live.CurrentState.Frame;
            if (frame == 18)
            {
                // Even a matching checksum cannot make non-finite weights valid.
                byte[] bytes = File.ReadAllBytes(ModelFile);
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(bytes.Length - 36), float.NaN);
                SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32), bytes.AsSpan(bytes.Length - 32));
                File.WriteAllBytes(ModelFile, bytes);
                Assert.Throws<InvalidDataException>(() => Load());
                Assert.Equal(bytes, File.ReadAllBytes(ModelFile));
            }
            keyboard.Sample(HeavyKick, HeavyKick);
            var proposal = source.Prepare(frame);
            Assert.Equal(proposal, source.Prepare(frame));
            if (frame < 11 + 15) Assert.Equal(FrameInput.Empty(frame), proposal);
            Assert.True(Vision.IsLegal(proposal.Player1) && Vision.IsLegal(proposal.Player2));
            live.StepExact(1, inputSource: source);
            var committed = live.LastCommittedStep!;
            Assert.Equal(proposal, committed.Input);
            foreach (var e in committed.Events)
                if (e.Type == BattleEventType.MoveStarted && e.MoveId == "TerryPowerWave1000")
                    recognized.Add(e.SourceFighterId);

            playback.StepExact(1, _ => committed.Input);
            Assert.Equal(committed.Events, playback.LastCommittedStep!.Events);
            Assert.Equal(committed.State.Fighters, playback.CurrentState.Fighters);
            Assert.Equal(committed.State.Projectiles, playback.CurrentState.Projectiles);
            Assert.Equal(committed.State.RoundTimerRemainingFrames, playback.CurrentState.RoundTimerRemainingFrames);
            Assert.Equal(committed.State.Round, playback.CurrentState.Round);
        }
        Assert.True(recognized.SetEquals([0, 1]));
        Assert.True(loaded.Weights.SequenceEqual(original.Weights));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SyntheticSeatCanRevokeBeforeCommitAndResumeWithoutRetainingThePrivateKey(int seat)
    {
        var (live, keyboard) = OpenRound();
        using (var recorder = new LocalRecorder(AppContext.BaseDirectory, seat, Fighter, Mode, _match))
        {
            var source = new AdaptiveSource(() => live.CurrentState, Fixture.Value.Roster, keyboard,
                seat == 1 ? Wave() : null, seat == 0 ? Wave() : null, recorder);
            keyboard.Sample(HeavyPunch, HeavyPunch);
            source.Prepare(11);
            recorder.Enabled = false;
            live.StepExact(1, inputSource: source);
            Assert.False(File.Exists(LogFile));
            keyboard.Sample(Right, Left);
            recorder.Enabled = true;
            source.Prepare(12);
            Assert.False(File.Exists(LogFile));
            live.StepExact(1, inputSource: source);
            Assert.Null(recorder.Error);
        }
        var lines = File.ReadAllLines(LogFile);
        Assert.Equal(2, lines.Length);
        Assert.Equal(seat, JsonSerializer.Deserialize<CaptureHeader>(lines[0])!.Seat);
        var sample = JsonSerializer.Deserialize<CaptureFrame>(lines[1])!;
        Assert.True(sample.SegmentStart);
        Assert.Equal(12, sample.Frame);
        Assert.Equal(seat == 0 ? Right : Left, (InputBits)sample.Bits);
        Assert.All(sample.Observation[^8..], value => Assert.Equal(0f, value));
    }
}
