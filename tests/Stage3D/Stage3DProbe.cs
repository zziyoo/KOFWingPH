using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using NewKOF;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;
using static NewKOF.BattleCore.Input.InputBits;

/// <summary>
/// Test scene only. UiCapture enters the match via menu events. Observe the committed
/// frame after BattleScene._Process, then send the next inputs through Godot.
/// --fixed-fps 60 belongs before "--" so that the normal KO outro remains enabled.
/// </summary>
public partial class Stage3DProbe : Node
{
    private GameRoot _game = null!;
    private string _stage = "", _output = "";
    private bool _lighting;
    private ShaderMaterial? _road;
    private readonly List<object> _views = [];
    private bool _expect3D, _training, _smoke, _buffered;
    private int _render, _round, _start, _finish, _exit, _replayed, _knockouts, _freeze;
    private float _maxProjectionError;
    private double _maxHeight, _maxSeparation;
    private int _side;
    private readonly InputBits[] _held = new InputBits[2];
    private readonly List<object> _shots = [];
    private readonly List<string> _pending = [];
    private readonly HashSet<string> _seen = [];
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private BattleSimulation? _simulation;
    private BattleState? _replay;
    private SubViewport? _background;
    private Stream? _trace;
    private readonly List<string> _inputDiffs = [];

    public override void _Ready()
    {
        ProcessPriority = 100;
        _game = GetNode<GameRoot>("Game");
        string[] args = OS.GetCmdlineUserArgs();
        string Arg(string key) => args.FirstOrDefault(a => a.StartsWith(key + "="))?[(key.Length + 1)..] ?? "";
        _stage = Arg("--ui-auto-stage");
        _output = Arg("--ui-shot-dir");
        _training = Arg("--ui-auto-start") == "training";
        _expect3D = args.Contains("--expect-3d");
        _lighting = args.Contains("--lighting-captures");
        _smoke = args.Contains("--stage3d-smoke");
        _buffered = args.Contains("--probe-buffer") && !_training;
        if (_stage.Length == 0 || _output.Length == 0 || Arg("--ui-auto-start") is not ("pvp" or "training"))
        {
            GD.PrintErr("Specify --ui-auto-start=pvp|training --ui-auto-stage=<id> --ui-shot-dir=<folder>");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_output);
        if (args.Contains("--trace-frames"))
            _trace = new System.IO.Compression.GZipStream(
                File.Create(Path.Combine(_output, "trace.ndjson.gz")), System.IO.Compression.CompressionLevel.Fastest);
        RenderingServer.FramePostDraw += Capture;
    }

    public override void _ExitTree()
    {
        RenderingServer.FramePostDraw -= Capture;
        _hash.Dispose();
        _trace?.Dispose();
    }

