using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.Game;
using static NewKOF.BattleCore.Input.InputBits;

namespace NewKOF;

// Test-only. The same probe builds against 984b358 and the candidate.
public partial class BattleScene
{
    internal InputBuffer MotionBuffer => _match.RoundInputBuffer;
    internal void InjectMotion(IInputSource source) => _tracedSource = source;
    internal FighterVisual MotionFighter => _visual1!;
    internal int Ghosts => _afterimageLayer!.ActiveGhostCount;
    internal void PaintFixture()
    {
        var sprite = MotionFighter.SpriteSource ?? throw new Exception("missing test atlas");
        using var image = (Image)sprite.CanvasSprite.Texture.GetImage().Duplicate();
        image.Convert(Image.Format.Rgba8);
        byte[] data = image.GetData();
        for (int i = 0; i < data.Length; i += 4)
            if (data[i+3] == 0) data[i] = data[i+1] = data[i+2] = 0;
        var bank = new PaletteBank("unit", false, new() { [1] = 0xfd4848 }, [0], [], "run");
        MotionFighter.SetPalette(new SpritePalette(MotionFighter.AnimationSet.VisualId, [bank],
            new Dictionary<string, IReadOnlyDictionary<int, int>> { ["unit"] = new Dictionary<int,int> { [1] = 0x40dbff } },
            new Dictionary<int, string> { [0] = PaletteAsset.Digest(data) }));
    }
}

public partial class MotionProbe : Node
{
    private sealed class Tape(InputBuffer buffer) : IInputSource
    {
        internal int Commits;
        public FrameInput Prepare(int f)
        {
            var a = f switch
            {
                12 or 13 or >= 16 and < 32 => Right,
                >= 45 and < 49 or >= 99 and < 103 or >= 153 and < 157 => Down,
                >= 49 and < 64 => Up | Left,
                >= 103 and < 118 or >= 157 and < 172 => Up | Right,
                >= 204 and < 219 => Left, 219 => LightPunch, _ => None
            };
            var b = f switch { >= 153 and < 204 => Down, >= 204 and < 219 => Right, _ => None };
            buffer.Sample(a, b);
            FrameInput input = buffer.Prepare(f);
            if (input != new FrameInput(f, a, b)) throw new Exception("input mismatch");
            return input;
        }
        public void Commit(FrameInput input) { buffer.Commit(input); Commits++; }
    }

    private readonly List<PresentationFrame> _frames = new();
    private readonly List<object> _rows = new();
    private readonly Dictionary<string, string> _images = new();
    private GameRoot _game = null!;
    private BattleScene? _battle;
    private Tape _tape = null!;
    private string _folder = "", _capture = "";
    private int _pause, _exit;
    private ColorRect? _layer;
    private bool _draw;

    public override void _Ready()
    {
        _game = GetNode<GameRoot>("Game");
        ProcessPriority = 100;
        _folder = OS.GetCmdlineUserArgs().Single(a => a.StartsWith("--out="))[6..];
        _draw = DisplayServer.GetName() != "headless";
        if (_draw) RenderingServer.FramePostDraw += Capture;
    }

    public override void _ExitTree()
    {
        if (_draw) RenderingServer.FramePostDraw -= Capture;
    }

    partial void CheckMotion();

    private void Capture()
    {
        if (_capture.Length == 0) return;
        using var image = GetViewport().GetTexture().GetImage();
        _images.Add(_capture, Convert.ToHexString(SHA256.HashData(image.GetData())));
        if (image.SavePng(Path.Combine(_folder, _capture + ".png")) != Error.Ok)
            throw new IOException("save");
        _capture = "";
    }

