using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using NewKOF.Game;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;
using static NewKOF.BattleCore.Input.InputBits;
using GFile = Godot.FileAccess;

namespace NewKOF;

// Test assembly only. Reuse the normal palette binder, never write into user://.
public partial class BattleScene
{
    internal (int age, int? pose, int focusSeat, int focusTicks) FxProjection =>
        (_combatClock?.Sample(1)?.Age ?? -1, _combatClock?.Pose?.Frame,
            _combatClock?.FocusSeat ?? -1, _combatClock?.FocusTicks ?? 0);

    internal void BindFxSwatches()
    {
        const string id = "terry98-mvp-d-default", fighter = "TerryStrongRisingTackle";
        var asset = PaletteAsset.Read(id, GFile.GetFileAsBytes($"res://data/palettes/{id}.json"),
            GFile.GetSha256($"res://data/characters/{id}/manifest.json"),
            PaletteAsset.JsonDigest(GFile.GetFileAsBytes($"res://data/characters/{id}/binding.json"))).ForFighter(fighter);
        PaletteChoice Swatch(int slot, int a, int b)
        {
            int[] indices = asset.Banks.Single(x => x.Id == "body").Groups[0].Indices;
            var preset = new PalettePreset("T4", new() { [new("body", indices[0])] = a, [new("body", indices[1])] = b });
            return new(slot, fighter, asset, preset);
        }
        if (_visual1?.AnimationSet.FighterId != fighter || _visual2?.AnimationSet.FighterId != fighter)
            throw new InvalidOperationException("Expected two default Terrys. Use --ui-p2-default.");
        SetManagedPalettes([Swatch(2, 0x35EBC9, 0x006F67)], [Swatch(8, 0xEA81FF, 0x802D96)]);
        BindPalette(0, 0, fighter, _visual1);
        BindPalette(1, 0, fighter, _visual2);
    }
}

// Three paired passes. Only the control masks the afterimage layer. Preserve
// the input, sprite snapshots and logical clocks in all three passes.
public partial class Task4FxProbe : Node
{
    private GameRoot _game = null!;
    private string _folder = "", _stage = "";
    private int _render, _round, _start, _previous = -1, _finish;
    private readonly List<object> _frames = [];
    private readonly InputBits[] _keys = new InputBits[2];
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private readonly Dictionary<ulong, (Transform2D pose, Rect2 atlas, ulong texture, int frame)> _seen = [];
    private ShaderMaterial? _water;
    private bool _control;
    private string? _shot;
    private int _lastHp, _hit, _damageTick = -100, _super;

    public override void _Ready()
    {
        ProcessPriority = 100;
        _game = GetNode<GameRoot>("Game");
        string[] args = OS.GetCmdlineUserArgs();
        string Arg(string name) => args.Single(x => x.StartsWith(name + "="))[(name.Length + 1)..];
        _folder = Arg("--ui-shot-dir");
        _stage = Arg("--ui-auto-stage");
        _control = args.Contains("--fx-control");
        Directory.CreateDirectory(_folder);
        RenderingServer.FramePostDraw += Draw;
    }