    private static void Require(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    public override void _Process(double delta)
    {
        if (_finish > 0)
        {
            if (_finish == 1) _game.PrepareQuit();
            if (_finish == 3)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            if (++_finish >= 12) GetTree().Quit(_exit);
            return;
        }
        try
        {
            Require(++_render <= 13500, $"Timeout on {_game.ShellScreen}, selected {_game.ShellStageId}");
            if (_game.ShellScreen == "StageSelect" && _game.ShellStageId == _stage)
                Shot("selection");
            if (_game.ShellScreen == "Results")
            {
                Shot("results");
                Complete();
                return;
            }
            if (_game.ShellScreen != "Battle") return;
            BattleScene scene = _game.GetNode<BattleScene>("Battle");
            if (scene.ManagedPaused || scene.CurrentBattleState is not { } state) return;
            if (_round != scene.CurrentMatchState.RoundNumber)
            {
                // The menu driver would otherwise auto-confirm a rematch during shutdown.
                _game.GetNode("UiCapture").SetProcess(false);
                _round = scene.CurrentMatchState.RoundNumber;
                _start = state.Frame;
                if (_buffered) scene.InstallProbeBuffer(_held);
                _replay = null;
                _simulation = null;
                Require(scene.StageRuntime?.StageId == _stage && scene.TrainingMode == _training, "Wrong mode or stage");
                _background = scene.GetNodeOrNull<SubViewport>("StageVisual/StageViewport");
                Require((_background?.GetCamera3D() != null) == _expect3D, "Unexpected 2D/3D route");
            }
            if (_lighting && _stage == "stage3d-alley")
            {
                _road ??= SyncWater(_background!);
                _road.SetShaderParameter("probe_seconds", state.Frame / 60f);
            }
            if (_replay?.Frame == state.Frame)
            {
                if (state.Round.Reason == RoundEndReason.Knockout)
                    Shot($"ko-{_round}", scene);
                return;
            }
            Require(scene.DroppedSteps == 0, "Nonzero dropped steps");
            Replay(scene, state);
            int tick = state.Frame - _start;
            if (!_training && _round == 1 && (tick is 31 or 41) && _expect3D)
                TestZoom(scene, tick == 31 ? .72f : 1.18f);
            if (_expect3D) CheckProjection(scene);
            Inspect(scene, state, tick);
            var next = _training ? (tick is >= 30 and < 53 ? Right :
                tick is 60 or 100 or 140 ? LightPunch : None, None) :
                Script(_round, tick);
            if (state.Round.IsFinished || state.RoundOutro.IsActive) next = (None, None);
            SetKeys(0, next.Item1);
            SetKeys(1, next.Item2);
            if ((_lighting && tick == 610) || (_smoke && tick == 48) || (_training && tick == 180)) Complete();
        }
        catch (Exception e) { Fail(e); }
    }

    // Menu loading takes a variable number of render frames. Drive only the test
    // instance's ripple clock from the same battle frame for every paired PNG.
    private static ShaderMaterial SyncWater(SubViewport view)
    {
        var road = view.GetNode<MeshInstance3D>("AsphaltHighlights");
        var material = (ShaderMaterial)road.GetActiveMaterial(0).Duplicate();
        string code = material.Shader.Code;
        Require(code.Contains("TIME"), "Missing asphalt clock");
        material.Shader = new Shader
        {
            Code = code.Replace("TIME", "probe_seconds").Replace("shader_type spatial;",
                "shader_type spatial;\nuniform float probe_seconds;")
        };
        road.SetSurfaceOverrideMaterial(0, material);
        return material;
    }

    // Start from each first live post-intro snapshot. From then on the replay can
    // use only the actual input samples, never load a later frame from the game.
    private void Replay(BattleScene scene, BattleState state)
    {
        FrameInput input = scene.CurrentEffectiveInput ?? throw new InvalidOperationException("Missing input");
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(state);
        if (_replay == null)
        {
            _simulation = new BattleSimulation(scene.CurrentActiveRoster!, scene.StageRuntime!.Definition,
                _training ? new TrainingRules { PreventKnockout = true, HealthRecoveryPerFrame = 0 } : null,
                playRoundEndOutro: true);
            _replay = state;
        }
        else
        {
            Require(_replay.Frame == input.Frame && input.Frame + 1 == state.Frame, "Use --fixed-fps 60 before --");
            _replay = _simulation!.Step(_replay, input).State;
            Require(json.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(_replay)) &&
                _replay.Fighters.SequenceEqual(state.Fighters), $"Replay divergence R{_round} F{state.Frame}");
            _replayed++;
        }
        byte[] inputJson = JsonSerializer.SerializeToUtf8Bytes(input);
        if (!_training && (input.Player1 != _held[0] || input.Player2 != _held[1]))
            _inputDiffs.Add($"R{_round} F{input.Frame}: {_held[0]}/{_held[1]} -> {input.Player1}/{input.Player2}");
        if (_trace != null)
        {
            _trace.Write(inputJson);
            _trace.WriteByte(10);
            _trace.Write(json);
            _trace.WriteByte(10);
        }
        _hash.AppendData(inputJson);
        _hash.AppendData(json);
    }

    // No game camera code is changed. Inject two single-frame presentation samples,
    // anchored to the same Y=0 floor. The next live frame restores the authored lens.
    private static void TestZoom(BattleScene scene, float factor)
    {
        var camera = scene.GetNode<Camera2D>("ManagedCamera");
        camera.Zoom *= factor;
        camera.Position = new Vector2(camera.Position.X, StageRuntime.WorldGroundY -
            (StageRuntime.WorldGroundY - camera.Position.Y) / factor);
        camera.ForceUpdateScroll();
        double pixels = camera.Zoom.X * scene.GetViewport().GetFinalTransform().X.Length();
        scene.GetNode<StageVisualLayer>("StageVisual").SetCamera(camera.Position, pixels, camera.Zoom.X);
    }

    private void CheckProjection(BattleScene scene)
    {
        var lens = scene.GetNode<Camera2D>("ManagedCamera");
        var view = _background!;
        var camera = view.GetCamera3D();
        Vector2 size = scene.GetViewportRect().Size;
        foreach (float x in new[] { -2f, 0f, 2f })
        {
            Vector2 actual = camera.UnprojectPosition(new Vector3(x, 0, 0)) / (Vector2)view.Size * size;
            var foot = new Vector2(StageRuntime.WorldCenterX + x * scene.StageRuntime!.Scene3D!.UnitsPerMeter,
                StageRuntime.WorldGroundY);
            Vector2 expected = size * .5f + (foot - lens.Position) * lens.Zoom;
            _maxProjectionError = Math.Max(_maxProjectionError, actual.DistanceTo(expected));
        }
    }

