using System.Diagnostics;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Netplay;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.Netplay;

public sealed partial class FriendRoom
{
    private readonly List<double> _rtt = new(), _replayMs = new();
    private readonly List<object> _results = new();
    private readonly HashSet<(int round, int id)> _events = new();
    private readonly Queue<int> _shots = new([35, 204, 418, 866, 1015, 1079, 1148]);
    private readonly Process _process = Process.GetCurrentProcess();
    private StreamWriter? _frames, _timings;
    private string? _out;
    private double _begin, _cpuStart, _nextSample, _nextMovie;
    private bool _record;
    private int _stalls, _confirmed, _roundEvents;
    private long _peakBytes;
    private ulong _lastHash;
    private readonly List<double> _batchMs = [], _hashMs = [], _drawMs = [], _publishMs = [],
        _updates = [], _witnessMs = [], _repairMs = [], _waitMs = [], _distance = [], _renderMs = [];
    private long _renderStart, _allocStart, _warmBytes, _batchBytes;
    private double _warmMs, _warmHashMs, _warmGcMs, _waitStart, _gcStart, _batchGc;
    private double _batchJit;
    private int _actionCorrections, _positionCorrections, _truncations, _gc0, _gc1, _gc2;
    private StreamWriter? _batches;
    private static double Elapsed(long start) => Stopwatch.GetElapsedTime(start).TotalMilliseconds;

    // Exercise first-use combat paths before Ready, using an immutable starting point and
    // throwaway sessions. No live match, input buffer or effect sink is advanced.
    private double _pipelineMs;
    private void WarmUp()
    {
        if (Demo && _args.Contains("--net-cold")) return;
        long start = Stopwatch.GetTimestamp();
        var compiled = System.Runtime.JitInfo.GetCompilationTime(true);
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        double gc = GC.GetTotalPauseDuration().TotalMilliseconds;
        var simulation = new BattleSimulation(_scene.CurrentDuelRoster!, _scene.StageRuntime!.Definition,
            playRoundEndOutro: true);
        var state = _scene.CurrentBattleState!;
        bool project = System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled;
        using (var preview = project ? new BattleScene.NetworkWarmup(_scene) : null)
        {
            // Exercise non-empty event formatting and duplicate checks only
            // when collecting proof. No synthetic rows or live event credits.
            var seen = _out != null && project ? new HashSet<(int, int)>() : null;
            for (int frame = 0; frame < 1301 && !state.Round.IsFinished; frame++)
            {
                var input = new FrameInput(frame, TerryDemo.Input(frame, 0), TerryDemo.Input(frame, 1));
                var step = simulation.Step(state, input);
                preview?.Observe(new PresentationFrame(1, frame, state, step.State, step.Events,
                    step.EventAnchors, step.ObjectContacts));
                if (seen != null && step.Events.Count > 0)
                {
                    // The empty opening event list never invokes BattleEvent equality.
                    if (_witness && seen.Count == 0 &&
                        !step.Events.SequenceEqual(Array.AsReadOnly(step.Events.ToArray())))
                        throw new InvalidOperationException("Event comparison preparation failed.");
                    foreach (var e in step.Events) seen.Add((1, e.EventId));
                    _ = FormatFrame(1, new(frame, 0, input, state, step));
                }
                state = step.State;
            }
        }
        _warmMs = Elapsed(start);
        start = Stopwatch.GetTimestamp();
        RollbackCheckpoint.ComputeHash(state);
        _warmHashMs = Elapsed(start);
        start = Stopwatch.GetTimestamp();
        WarmPipeline(simulation, _scene.CurrentBattleState!);
        _pipelineMs = Elapsed(start);
        _warmJitMs = (System.Runtime.JitInfo.GetCompilationTime(true) - compiled).TotalMilliseconds;
        _warmBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
        _warmGcMs = GC.GetTotalPauseDuration().TotalMilliseconds - gc;
    }

