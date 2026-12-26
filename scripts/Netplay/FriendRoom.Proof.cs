using System.Diagnostics;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Netplay;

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

    private void BeginReport()
    {
        _begin = Now;
        _cpuStart = _process.TotalProcessorTime.TotalSeconds;
        if (Arg("--net-proof") is not { } path) return;
        if (!Path.IsPathFullyQualified(path) || !path.StartsWith("D:\\", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Use an absolute D drive evidence path.");
        _out = Path.Combine(path, "p" + (Seat + 1));
        Directory.CreateDirectory(_out);
        _record = Demo && _args.Contains("--net-video") && DisplayServer.GetName() != "headless";
        if (_record) Directory.CreateDirectory(Path.Combine(_out, "movie"));
        _frames = new StreamWriter(Path.Combine(_out, "frames.csv"));
        _frames.WriteLine("round,frame,p1,p2,hash,events");
        _timings = new StreamWriter(Path.Combine(_out, "replay.csv"));
        _timings.WriteLine("round,frame,milliseconds");
    }

    private void UpdateReport()
    {
        if (Now < _nextSample || _phase != Phase.Playing || _session.NextFrame < 30) return;
        _nextSample = Now + 0.25;
        _process.Refresh();
        _peakBytes = Math.Max(_peakBytes, _process.WorkingSet64);
        _rtt.Add(_link!.Rtt);
    }

    private void RecordReplay(RollbackTiming tick)
    {
        _replayMs.Add(tick.Milliseconds);
        _timings?.WriteLine(FormattableString.Invariant($"{_round},{tick.Frame},{tick.Milliseconds:F6}"));
    }

    private void RecordFrame(RollbackConfirmation c)
    {
        _lastHash = c.Hash;
        _confirmed++;
        foreach (var e in c.Step.Events)
        {
            if (!_events.Add((_round, e.EventId))) throw new InvalidDataException("Repeated confirmed effect.");
            _roundEvents++;
        }
        _frames?.WriteLine($"{_round},{c.Frame},{(ushort)c.Input.Player1},{(ushort)c.Input.Player2},{c.Hash:X16}," +
            string.Join('|', c.Step.Events.Select(e => $"{e.EventId}-{e.Type}")));
    }

    private void RecordRound()
    {
        var result = new
        {
            round = _round, verified = _session.VerifiedFrame + 1, hash = _lastHash.ToString("X16"),
            Match.P1Wins, Match.P2Wins, reason = Match.CurrentRoundReason.ToString(), events = _roundEvents,
            _session.RollbackCount, _session.ReplayedFrames, _session.MaxRollbackLength,
            _session.ReplayMilliseconds, _session.MaxReplayFrameMilliseconds
        };
        GD.Print("[LAN] round " + JsonSerializer.Serialize(result));
        _results.Add(result);
        _roundEvents = 0;
        _frames?.Flush();
    }

    private void FinishReport()
    {
        double elapsed = Now - _begin;
        _process.Refresh();
        _replayMs.Sort();
        _rtt.Sort();
        static double Percentile(List<double> items, double q) =>
            items.Count == 0 ? 0 : items[(int)((items.Count - 1) * q)];
        string report = JsonSerializer.Serialize(new
        {
            Seat, _local.Delay, _local.Window, elapsed, confirmed = _confirmed, events = _events.Count,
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
        if (_out != null && DisplayServer.GetName() != "headless") SaveView("final");
    }

    private void CaptureFight()
    {
        if (_out == null || DisplayServer.GetName() == "headless") return;
        if (_round == 1 && _shots.TryPeek(out int frame) && _session.ConfirmedFrame >= frame)
            SaveView($"r1-f{_shots.Dequeue():D4}");
    }

    private void CaptureRoom(string name)
    {
        if (_out != null && DisplayServer.GetName() != "headless") SaveView(name);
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
        _frames?.Dispose();
        _timings?.Dispose();
    }
}