    private static (InputBits, InputBits) Script(int round, int t)
    {
        if (round == 1 && t < 760)
            return t switch
            {
                // Align the arc so Terry crosses the crouching opponent near its apex.
                >= 50 and <= 56 => (Right, None),
                >= 60 and <= 63 or >= 116 and <= 119 => (Down, Down),
                >= 64 and <= 78 => (Right | Up, Down),
                >= 120 and <= 134 => (Left | Up, Down),
                >= 79 and <= 168 => (None, Down),
                >= 171 and <= 173 => (Down, None),
                174 => (Up | Left, None),
                >= 175 and <= 184 => (Left, None),
                // Saturate the legal separation, then put each player on a physical wall.
                >= 224 and <= 288 or >= 620 and <= 684 => (Left, Right),
                >= 302 and <= 431 => (Left, Left),
                >= 444 and <= 605 => (Right, Right),
                694 or 695 or >= 699 and <= 751 => (Right, Left),
                _ => (None, None),
            };
        if (round > 1 && t < 55) return (t is >= 5 and < 50 ? Right : None, None);
        // Down, back, forward + light punch. Advance and repeat heavy punches after recovery.
        int attack = t - (round == 1 ? 760 : 55);
        return (attack switch
        {
            >= 0 and < 3 => Down,
            >= 6 and < 9 => Left,
            >= 12 and < 15 => Right,
            15 or 16 => Right | LightPunch,
            >= 145 when (attack - 145) % 51 < 19 => Right,
            >= 145 when (attack - 145) % 51 == 21 => HeavyPunch,
            _ => None,
        }, None);
    }

