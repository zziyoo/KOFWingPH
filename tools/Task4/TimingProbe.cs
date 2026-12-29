using System.Diagnostics;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.Game;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF;

// Added by Probe.targets only. The game's scheduler, clocks, presentation and
// rendering options remain in charge. Validate the effective input at each step.
public partial class BattleScene
{
    internal bool SoakInterpolated => _previewGroundTravel;
    internal bool SoakHighRefresh => _highRefreshTravel;
    internal int SoakGhosts => _afterimageLayer?.GetChildCount() ?? 0;
    internal int SoakFire => _combatClock?.Sample(1)?.Age ?? -1;
    internal void SoakInput(TimingProbe.Sequence source) => _tracedSource = source;
    internal InputBuffer SoakBuffer => _match.RoundInputBuffer;
}

public partial class TimingProbe : Node
{
    // Never use --fixed-fps here. First 120 ticks warm up, then wait with two
    // neutral controllers. Fire a wave every 36 seconds so a 5 minute run fits
    // in one standard 1000 HP duel, interleaved with movement and shadow jumps.
    internal sealed class Sequence(InputBuffer buffer, int active) : IInputSource
    {
        internal int Last = -1;
        internal int Bad;
        internal int Commits;

        public FrameInput Prepare(int frame)
        {
            if (Last >= 0 && frame != Last + 1) Bad++;
            var (a, b) = Script(frame - active);
            buffer.Sample(a, b);
            var result = buffer.Prepare(frame);
            if (result != new FrameInput(frame, a, b)) Bad++;
            return result;
        }

        public void Commit(FrameInput input)
        {
            buffer.Commit(input);
            Last = input.Frame;
            Commits++;
        }

        private static (InputBits, InputBits) Script(int t)
        {
            if (t < 0) return (None, None);
            if (t % 2160 < 12)
                return ((t % 2160) switch
                {
                    < 3 => Down, < 6 => Down | Right, 6 => Right,
                    < 11 => Right | LightPunch, _ => None
                }, None);
            return (t % 360) switch
            {
                < 85 => (None, None),
                < 135 => (Left, Left),
                < 139 => (Down, None),
                < 153 => (Up | Right, Right),
                < 211 => (Right, Right),
                < 215 => (None, Down),
                215 => (None, Up | Right),
                < 246 => (None, Right),
                < 296 => (Left, Left),
                < 330 => (Left, Right),
                _ => (None, None)
            };
        }
    }

    private const int Start = 120;
    private GameRoot _game = null!;
    private BattleScene? _scene;
    private Sequence _source = null!;
    private string _output = "";
    private int _active, _end, _exit;
    private long _last;
    private int _committed;
    private float _refresh;
    private readonly List<int[]> _rows = new();
    private readonly List<object> _memory = new();
    private int _nextMemory = Start;

    public override void _Ready()
    {
        _game = GetNode<GameRoot>("Game");
        ProcessPriority = 100;
        string Value(string key) => OS.GetCmdlineUserArgs().Single(s => s.StartsWith(key + "=")).Split('=', 2)[1];
        _active = Start + 60 * int.Parse(Value("--neutral"));
        _end = _active + 60 * int.Parse(Value("--active"));
        _output = Value("--timing");
        _rows.Capacity = _end * 4;
    }

    public override void _Process(double delta)
    {
        long now = Stopwatch.GetTimestamp();
        if (_exit != 0)
        {
            if (++_exit == 10) GetTree().Quit();
            return;
        }
        if (_scene == null)
        {
            if (_game.ShellScreen != "Battle") return;
            _scene = _game.GetNode<BattleScene>("Battle");
            _game.GetNode("UiCapture").SetProcess(false);
            _source = new Sequence(_scene.SoakBuffer, _active);
            _scene.SoakInput(_source);
        }
        var s = _scene;
        int f = s.CurrentLogicFrame;
        if (s.CurrentMatchState.RoundNumber > 1 || s.CurrentBattleState?.Round.IsFinished == true)
        {
            GD.PushError($"Early termination F{f}");
            GetTree().Quit(2);
            return;
        }
        if (f < Start || s.ManagedPaused) return;
        if (_last == 0)
        {
            _refresh = DisplayServer.ScreenGetRefreshRate((int)DisplayServer.ScreenOfMainWindow);
            _committed = _source.Commits;
        }
        var state = s.CurrentBattleState!;
        int flags = (s.SoakHighRefresh ? 1 : 0) | (s.SoakInterpolated ? 2 : 0) |
                    (s.SoakGhosts > 0 ? 4 : 0) | (s.SoakFire >= 0 ? 8 : 0) |
                    (state.Fighter(0).IsAirborne ? 16 : 0);
        int us = _last == 0 ? 0 : (int)Math.Round((now - _last) * 1e6 / Stopwatch.Frequency);
        _rows.Add([f, us, (int)Math.Round(delta * 1e6), (int)s.DroppedSteps, flags]);
        _last = now;
        if (f >= _nextMemory)
        {
            _memory.Add(new { frame = f, managed = GC.GetTotalMemory(false), workingSet = System.Environment.WorkingSet });
            _nextMemory += 30 * 60;
        }
        if (f < _end) return;
        var view = s.GetNodeOrNull<SubViewport>("StageVisual/StageViewport");
        var window = DisplayServer.WindowGetSize();
        var result = new
        {
            stage = s.StageRuntime!.StageId, window = new[] { window.X, window.Y },
            sub = new[] { view?.Size.X ?? 0, view?.Size.Y ?? 0 }, msaa = view?.Msaa3D.ToString(),
            gpu = RenderingServer.GetVideoAdapterName(), method = RenderingServer.GetCurrentRenderingMethod(),
            driver = RenderingServer.GetCurrentRenderingDriverName(), cap = Engine.MaxFps,
            vsync = DisplayServer.WindowGetVsyncMode().ToString(), refresh = _refresh,
            finalRefresh = DisplayServer.ScreenGetRefreshRate((int)DisplayServer.ScreenOfMainWindow),
            active = _active, end = _end, badInputs = _source.Bad,
            commits = _source.Commits - _committed, p2Hp = state.Fighter(1).Health,
            videoBytes = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed),
            memory = _memory, rows = _rows
        };
        File.WriteAllText(_output, JsonSerializer.Serialize(result));
        GD.Print($"[Timing] {s.StageRuntime.StageId} {_refresh} Hz F{f}, drops {s.DroppedSteps}");
        _game.PrepareQuit();
        _exit = 1;
    }
}