    public override void _ExitTree()
    {
        RenderingServer.FramePostDraw -= Draw;
        _hash.Dispose();
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    // As in the O2 matched captures, only the test instance's water clock is
    // driven from battle state. Menu loading can differ between runs.
    private static ShaderMaterial AlignRoad(SubViewport view)
    {
        var road = view.GetNode<MeshInstance3D>("AsphaltHighlights");
        var material = (ShaderMaterial)road.GetActiveMaterial(0).Duplicate();
        string code = material.Shader.Code;
        Check(code.Contains("TIME"), "Unexpected water material");
        material.Shader = new Shader { Code = code.Replace("TIME", "probe_seconds")
            .Replace("shader_type spatial;", "shader_type spatial;\nuniform float probe_seconds;") };
        road.SetSurfaceOverrideMaterial(0, material);
        return material;
    }

    private static InputBits Keys(int round, int t)
    {
        if (round == 2)
            return t switch
            {
                >= 15 and < 18 => Down, >= 21 and < 24 => Left,
                >= 27 and < 30 => Right, 30 or 31 => Right | LightPunch,
                _ => None
            };
        if (t < 210)
            return t switch
            {
                >= 10 and <= 20 => Up,
                >= 70 and < 74 or >= 130 and < 134 => Down,
                74 => Up | Left,
                >= 75 and < 84 => Left,
                >= 134 and <= 146 => Right | Up,
                _ => None
            };
        // Follow the launch on foot so the second wave reaches the target.
        if (t is >= 292 and < 404) return Right;
        if (t >= 510) return (t - 510) % 60 < 30 ? Right : (t - 510) % 60 == 32 ? HeavyPunch : None;
        return ((t - 210) % 210) switch
        {
            >= 0 and < 3 => Down, >= 3 and < 6 => Down | Right,
            6 => Right, >= 7 and < 11 => Right | LightPunch, _ => None
        };
    }

    public override void _Process(double delta)
    {
        try
        {
            if (_finish > 0)
            {
                if (_finish == 1) _game.PrepareQuit();
                if (++_finish > 8) GetTree().Quit();
                return;
            }
            Check(++_render < 2400, $"Timed out on {_game.ShellScreen}, stage {_game.ShellStageId}");
            if (_game.ShellScreen != "Battle") return;
            var scene = _game.GetNode<BattleScene>("Battle");
            if (scene.ManagedPaused || scene.CurrentBattleState is not { } state) return;
            var ghosts = scene.GetNode<AfterimageVisualLayer>("Afterimages");
            if (_round != scene.CurrentMatchState.RoundNumber)
            {
                _game.GetNode("UiCapture").SetProcess(false);
                _round = scene.CurrentMatchState.RoundNumber;
                _start = state.Frame;
                _previous = -1;
                _lastHp = state.Fighter(1).Health;
                _damageTick = -100;
                _keys[0] = None;
                scene.InstallProbeBuffer(_keys);
                if (_round == 1) scene.BindFxSwatches();
                ghosts.Visible = !_control;
                var view = scene.GetNodeOrNull<SubViewport>("StageVisual/StageViewport");
                Check(scene.StageRuntime?.StageId == _stage && (view?.GetCamera3D() != null) ==
                    (_stage != "wing-twin-dragon-tower"), "Unexpected stage or fallback");
                if (_stage == "stage3d-alley") _water ??= AlignRoad(view!);
            }
            if (state.Frame == _previous) return;
            Check(scene.DroppedSteps == 0 && (_previous < 0 || state.Frame == _previous + 1), "Skipped step");
            var input = scene.CurrentEffectiveInput ?? throw new InvalidOperationException("Missing input");
            if (_previous >= 0)
                Check(input.Frame == _previous && input.Player1 == _keys[0] && input.Player2 == None, "Input mismatch");
            _hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(input));
            _hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(state));
            _previous = state.Frame;
            int t = state.Frame - _start;
            _keys[0] = Keys(_round, t);
            _water?.SetShaderParameter("probe_seconds", state.Frame / 60f);
            Record(scene, state, ghosts, t);
            if (_round == 2 && t == 76)
            {
                var data = new { stage = _stage, control = _control, hits = _hit, super = _super,
                    sha256 = Convert.ToHexString(_hash.GetHashAndReset()).ToLowerInvariant(), frames = _frames };
                File.WriteAllText(Path.Combine(_folder, "trace.json"), JsonSerializer.Serialize(data));
                GD.Print($"[T4FX] hits={_hit} super={_super} frames={_frames.Count}");
                _finish = 1;
            }
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }

    private void Record(BattleScene scene, BattleState state, AfterimageVisualLayer ghosts, int t)
    {
        int frame = state.Frame;
        var p1 = state.Fighter(0);
        var p2 = state.Fighter(1);
        if ((_round == 1 && t >= 210 && t % 30 == 0) || (_round == 2 && t % 10 == 0))
            GD.Print($"[T4FX] r{_round} frame={frame} t={t} move={p1.MoveId} target={p2.LogicState}");
        if (p2.Health < _lastHp)
        {
            _damageTick = t;
            _hit++;
            GD.Print($"[T4FX] r{_round} state={frame} hp {_lastHp} -> {p2.Health}");
        }
        _lastHp = p2.Health;
        if (state.SuperPause.IsActive) _super++;
        var hud = _game.GetNode<CanvasLayer>("HudLayer");
        var effects = scene.GetNode<Node2D>("EffectVisuals");
        var trail = ghosts.GetChildren().OfType<Node2D>().Where(n => !n.IsQueuedForDeletion()).ToArray();
        Check(trail.Length == ghosts.ActiveGhostCount && trail.Length <= 3, "Unexpected trail size");
        var boxes = new List<int[]>();
        var ages = new List<int>();
        var opacities = new List<float>();
        foreach (var node in trail)
        {
            var sprite = node.GetChild<Sprite2D>(0);
            ulong key = node.GetInstanceId();
            Check(sprite.Texture != null && sprite.TextureFilter == CanvasItem.TextureFilterEnum.Nearest, "Ghost filter");
            _seen.TryAdd(key, (sprite.GlobalTransform, sprite.RegionRect, sprite.Texture!.GetInstanceId(), frame));
            var old = _seen[key];
            Check(sprite.GlobalTransform == old.pose && sprite.RegionRect == old.atlas &&
                sprite.Texture.GetInstanceId() == old.texture, "Ghost changed after capture");
            var rect = sprite.GetGlobalTransformWithCanvas() * sprite.GetRect();
            boxes.Add([(int)Math.Floor(rect.Position.X), (int)Math.Floor(rect.Position.Y),
                (int)Math.Ceiling(rect.End.X), (int)Math.Ceiling(rect.End.Y)]);
            var ghostMaterial = sprite.Material as ShaderMaterial;
            Check(ghostMaterial != null && !ghostMaterial.GetShaderParameter("flash").AsBool() &&
                !ghostMaterial.GetShaderParameter("max_blink").AsBool(), "Detached palette or flash state");
            ages.Add(frame - old.frame);
            opacities.Add(node.Modulate.A);
        }
        var body = scene.GetNode<Node2D>("Fighter2").GetChildren().OfType<Sprite2D>().Single(x => x.Visible);
        var material = (ShaderMaterial)body.Material;
        bool painted = material.Shader.Code.Contains("uniform float strength");
        bool flash = !painted && material.GetShaderParameter("flash").AsBool();
        var fire = scene.GetNodeOrNull<ColorRect>("Embers");
        var light = scene.GetNodeOrNull<ColorRect>("ImpactLight");
        bool burning = fire?.Visible == true;
        float weight = burning ? ((ShaderMaterial)fire!.Material).GetShaderParameter("weight").AsSingle() : 0;
        bool halo = light?.Visible == true && ((ShaderMaterial)light.Material).GetShaderParameter("halo").AsBool();
        var fx = effects.GetChildren().OfType<Sprite2D>().Where(n => !n.IsQueuedForDeletion() && n.IsVisibleInTree() &&
            n.Texture?.ResourcePath == SuperSparkCatalog.AtlasPath(SuperTier.Normal))
            .Select(n => new { z = n.ZIndex, relative = n.ZAsRelative, cell = (int)n.RegionRect.Position.X / SuperSparkCatalog.CellWidth +
                (int)n.RegionRect.Position.Y / SuperSparkCatalog.CellHeight * SuperSparkCatalog.Columns }).ToArray();
        var projection = scene.FxProjection;
        var camera = scene.GetNode<Camera2D>("ManagedCamera");
        var lens = new[] { camera.Position.X, camera.Position.Y, camera.Zoom.X, camera.Zoom.Y };
        Check(hud.Layer == 10 && hud.Visible && effects.GetCanvasLayerNode() == null &&
              ghosts.GetIndex() < scene.GetNode<Node2D>("Fighter1").GetIndex() &&
              (!burning || fire!.ZIndex == -1 && fire.GetCanvasLayerNode() == null), "Layer order");
        string? label = _round == 1 ? t switch
        {
            25 => "ordinary", 89 => "hop", 149 => "superjump", 201 => "landed",
            233 => "wave", _ => null
        } : t == 6 ? "next" : _super is 5 or 13 && state.SuperPause.IsActive ? $"spark{_super}" : null;
        if (_round == 1 && (t - _damageTick) is 0 or 2 or 7 or 18 or 25 or 45)
            label = $"hit{_hit}_{t - _damageTick}";
        _shot = label;
        _frames.Add(new { round = _round, frame, t, hp = p2.Health, jump = p1.JumpKind.ToString(),
            air = p1.IsAirborne, move = p1.MoveId, ko = state.RoundOutro.IsActive, done = state.Round.IsFinished,
            freeze = state.SuperPause.IsActive, ages, opacities, boxes, painted, flash, burning, weight, halo,
            projection.age, projection.pose, projection.focusSeat, projection.focusTicks, lens, fx, label });
    }

    private void Draw()
    {
        if (_shot == null) return;
        using var image = GetViewport().GetTexture().GetImage();
        if (image.SavePng(Path.Combine(_folder, _shot + ".png")) != Error.Ok)
        {
            GD.PushError("PNG write failed");
            GetTree().Quit(1);
        }
        _shot = null;
    }
}
