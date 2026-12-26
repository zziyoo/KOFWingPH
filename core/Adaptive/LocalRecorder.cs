using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Adaptive;

public sealed record CaptureHeader(string Version, string Match, string Fighter, string Mode, int Seat, string Opponent);
public sealed record CaptureFrame(int Frame, float[] Observation, ushort Bits, bool SegmentStart);

/// <summary>Created only on explicit opt-in. One match per file, with no other player's keys.</summary>
public sealed class LocalRecorder : IDisposable
{
    public static readonly string Version = "NKLOG1-" + BattleState.CurrentStateVersion + "-" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Vision.Schema + "|" + PolicyActions.Schema)));
    public int Seat { get; }
    public string FighterId { get; }
    public string? Error { get; private set; }
    private bool _enabled = true, _segment = true, _disposed;
    private readonly string _mode, _match, _path;
    private StreamWriter? _output;
    private int _last = -1;

    public bool Enabled
    {
        get => _enabled && Error == null && !_disposed;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            _segment = true;
            if (!value) TryWrite(() => _output?.Flush());
        }
    }

    public LocalRecorder(string directory, int seat, string fighterId, string mode, string matchId)
    {
        if (seat is not (0 or 1) || !Guid.TryParseExact(matchId, "N", out _))
            throw new ArgumentException("Expected a seat and a unique match ID.");
        string full = Path.GetFullPath(directory);
        if (OperatingSystem.IsWindows() && !full.StartsWith(@"D:\", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a recording directory on D:.");
        _path = Path.Combine(full, matchId + ".nklog");
        (Seat, FighterId, _mode, _match) = (seat, fighterId, mode, matchId);
    }

    private void TryWrite(Action write)
    {
        try { write(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Error = "Recording stopped. " + e.Message;
        }
    }

    public void Record(int frame, float[] observation, InputBits absolute, string rival)
    {
        if (!Enabled) return;
        TryWrite(() =>
        {
            if (_output == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                _output = new StreamWriter(new FileStream(_path, FileMode.CreateNew, FileAccess.Write, FileShare.None));
                _output.WriteLine(JsonSerializer.Serialize(new CaptureHeader(Version, _match, FighterId, _mode, Seat, rival)));
            }
            bool start = _segment || _last + 1 != frame;
            // The frame after resuming must not persist a key held while capture was off.
            if (start) observation = WithoutPriorInput(observation);
            _output.WriteLine(JsonSerializer.Serialize(new CaptureFrame(frame, observation, (ushort)absolute, start)));
            _segment = false;
            _last = frame;
        });
    }

    private static float[] WithoutPriorInput(float[] observation)
    {
        var copy = (float[])observation.Clone();
        copy.AsSpan(Vision.Size - 8).Clear();
        return copy;
    }

    public void Dispose()
    {
        _disposed = true;
        TryWrite(() => _output?.Dispose());
    }
}