    private static void Prepare(Delegate method) =>
        System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.Method.MethodHandle);

    // Prime confirmation, mismatches and the match observer before Ready. This
    // match is disconnected from the room, presentation sinks and actual input.
    private void WarmPipeline(BattleSimulation simulation, BattleState initial)
    {
        var frames = new PresentationFrameBuffer();
        var match = new MatchSession(MatchRules.CreateDefault(), (_, _) => simulation.Roster, _ => initial,
            framePresented: frames.Enqueue, stageFactory: _ => _scene.StageRuntime!.Definition, roundEndOutro: true);
        match.StartMatch();
        var scratch = _witness
            ? new RollbackSession(simulation, initial, 0, 0, 8, requirePeerHashes: true)
            : match.CurrentRound!.StartRollback(0, 0, 8);
        var channels = new DuelChannels(_transport, static (_, _) => { });
        var opening = new DuelPacket(DuelOp.Open, 1, Digest: new byte[32]);
        channels.Send(DuelPacket.Hello(0, 0, 0, 0, 8, _transport), 0);
        channels.OpenRound(opening, scratch);
        channels.Receive(DuelChannels.Control, opening, static _ => true);
        var poses = new PredictedPoseTimeline(static () => { }, static _ => { });
        var inputs = new InputBuffer();
        var sample = inputs.Prepare(0);
        RollbackConfirmation confirmed = default;
        if (_out != null)
        {
            scratch.Replayed += static t => _ = FormatReplay(1, t);
            scratch.ReplayedBatch += static b => _ = FormatBatch(1, b);
        }
        var scratchHashes = new List<double>();
        scratch.Confirmed += c => confirmed = c;
        scratch.HashMeasured += scratchHashes.Add;
        bool bundle = _transport == DuelTransport.Redundant;
        var remote = new DuelPacket(bundle ? DuelOp.InputBundle : DuelOp.Input, 1, 0, (ushort)InputBits.Right);
        if (!scratch.TryAdvance(sample.Player1) || !poses.Project(scratch, 1) ||
            !channels.Receive(bundle ? DuelChannels.Inputs : DuelChannels.Control, remote,
                p => scratch.ReceiveInput(p.Frame, (InputBits)p.Value)) ||
            scratch.RollbackCount != 1 || scratch.ConfirmedFrame != 0 || scratchHashes.Count != 1 || scratch.IsWaiting)
            throw new InvalidOperationException("Rollback preparation failed.");
        inputs.Commit(sample);
        channels.Send(new(DuelOp.Input, 1, 0, (ushort)sample.Player1), 0);
        var hash = new DuelPacket(DuelOp.Hash, 1, 0, confirmed.Hash);
        channels.Send(hash, 0);
        if (!channels.Receive(DuelChannels.Control, hash, p => scratch.ReceiveHash(p.Frame, p.Value)) ||
            scratch.VerifiedFrame != 0)
            throw new InvalidOperationException("Verification preparation failed.");
        channels.Repair(1, 0);
        if (_witness) BattleScene.CheckWitness(match, confirmed);
        var first = frames.Drain().Single();
        if (first.LogicFrame != 0 || !match.IsFrameSyncIntact || !ReferenceEquals(initial, _scene.CurrentBattleState))
            throw new InvalidOperationException("Warm-up leaked into live round.");

        if (!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled) return;
        Prepare((Action<RollbackConfirmation>)Commit);
        Prepare((Action<double>)UpdateFight);
        Prepare((Action)TrySeal);
        Prepare((Action<bool>)TrackWait);
        Prepare((Action<int>)ProbeKeyboard);
        Prepare((Action<int, InputBits>)ValidateProbeBits);
        Prepare((Action<int, int, InputBits>)SampleFeedback);
        Prepare((Action<RollbackConfirmation>)ConfirmFeedback);
        Prepare((Action)DrawFeedback);
        Prepare((Action)CaptureFight);
        Prepare((Func<RollbackConfirmation, bool, double>)_scene.CommitNetworkFrame);
        Prepare((Action<RollbackSession, double>)_scene.DrawNetworkMovement);
        _scene.PrepareNetworkPresentation();
        if (_trace != null)
        {
            var feedback = new InputFeedbackTrace(1, 1, initial);
            feedback.Sample(0, 0, InputBits.Right, 0);
            feedback.Confirm(first.StateAfter, 0);
            feedback.Draw(first.StateAfter, 0, null, 0);
            _ = _scene.NetworkClip(Seat);
            _trace.PrepareTrace(_link!);
        }
        if (_out != null)
        {
            // Prime the stream path with a real header. Keep the frame log's
            // buffering, byte boundaries and all measured counters unchanged.
            _timings!.Flush();
            _ = _frames!.BaseStream.Position;
            _ = FormatFrame(1, confirmed);
            Prepare((Action)RecordRound);
            Prepare((Action<RollbackConfirmation>)RecordFrame);
            Prepare((Action<RollbackTiming>)RecordReplay);
            Prepare((Action<RollbackBatch>)RecordBatch);
            Prepare((Action<BattleState, BattleState, double>)RecordCorrection);
        }
    }

    private void PreDraw()
    {
        _renderStart = _tick != null || _phase == Phase.Sealing || (_phase == Phase.Playing && Now >= _startAt)
            ? Stopwatch.GetTimestamp() : 0;
    }

    private void PostDraw()
    {
        if (_renderStart != 0)
        {
            double render = Elapsed(_renderStart);
            _renderStart = 0;
            _renderMs.Add(render);
            _tick?.PostDraw(render);
        }
        PostDrawFeedback();
    }

    private void TrackWait(bool waiting)
    {
        if (_out == null) return;
        if (waiting)
        {
            _stalls++;
            if (_waitStart == 0) _waitStart = Now;
            _tick?.Waiting(_session);
        }
        else if (_waitStart != 0)
        {
            double ms = (Now - _waitStart) * 1000;
            _waitMs.Add(ms);
            _tick?.WaitEnded(ms);
            _waitStart = 0;
        }
    }

    private void RecordBatch(RollbackBatch b)
    {
        _batchBytes += b.AllocatedBytes;
        _batchGc += b.PauseMilliseconds;
        _batchJit += b.JitMilliseconds;
        _batchMs.Add(b.Milliseconds);
        _tick?.Replay(b.Milliseconds);
        _batches!.Write(FormatBatch(_round, b));
    }

    private static string FormatBatch(int round, RollbackBatch b) =>
        FormattableString.Invariant($"{round},{b.StartFrame},{b.Length},{b.Milliseconds:F6},{b.AllocatedBytes},{b.Gen0},{b.Gen1},{b.Gen2},{b.PauseMilliseconds:F6},{b.JitMilliseconds:F6},");

    private void RecordCorrection(BattleState before, BattleState after, double ms)
    {
        _repairMs.Add(ms);
        double distance = 0;
        bool action = false;
        if (before.Frame != after.Frame) _truncations++;
        else
        {
            for (int seat = 0; seat < 2; seat++)
            {
                var a = before.Fighter(seat);
                var b = after.Fighter(seat);
                double x = a.PositionX.ToDouble() - b.PositionX.ToDouble();
                double y = a.PositionY.ToDouble() - b.PositionY.ToDouble();
                distance = Math.Max(distance, Math.Sqrt(x*x + y*y));
                action |= a.LogicState != b.LogicState || a.Facing != b.Facing ||
                    a.MoveId != b.MoveId || a.MoveElapsedFrames != b.MoveElapsedFrames;
            }
            _distance.Add(distance);
            if (distance > 0) _positionCorrections++;
            if (action) _actionCorrections++;
        }
        _batches!.WriteLine(FormattableString.Invariant($"{ms:F6},{before.Frame},{after.Frame},{distance:F6},{action}"));
    }

    private static object Stats(List<double> values, bool time = true)
    {
        values.Sort();
        double At(double q) => values.Count == 0 ? 0 : values[(int)Math.Ceiling(values.Count * q) - 1];
        return new { count = values.Count, mean = values.DefaultIfEmpty().Average(), p95 = At(0.95),
            p99 = At(0.99), max = At(1), overBudget = time ? values.Count(v => v > 1000d / 60) : (int?)null };
    }

    private void BeginReport()
    {
        _begin = Now;
        _cpuStart = _process.TotalProcessorTime.TotalSeconds;
        if (Arg("--net-proof") is not { } path) return;
        if (!Path.IsPathFullyQualified(path) || OperatingSystem.IsWindows() && !path.StartsWith("D:\\", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Use an absolute evidence path (drive D on Windows).");
        _out = Path.Combine(path, "p" + (Seat + 1));
        Directory.CreateDirectory(_out);
        if (File.Exists(Path.Combine(_out, "frames.csv")))
            throw new IOException("Evidence already exists. Use a fresh directory.");
        _noShots = _args.Contains("--net-no-shots");
        if (_args.Contains("--net-trace"))
        {
            _trace = new TickTrace(_out);
            _link!.Trace = _trace.Wire;
        }
        _record = Demo && _args.Contains("--net-video") && DisplayServer.GetName() != "headless";
        if (_record) Directory.CreateDirectory(Path.Combine(_out, "movie"));
        _frames = new StreamWriter(Path.Combine(_out, "frames.csv"));
        _frames.WriteLine("round,frame,p1,p2,hash,events");
        _timings = new StreamWriter(Path.Combine(_out, "replay.csv"));
        _timings.WriteLine("round,frame,milliseconds");
        _batches = new StreamWriter(Path.Combine(_out, "batches.csv"));
        _batches.WriteLine("round,start,length,ms,allocatedBytes,gen0,gen1,gen2,pauseMs,jitMs,repairMs,oldFrame,newFrame,maxUnits,actionChanged");
        _allocStart = GC.GetTotalAllocatedBytes();
        _gcStart = GC.GetTotalPauseDuration().TotalMilliseconds;
        _gc0 = GC.CollectionCount(0);
        _gc1 = GC.CollectionCount(1);
        _gc2 = GC.CollectionCount(2);
        if (DisplayServer.GetName() != "headless")
        {
            RenderingServer.FramePreDraw += PreDraw;
            RenderingServer.FramePostDraw += PostDraw;
        }
    }

    private void UpdateReport()
    {
        if (_out == null || Now < _nextSample || _phase != Phase.Playing || _session.NextFrame < 30) return;
        _nextSample = Now + 0.25;
        _process.Refresh();
        _peakBytes = Math.Max(_peakBytes, _process.WorkingSet64);
        _rtt.Add(_link!.Rtt);
    }

    private void RecordReplay(RollbackTiming tick)
    {
        _replayMs.Add(tick.Milliseconds);
        _timings?.WriteLine(FormatReplay(_round, tick));
    }

    private static string FormatReplay(int round, RollbackTiming tick) =>
        FormattableString.Invariant($"{round},{tick.Frame},{tick.Milliseconds:F6}");

    private void RecordFrame(RollbackConfirmation c)
    {
        _lastHash = c.Hash;
        _confirmed++;
        foreach (var e in c.Step.Events)
        {
            if (!_events.Add((_round, e.EventId))) throw new InvalidDataException("Repeated confirmed effect.");
            _roundEvents++;
        }
        _frames?.WriteLine(FormatFrame(_round, c));
    }

    private static string FormatFrame(int round, RollbackConfirmation c) =>
        $"{round},{c.Frame},{(ushort)c.Input.Player1},{(ushort)c.Input.Player2},{c.Hash:X16}," +
        string.Join('|', c.Step.Events.Select(e => $"{e.EventId}-{e.Type}"));

    private void RecordRound()
    {
        long start = Stopwatch.GetTimestamp();
        var result = new
        {
            match = _matchNumber, round = _round, verified = _session.VerifiedFrame + 1, reliable = _link!.ReliableHashFrame + 1,
            hash = _lastHash.ToString("X16"),
            Match.P1Wins, Match.P2Wins, reason = Match.CurrentRoundReason.ToString(), events = _roundEvents,
            _session.RollbackCount, _session.ReplayedFrames, _session.MaxRollbackLength,
            _session.ReplayMilliseconds, _session.MaxReplayFrameMilliseconds
        };
        // Keep the full immutable summary for report.json. JSON reflection,
        // console logging and forced disk flush do not belong on the seal path.
        _results.Add(result);
        _roundEvents = 0;
        _tick?.Summary(Elapsed(start));
    }

    private void FinishReport()
    {
        double elapsed = Now - _begin;
        _process.Refresh();
        double allocatedMiB = (GC.GetTotalAllocatedBytes() - _allocStart) / 1048576d;
        _replayMs.Sort();
        _rtt.Sort();
        static double Percentile(List<double> items, double q) =>
            items.Count == 0 ? 0 : items[(int)Math.Ceiling(items.Count * q) - 1];
        string report = JsonSerializer.Serialize(new
        {
            Seat, wireVersion = DuelPacket.WireVersion, snapshotProtocol = RollbackCheckpoint.ProtocolVersion, _local.Delay, _local.Window, elapsed, confirmed = _confirmed, events = _events.Count,
            debugBuild = OS.IsDebugBuild(), screenshots = !_noShots, trace = _trace != null,
            feedback = FeedbackStats(),
            transport = _transport.ToString(), witness = _witness, matches = _matches,
            warmup = new { simulationMs = _warmMs, hashMs = _warmHashMs, bytes = _warmBytes, gcMs = _warmGcMs, jitMs = _warmJitMs, pipelineMs = _pipelineMs },
            profile = new { replayMs = Stats(_replayMs), batchMs = Stats(_batchMs), repairMs = Stats(_repairMs),
                hashMs = Stats(_hashMs), witnessMs = Stats(_witnessMs), confirmedViewMs = Stats(_publishMs),
                predictedViewMs = Stats(_drawMs), updateMs = Stats(_updates), renderMs = Stats(_renderMs),
                waitMs = Stats(_waitMs), totalWaitMs = _waitMs.Sum(), batchBytes = _batchBytes, batchPauseMs = _batchGc, batchJitMs = _batchJit,
                allocatedMiB, gcPauseMs = GC.GetTotalPauseDuration().TotalMilliseconds - _gcStart,
                gen0 = GC.CollectionCount(0) - _gc0, gen1 = GC.CollectionCount(1) - _gc1, gen2 = GC.CollectionCount(2) - _gc2 },
            poses = _scene.NetworkPoseStats, corrections = new { position = _positionCorrections,
                action = _actionCorrections, differentFrames = _truncations, worldUnits = Stats(_distance, false) },
            channels = new { _link!.UnreliableSent, _link.RefreshSent, _link.ReconciliationYields, _link.RepairsSent, _link.RepairsReceived, _link.RedundantReceived,
                _link.StaleBundles, _link.BufferedBundles, _link.Delivery },
            stalls = _stalls, rounds = _results, samples = _rtt.Count, rttMeanMs = _rtt.DefaultIfEmpty().Average(),
            rttP95Ms = Percentile(_rtt, 0.95), rttMaxMs = Percentile(_rtt, 1),
            replayMeanMs = _replayMs.DefaultIfEmpty().Average(), replayP95Ms = Percentile(_replayMs, 0.95),
            _link!.Sent, _link.Received, txBytesSec = _link.Sent / elapsed, rxBytesSec = _link.Received / elapsed,
            cpuCorePercent = 100 * (_process.TotalProcessorTime.TotalSeconds - _cpuStart) / elapsed,
            logicalCpus = System.Environment.ProcessorCount, sampledPeakWorkingMiB = _peakBytes / 1048576d,
            peakWorkingMiB = _process.PeakWorkingSet64 / 1048576d
        });
        CloseReport();
        if (_out != null) File.WriteAllText(Path.Combine(_out, "report.json"), report);
        GD.Print("[LAN] complete " + report);
        if (!_noShots && _out != null && DisplayServer.GetName() != "headless") SaveView("final");
    }

    private void CaptureFight()
    {
        if (_noShots || _out == null || DisplayServer.GetName() == "headless") return;
        if (_round == 1 && _shots.TryPeek(out int frame) && _session.ConfirmedFrame >= frame)
            SaveView($"r1-f{_shots.Dequeue():D4}");
    }

    private void CaptureRoom(string name)
    {
        if (!_noShots && _out != null && DisplayServer.GetName() != "headless") SaveView(name);
    }

    private void CaptureMovie()
    {
        if (!_record || _phase is Phase.Connecting or Phase.Hello or Phase.Checking or Phase.Failed ||
            Now < _nextMovie) return;
        _nextMovie = Now + 1d / 15;
        SaveView(Path.Combine("movie", Time.GetTicksMsec().ToString("D10")), true);
    }

    private async void SaveView(string name, bool jpeg = false)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (!IsInsideTree()) return;
        using var image = GetViewport().GetTexture().GetImage();
        var error = jpeg ? image.SaveJpg(Path.Combine(_out!, name + ".jpg"), 0.90f)
            : image.SavePng(Path.Combine(_out!, name + ".png"));
        if (error != Error.Ok) GD.PushError($"Screenshot error {error}.");
    }

    private void CloseReport()
    {
        EndFeedback();
        if (_link != null) _link.Trace = null;
        _trace?.Dispose();
        _trace = _tick = null;
        if (_batches != null && DisplayServer.GetName() != "headless")
        {
            RenderingServer.FramePreDraw -= PreDraw;
            RenderingServer.FramePostDraw -= PostDraw;
        }
        _batches?.Dispose();
        _batches = null;
        _frames?.Dispose();
        _timings?.Dispose();
    }
}
