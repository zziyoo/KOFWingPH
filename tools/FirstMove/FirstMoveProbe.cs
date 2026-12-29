using System.Diagnostics;
using System.Runtime;
using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Input;
using static NewKOF.BattleCore.Input.InputBits;
using NewKOF.Game;

namespace NewKOF;

public partial class BattleScene
{
    internal InputBuffer FirstMoveBuffer => _match.RoundInputBuffer;
    internal void SetProbeInput(IInputSource source) => _tracedSource = source;
    internal int FireAge => _combatClock?.Sample(1)?.Age ?? -1;
}

// Fixed delta only. Bracket normal GameRoot + BattleScene processing. No renderer
// synchronization, logging or serialization inside either attack window.
public partial class FirstMoveProbe : Node
{
    private readonly List<PresentationFrame> _history = new(320);
    private readonly Dictionary<int, string> _images = new();
    private readonly Dictionary<int, ulong> _canvas = new();
    private bool _inspect;
    private readonly List<Sample> _rows = new(320);
    private readonly record struct Sample(int Frame, double Ms, long Methods, double JitMs,
        bool Projectile, int Hp, int Fire);
    private GameRoot _game = null!;
    private BattleScene? _scene;
    private Sequence _input = null!;
    private int _exit;
    private long _entered, _vs, _allocated, _tick, _methods;
    private TimeSpan _jit;
    private double _entryMs, _vsMs, _bootMs;
    private const int Cold = 120, Hot = Cold + 104, End = Hot + 80;

    // Task4's first 236A. Let P2 walk back into range after knockback, then repeat.
    private sealed class Sequence(InputBuffer buffer) : IInputSource
    {
        internal int Commits;
        internal int Bad;
        public FrameInput Prepare(int frame)
        {
            int t = frame - (frame >= Hot ? Hot : Cold);
            var a = t switch
            {
                < 0 => None, < 3 => Down, < 6 => Down | Right, 6 => Right,
                < 11 => Right | LightPunch, _ => None
            };
            var b = t is >= 80 and < 101 ? Left : None;
            buffer.Sample(a, b);
            var value = buffer.Prepare(frame);
            if (value != new FrameInput(frame, a, b)) Bad++;
            return value;
        }

        public void Commit(FrameInput input)
        {
            buffer.Commit(input);
            Commits++;
        }
    }

    public override void _EnterTree() => _entered = Stopwatch.GetTimestamp();

    public override void _Ready()
    {
        _game = GetNode<GameRoot>("Game");
        ProcessPriority = 100;
        GetTree().ProcessFrame += Begin;
        _inspect = OS.GetCmdlineUserArgs().Contains("--inspect-draws");
        if (_inspect) RenderingServer.FramePostDraw += Inspect;
    }

    public override void _ExitTree()
    {
        GetTree().ProcessFrame -= Begin;
        if (_inspect) RenderingServer.FramePostDraw -= Inspect;
    }

    // Separate graphics runs only. Readback and counter queries can force synchronization.
    private void Inspect()
    {
        if (_exit != 0 || _scene == null) return;
        int f = _scene.CurrentLogicFrame;
        if (f is not (120 or 128 or 143 or 151 or 152 or 153 or 159 or 186 or 253 or 254)) return;
        using var image = GetViewport().GetTexture().GetImage();
        _images[f] = Convert.ToHexString(SHA256.HashData(image.GetData()));
        _canvas[f] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsCanvas);
    }

    private void Begin()
    {
        _tick = Stopwatch.GetTimestamp();
        _methods = JitInfo.GetCompiledMethodCount(true);
        _jit = JitInfo.GetCompilationTime(true);
    }

    public override void _Process(double delta)
    {
        double ms = Stopwatch.GetElapsedTime(_tick).TotalMilliseconds;
        long methods = JitInfo.GetCompiledMethodCount(true) - _methods;
        double jit = (JitInfo.GetCompilationTime(true) - _jit).TotalMilliseconds;
        if (_exit != 0)
        {
            if (++_exit == 4) { GC.Collect(); GC.WaitForPendingFinalizers(); }
            if (_exit == 12) GetTree().Quit();
            return;
        }
        if (_scene == null)
        {
            if (_game.ShellScreen == "Versus" && _vs == 0)
            {
                _vs = Stopwatch.GetTimestamp();
                _allocated = GC.GetTotalAllocatedBytes();
            }
            if (_game.ShellScreen != "Battle") return;
            _entryMs = ms;
            _vsMs = Stopwatch.GetElapsedTime(_vs).TotalMilliseconds;
            _bootMs = Stopwatch.GetElapsedTime(_entered).TotalMilliseconds;
            _scene = _game.GetNode<BattleScene>("Battle");
            _game.GetNode("UiCapture").SetProcess(false);
            _scene.HudFrame += _history.Add;
            _input = new Sequence(_scene.FirstMoveBuffer);
            _scene.SetProbeInput(_input);
        }
        if (_scene.ManagedPaused) return;
        var state = _scene.CurrentBattleState!;
        _rows.Add(new(state.Frame, ms, methods, jit, state.Projectiles.Count > 0,
            state.Fighter(1).Health, _scene.FireAge));
        if (state.Frame < End) return;
        long allocated = GC.GetTotalAllocatedBytes() - _allocated;
        long heap = GC.GetTotalMemory(false);
        long rss = System.Environment.WorkingSet;
        string output = OS.GetCmdlineUserArgs().Single(a => a.StartsWith("--report=")).Split('=', 2)[1];
        var result = new
        {
            stage = _scene.StageRuntime!.StageId, display = DisplayServer.GetName(),
            method = RenderingServer.GetCurrentRenderingMethod(), adapter = RenderingServer.GetVideoAdapterName(),
            cold = Cold, hot = Hot, entryMs = _entryMs, vsMs = _vsMs, bootMs = _bootMs,
            images = _images, canvas = _canvas, warmViewAlive = _scene.HasNode("WarmCombatShaders"),
            heap, rss, allocated, drops = _scene.DroppedSteps, commits = _input.Commits,
            bad = _input.Bad, frames = _history.Count, inputs = _scene.FirstMoveBuffer.History.Count, rows = _rows,
            sha256 = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
                new { inputs = _scene.FirstMoveBuffer.History, frames = _history })))
        };
        File.WriteAllText(output, JsonSerializer.Serialize(result));
        _scene.HudFrame -= _history.Add;
        _history.Clear();
        _game.PrepareQuit();
        _exit = 1;
    }
}