    private void SetKeys(int seat, InputBits bits)
    {
        if (_buffered)
        {
            _held[seat] = bits;
            return;
        }
        InputBits delta = _held[seat] ^ bits;
        if (delta == None) return;
        foreach (var bit in new[] { Left, Right, Up, Down, LightPunch, HeavyPunch })
        {
            if ((delta & bit) == 0) continue;
            Key key = InputBindings.Current.Keys(seat, Enum.Parse<FightAction>(bit.ToString()))[0];
            using var ev = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = (bits & bit) != 0 };
            Input.ParseInputEvent(ev);
        }
        _held[seat] = bits;
    }

    private void Inspect(BattleScene scene, BattleState state, int tick)
    {
        FighterState a = state.Fighter(0), b = state.Fighter(1);
        var arena = scene.StageRuntime!.Definition;
        Require(arena.GroundY.RawValue == 0 &&
            state.Fighters.All(f => f.PositionX >= arena.MinX && f.PositionX <= arena.MaxX &&
                                    f.PositionY.RawValue >= 0), $"Arena breach F{state.Frame}");
        double separation = Math.Abs((a.PositionX - b.PositionX).ToDouble());
        _maxSeparation = Math.Max(_maxSeparation, separation);
        if (arena.MaximumFighterSeparation is { } limit)
            Require(separation <= limit.ToDouble() + .001, $"Separation {separation} > {limit}");
        if (tick == 20 && _round == 1) Shot("center", scene);
        if (_training)
        {
            if (tick == 54) scene.SetDebugBoxes(true);
            if (tick == 65) Shot("training-boxes", scene);
            if (tick == 82) scene.SetDebugBoxes(false);
            if (tick == 165 && b.Health < b.MaxHealth) Shot("training-hit", scene);
            return;
        }
        if (state.Round.Reason == RoundEndReason.Knockout) _knockouts++;
        if (_round > 1)
        {
            if (tick == 3) Shot("next-round", scene);
            return;
        }
        if (_expect3D && (tick is 31 or 41)) Shot(tick == 31 ? "zoom-out" : "zoom-in", scene);
        if (a.JumpKind == JumpKind.SuperJump)
        {
            _maxHeight = Math.Max(_maxHeight, a.PositionY.ToDouble());
            if (a.VelocityY.RawValue <= 0 && a.PositionY.ToDouble() >= _maxHeight)
                Shot("apex", scene);
        }
        if (tick is >= 84 and <= 91) Shot($"jump-{tick:D3}", scene);
        int side = Math.Sign((a.PositionX - b.PositionX).RawValue);
        if (_side != 0 && side == -_side && a.IsAirborne)
            Shot(side > 0 ? "cross-right" : "cross-left", scene);
        if (side != 0) _side = side;
        if (a.JumpKind == JumpKind.HyperHop && a.PositionYUnits > 45) Shot("hyper-hop", scene);
        if (a.LogicState == FighterLogicState.Running && b.LogicState == FighterLogicState.Running)
            Shot("run", scene);
        if (tick == 279) Shot("spread", scene);
        if (tick > 370 && a.PositionX == arena.MinX) Shot("left-wall", scene);
        if (tick > 550 && b.PositionX == arena.MaxX) Shot("right-wall", scene);
        if (state.SuperPause.IsActive && ++_freeze == 9) Shot("super-pause", scene);
        if (state.Projectiles.Count > 0) Shot("projectile", scene);
        if (tick == 827 && b.Health < b.MaxHealth) Shot("projectile-damage", scene);
    }

    private void Shot(string name, BattleScene? scene = null)
    {
        if (_lighting && name is not ("center" or "apex" or "left-wall" or "right-wall")) return;
        if (!_seen.Add(name)) return;
        var state = scene?.CurrentBattleState;
        var lens = scene?.GetNode<Camera2D>("ManagedCamera");
        var item = new
        {
            name, render = _render, round = _round, logic = state?.Frame,
            cameraX = lens?.Position.X, zoom = lens?.Zoom.X,
            freeze = state?.SuperPause.RemainingFrames,
            fighters = state?.Fighters.Select(f => new
            {
                x = f.PositionX.ToDouble(), y = f.PositionY.ToDouble(),
                action = f.LogicState.ToString(), jump = f.JumpKind.ToString(), move = f.MoveId,
                hp = f.Health, power = f.Power
            }).ToArray()
        };
        if (_lighting)
        {
            var view = _background!;
            var camera = view.GetCamera3D();
            var env = camera.Environment;
            _views.Add(new
            {
                name, lensY = lens!.Position.Y, camera = camera.Transform.ToString(), camera.Fov,
                size = new[] { view.Size.X, view.Size.Y }, msaa = view.Msaa3D.ToString(),
                tone = env.TonemapMode.ToString(), env.TonemapExposure, env.FogEnabled,
                ambient = env.AmbientLightColor.ToString(), env.AmbientLightEnergy,
                lights = view.FindChildren("*", "Light3D", true, false).Count,
                waterSeconds = _road?.GetShaderParameter("probe_seconds").AsSingle()
            });
        }
        _shots.Add(item);
        _pending.Add(name);
        GD.Print("[Stage3D] " + JsonSerializer.Serialize(item));
    }

    private void Capture()
    {
        if (_pending.Count == 0) return;
        try
        {
            void Save(Viewport viewport, string name)
            {
                using Image image = viewport.GetTexture().GetImage();
                Require(image.SavePng(Path.Combine(_output, name + ".png")) == Error.Ok, "PNG " + name);
            }
            foreach (string name in _pending)
            {
                Save(GetViewport(), name);
                if ((_lighting || name == "center") && _background != null) Save(_background, name + "-background");
            }
        }
        catch (Exception e) { Fail(e); }
        finally { _pending.Clear(); }
    }

    private void Complete()
    {
        var required = new List<string> { "selection", "center" };
        if (_lighting)
        {
            required = ["center", "apex", "left-wall", "right-wall"];
            File.WriteAllText(Path.Combine(_output, "views.json"), JsonSerializer.Serialize(_views));
        }
        else if (!_smoke)
        {
            if (_training) required.AddRange(["training-boxes", "training-hit"]);
            else
            {
                required.AddRange(["run", "apex", "cross-right", "cross-left", "hyper-hop", "spread",
                    "left-wall", "right-wall", "super-pause", "ko-1", "next-round", "ko-2", "results"]);
                if (_knockouts != 2) throw new InvalidOperationException($"Observed {_knockouts} knockouts");
            }
        }
        if (!_lighting && _expect3D && !_training) required.AddRange(["zoom-out", "zoom-in"]);
        string[] missing = required.Except(_seen).ToArray();
        Require(missing.Length == 0, "Missing " + string.Join(", ", missing));
        Require(_inputDiffs.Count == 0, "Different effective input: " + string.Join(", ", _inputDiffs.Take(5)));
        Require(_maxProjectionError < 1f, $"Projection error {_maxProjectionError}px");
        _finish = 1;
        WriteReport(null);
    }

    private void Fail(Exception e)
    {
        _finish = 1;
        _exit = 1;
        GD.PrintErr("[Stage3D] " + e);
        WriteReport(e.Message);
    }

    private void WriteReport(string? failure)
    {
        var size = DisplayServer.WindowGetSize();
        var report = new
        {
            inputDiffs = _inputDiffs, stage = _stage, expect3D = _expect3D, mode = _training ? "training" : "pvp",
            smoke = _smoke, window = new[] { size.X, size.Y }, failure,
            inputSource = _buffered ? "round-buffer" : "key-events",
            replaySteps = _replayed, replaySha256 = Convert.ToHexString(_hash.GetCurrentHash()),
            maxProjectionErrorLogicalPixels = _maxProjectionError, superPauseFrames = _freeze,
            superJumpMaxY = _maxHeight, maxSeparation = _maxSeparation, knockouts = _knockouts, shots = _shots
        };
        File.WriteAllText(Path.Combine(_output, "report.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"[Stage3D] {failure ?? "PASS"} replay={report.replaySteps} sha256={report.replaySha256}");
    }
}
