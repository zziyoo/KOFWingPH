using System.Diagnostics;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.Game;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF;

// Test build only. Drive the normal buffer by logical frame so render batching and
// refresh rate do not change a single input sample in the A/B comparison.
public partial class BattleScene
{
    internal void InstallStageBenchmark() => _tracedSource = new Movement(_match.RoundInputBuffer);

    // A second, explicit capture mode for desktops with competing windows.
    // Keep the probe's key transitions, game buffer, effective-input checks
    // and independent replay. Only the OS focus-dependent event path is bypassed.
    internal void InstallProbeBuffer(InputBits[] keys) =>
        _tracedSource = new ProbeInput(_match.RoundInputBuffer, keys);

    private sealed class ProbeInput(InputBuffer buffer, InputBits[] keys) : IInputSource
    {
        public FrameInput Prepare(int frame)
        {
            buffer.Sample(keys[0], keys[1]);
            return buffer.Prepare(frame);
        }

        public void Commit(FrameInput input) => buffer.Commit(input);
    }

    private sealed class Movement(InputBuffer buffer) : IInputSource
    {
        public FrameInput Prepare(int frame)
        {
            var (a, b) = (frame % 240) switch
            {
                < 45 => (Left, Right),
                < 72 => (Left, Left),
                < 76 => (Down, None),
                < 87 => (Right | Up, Right),
                < 146 => (Right, Right),
                < 166 => (LightPunch, Left),
                < 170 => (None, Down),
                < 181 => (Left, Up | Left),
                < 228 => (Left, Left),
                _ => (None, None),
            };
            buffer.Sample(a, b);
            FrameInput prepared = buffer.Prepare(frame);
            if (prepared != new FrameInput(frame, a, b))
                throw new InvalidOperationException($"Unexpected live input at {frame}");
            return prepared;
        }

        public void Commit(FrameInput input) => buffer.Commit(input);
    }
}

/// <summary>Real time only. Exclude menu, VS, intro, warm-up and GPU counter queries.</summary>
public partial class StageBenchmark : Node
{
    private GameRoot _game = null!;
    private BattleScene? _battle;
    private readonly List<long> _intervals = new(16000);
    private readonly List<object> _counters = new();
    private long _last;
    private int _end, _exit, _lastSample, _start, _seconds = 12;
    private string _out = "";

    public override void _Ready()
    {
        ProcessPriority = 100;
        _game = GetNode<GameRoot>("Game");
        string[] args = OS.GetCmdlineUserArgs();
        _out = args.Single(a => a.StartsWith("--measure="))["--measure=".Length..];
        if (args.FirstOrDefault(a => a.StartsWith("--measure-seconds=")) is { } duration)
            _seconds = Math.Clamp(int.Parse(duration.Split('=')[1]), 4, 84);
    }

    public override void _Process(double delta)
    {
        long now = Stopwatch.GetTimestamp();
        if (_exit != 0)
        {
            if (_exit == 3)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            if (++_exit == 12) GetTree().Quit();
            return;
        }
        if (_battle == null)
        {
            if (_game.ShellScreen != "Battle") return;
            _battle = _game.GetNode<BattleScene>("Battle");
            _battle.InstallStageBenchmark();
        }
        int frame = _battle.CurrentLogicFrame;
        if (_battle.ManagedPaused || frame < 120) return;
        if (_end == 0)
        {
            if (_last != 0) _intervals.Add(now - _last);
            else _start = frame;
            _last = now;
            if (frame < 120 + _seconds * 60) return;
            _end = frame;
        }

        // Query the driver separately, sampling visible geometry over a complete cycle.
        if (frame - _lastSample < 10) return;
        _lastSample = frame;
        var view = _battle.GetNodeOrNull<SubViewport>("StageVisual/StageViewport");
        int Visible(Viewport.RenderInfo info) => view?.GetRenderInfo(Viewport.RenderInfoType.Visible, info) ?? 0;
        _counters.Add(new
        {
            frame,
            videoBytes = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed),
            drawCalls = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
            primitives = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
            setDrawCalls = Visible(Viewport.RenderInfo.DrawCallsInFrame),
            setTriangles = Visible(Viewport.RenderInfo.PrimitivesInFrame),
        });
        if (_counters.Count < 24) return;
        var size = DisplayServer.WindowGetSize();
        var result = new
        {
            stage = _game.ShellStageId, window = new[] { size.X, size.Y },
            gpu = RenderingServer.GetVideoAdapterName(), maxFps = Engine.MaxFps,
            sceneWidth = view?.Size.X, sceneHeight = view?.Size.Y,
            seconds = _seconds, start = _start, end = _end, dropped = _battle.DroppedSteps,
            hz = Stopwatch.Frequency, ticks = _intervals, samples = _counters,
        };
        File.WriteAllText(_out, JsonSerializer.Serialize(result));
        GD.Print($"[StageBenchmark] {result.stage} {_start}..{_end} n={_intervals.Count} dropped={result.dropped}");
        _game.PrepareQuit();
        _exit = 1;
    }
}