    public override void _Process(double delta)
    {
        if (_exit != 0)
        {
            if (++_exit == 4)
            {
                File.WriteAllText(Path.Combine(_folder, "released.txt"),
                    (_layer == null || !GodotObject.IsInstanceValid(_layer)).ToString());
                _layer = null;
                _game.PrepareQuit();
            }
            // Fixed-delta callbacks can finish before the Dummy audio mixer
            // retires the MP3 playback. Give it wall time after PrepareQuit.
            if (!_draw && _exit is >= 5 and <= 9) OS.DelayMsec(20);
            if (_exit == 11) { GC.Collect(); GC.WaitForPendingFinalizers(); }
            if (_exit == 15) GetTree().Quit();
            return;
        }
        if (_battle == null)
        {
            if (_game.ShellScreen != "Battle") return;
            _game.GetNode("UiCapture").SetProcess(false);
            _battle = _game.GetNode<BattleScene>("Battle");
            _battle.HudFrame += _frames.Add;
            _tape = new Tape(_battle.MotionBuffer);
            _battle.InjectMotion(_tape);
        }
        if (_battle.ManagedPaused && _pause == 0) return;
        var state = _battle.CurrentBattleState!;
        int f = state.Frame;
        if (f == 14 && OS.GetCmdlineUserArgs().Contains("--test-palette")) _battle.PaintFixture();
        string id = f.ToString();
        if (f == 25 && _pause == 0)
        {
            _battle.SetManagedPaused(true);
            _pause = 1;
            id += "p";
        }
        else if (_pause == 1)
        {
            _battle.SetManagedPaused(false);
            _pause = 2;
            id += "r";
        }
        var root = _battle.GetNode<Node2D>("Fighter1");
        var sprite = _battle.MotionFighter.SpriteSource;
        var target = (CanvasItem?)sprite?.CanvasSprite ?? root.GetNode<ColorRect>("Body");
        var layer = target.GetNodeOrNull<ColorRect>("CharacterMotionBlur");
        _layer ??= layer;
        var tr = GetViewport().GetFinalTransform() * target.GetGlobalTransformWithCanvas();
        var item = state.Fighter(0);
        _rows.Add(new
        {
            id, action = item.LogicState.ToString(), jump = item.JumpKind.ToString(), facing = item.Facing.ToString(),
            hp = state.Fighter(1).Health, stop = item.HitstopRemainingFrames, ghosts = _battle.Ghosts,
            clip = _battle.MotionFighter.CurrentClip, paint = sprite?.ActiveLookup != null,
            matrix = new[] {tr.X.X, tr.X.Y, tr.Y.X, tr.Y.Y, tr.Origin.X, tr.Origin.Y},
            active = layer?.IsVisibleInTree() == true,
            bound = layer?.Material is ShaderMaterial mat && mat.GetShaderParameter("atlas").AsGodotObject() != null,
            layers = root.FindChildren("CharacterMotionBlur", "ColorRect", true, false).Count
        });
        if (f is 16 or 19 or 21 or 23 or 24 or 25 or 26 or 32 or 33 or 36 or 55 or 58 or 72 or 83 or
            91 or 109 or 112 or 126 or 138 or 145 or 173 or 174 or 175 or 199 or 225 or 226 or 238 or 240)
            _capture = id;
        if (f < 240) return;

        var inputs = _battle.MotionBuffer.History;
        var result = new
        {
            renderer = RenderingServer.GetCurrentRenderingMethod(), adapter = RenderingServer.GetVideoAdapterName(),
            mode = DisplayServer.GetName(), stage = _battle.StageRuntime!.StageId,
            drops = _battle.DroppedSteps, commits = _tape.Commits, inputs = inputs.Count, frames = _frames.Count,
            sha256 = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { inputs, frames = _frames })))
        };
        if (OS.GetCmdlineUserArgs().Contains("--check-motion")) CheckMotion();
        _battle.HudFrame -= _frames.Add;
        _frames.Clear();
        _exit = 1;
        CallDeferred(MethodName.Finish, JsonSerializer.Serialize(result));
    }

    private void Finish(string json)
    {
        // Defer the reset through the next process frame, after F240 readback.
        void Reset()
        {
            GetTree().ProcessFrame -= Reset;
            _battle!.RestartManagedMatch();
            _battle.SetManagedPaused(true);
            int live = _battle.FindChildren("CharacterMotionBlur", "ColorRect", true, false)
                .Count(n => ((ColorRect)n).Visible);
            File.WriteAllText(Path.Combine(_folder, "result.json"), JsonSerializer.Serialize(
                new { run = JsonSerializer.Deserialize<JsonElement>(json), rows = _rows, images = _images, live }));
            _battle.StopManagedBattle();
        }
        GetTree().ProcessFrame += Reset;
    }
}
