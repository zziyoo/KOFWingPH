using System.Globalization;
using Godot;

namespace NewKOF.Game;

/// <summary>
/// Development screenshot driver for the shell. Render-frame based (never logic frames).
/// Enabled only with --ui-shot-dir; has zero effect in normal launches.
/// </summary>
public sealed partial class UiCapture : Node
{
    private readonly record struct KeyStep(int Frame, bool Down, Key Key);
    private readonly record struct PadStep(int Frame, bool Down, JoyButton Button, int Device);
    private readonly record struct AxisStep(int Frame, JoyAxis Axis, float Value, int Device);
    private readonly record struct LogicStep(int LogicFrame, bool Down, Key Key);
    private readonly record struct LogicPadStep(int LogicFrame, bool Down, JoyButton Button, int Device);
    private readonly List<(int Frame, MouseButton Button, Vector2 Point)> _mouse = new();
    private readonly List<KeyStep> _keys = new();
    private readonly List<PadStep> _pads = new();
    private readonly List<AxisStep> _axes = new();
    private readonly List<(int Frame, int Width, int Height)> _windowSizes = new();
    private readonly List<LogicStep> _logicKeys = new();
    private readonly List<LogicPadStep> _logicPads = new();
    private readonly HashSet<int> _logicFired = new();
    private int _logicEpochLast = -1;
    private readonly List<int> _logicShots = new();
    private readonly HashSet<int> _logicShotDone = new();
    private readonly HashSet<int> _shots = new();
    private readonly List<(int Frame, Image Image)> _captured = new();
    private string? _directory;
    private bool _logLogic;
    private string? _autoStart;
    private bool _autoMode2;
    private bool _autoP2Default;
    private int _autoRb2Seat = -1;
    private bool _autoModeSelected;
    private string? _autoStage;
    private int _autoTrainingDowns;
    private int _autoTeamConfirm;
    private int _trainingCycles;
    private bool _trainingResetTest;
    private bool _maxResetTest;
    private bool _maxSuperTest;
    private bool _maxSuperHigh;
    private bool _maxSuperBuster;
    private int _maxSuperStartLogic = -1;
    private int _maxSuperResumeLogic = -1;
    private string? _e5Case;
    private int _maxSuperShot;
    private readonly List<string> _maxSuperShots = new();
    private string? _navTarget;
    private string _cycleExit = "menu";
    private int _navPhase;
    private int _navTimer;
    private int _navStep;
    private bool _navMenuInit;
    private bool _autoStartConsumed;
    private int _cycleIndex;
    private int _cyclePhase;
    private int _cycleTimer;
    private int _cycleEntryLogic = -1;
    private int _cycleFailures;
    private bool _cycleRoster;
    private readonly List<Key> _autoUps = new();
    private readonly List<(int Device, JoyButton Button)> _autoPadUps = new();
    private int _frame;
    private int _quitFrame = -1;
    private ulong? _shutdownAt;

    public override void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg == "--ui-mode2")
                _autoMode2 = true;
            else if (arg is "--ui-rb2-p1" or "--ui-rb2-p2")
                _autoRb2Seat = arg.EndsWith("1", StringComparison.Ordinal) ? 0 : 1;
            else if (arg == "--ui-p2-default")
                _autoP2Default = true;
            else if (arg.StartsWith("--ui-shot-dir="))
                _directory = arg["--ui-shot-dir=".Length..];
            else if (arg.StartsWith("--ui-shot-frames="))
            {
                foreach (string part in arg["--ui-shot-frames=".Length..].Split(','))
                    if (int.TryParse(part, out int frame))
                        _shots.Add(frame);
            }
            else if (arg.StartsWith("--ui-quit-frame=") && int.TryParse(arg["--ui-quit-frame=".Length..], out int quit))
                _quitFrame = quit;
            else if (arg == "--ui-logic")
                _logLogic = true;
            else if (arg.StartsWith("--ui-auto-start="))
                _autoStart = arg["--ui-auto-start=".Length..];
            else if (arg.StartsWith("--ui-flow-scenario="))
                _flowScenario = arg["--ui-flow-scenario=".Length..];
            else if (arg.StartsWith("--ui-window-size="))
            {
                string[] parts = arg["--ui-window-size=".Length..].Split(':');
                if (parts.Length == 3 && int.TryParse(parts[0], out int frame) && frame > 0 &&
                    int.TryParse(parts[1], out int width) && width is >= 640 and <= 3840 &&
                    int.TryParse(parts[2], out int height) && height is >= 360 and <= 2160)
                    _windowSizes.Add((frame, width, height));
            }
            else if (arg.StartsWith("--ui-training-cycles=") &&
                int.TryParse(arg["--ui-training-cycles=".Length..], out int cycles))
                _trainingCycles = Math.Max(0, cycles);
            else if (arg == "--ui-cycle-roster")
                _cycleRoster = true;
            else if (arg == "--ui-training-reset")
                _trainingResetTest = true;
            else if (arg == "--ui-max-reset")
                _maxResetTest = true;
            else if (arg == "--ui-max-super")
                _maxSuperTest = true;
            else if (arg == "--ui-max-high")
            {
                _maxSuperTest = true;
                _maxSuperHigh = true;
            }
            else if (arg == "--ui-max-buster")
            {
                _maxSuperTest = true;
                _maxSuperBuster = true;
            }
            else if (arg.StartsWith("--ui-e5="))
            {
                _e5Case = arg["--ui-e5=".Length..];
                if (_e5Case is "abc" or "abc-physical" or "abc-chord" or "abc-rolling" or "ab"
                    or "simple-a" or "simple-c" or "geyser-a" or "high-b" or "high-d" or "gaps"
                    or "buster-a" or "max-geyser" or "max-high" or "max-buster"
                    or "simple-a-held-back" or "wall-max-geyser" or "buster-whiff")
                    _maxSuperTest = true;
            }
            else if (arg.StartsWith("--ui-cycle-exit="))
                _cycleExit = arg["--ui-cycle-exit=".Length..];
            else if (arg.StartsWith("--ui-nav="))
                _navTarget = arg["--ui-nav=".Length..];
            else if (arg.StartsWith("--ui-auto-stage="))
                _autoStage = arg["--ui-auto-stage=".Length..];
            else if (arg.StartsWith("--ui-logic-key="))
            {
                string[] parts = arg["--ui-logic-key=".Length..].Split(':');
                if (parts.Length == 3 && int.TryParse(parts[0], out int logic) &&
                    Enum.TryParse(parts[2], ignoreCase: true, out Key key))
                    _logicKeys.Add(new LogicStep(logic, parts[1].Equals("down", StringComparison.OrdinalIgnoreCase), key));
            }
            else if (arg.StartsWith("--ui-logic-pad="))
            {
                string[] parts = arg["--ui-logic-pad=".Length..].Split(':');
                if (parts.Length >= 3 && int.TryParse(parts[0], out int logic) &&
                    Enum.TryParse(parts[2], ignoreCase: true, out JoyButton button))
                    _logicPads.Add(new LogicPadStep(logic,
                        parts[1].Equals("down", StringComparison.OrdinalIgnoreCase), button,
                        parts.Length > 3 && int.TryParse(parts[3], out int device) ? device : 0));
            }
            else if (arg.StartsWith("--ui-shot-logic="))
            {
                foreach (string part in arg["--ui-shot-logic=".Length..].Split(','))
                    if (int.TryParse(part, out int logic))
                        _logicShots.Add(logic);
                _logicShots.Sort();
            }
            else if (arg.StartsWith("--ui-mouse="))
            {
                var parts = arg["--ui-mouse=".Length..].Split(':');
                if (parts.Length == 4 && int.TryParse(parts[0], out int frame) &&
                    Enum.TryParse(parts[1], true, out MouseButton button) &&
                    int.TryParse(parts[2], out int x) && int.TryParse(parts[3], out int y))
                    _mouse.Add((frame, button, new Vector2(x, y)));
            }
            else if (arg.StartsWith("--ui-key="))
            {
                string[] parts = arg["--ui-key=".Length..].Split(':');
                if (parts.Length == 3 && int.TryParse(parts[0], out int frame) &&
                    Enum.TryParse(parts[2], ignoreCase: true, out Key key))
                    _keys.Add(new KeyStep(frame, parts[1].Equals("down", StringComparison.OrdinalIgnoreCase), key));
            }
            else if (arg.StartsWith("--ui-pad="))
            {
                string[] parts = arg["--ui-pad=".Length..].Split(':');
                if (parts.Length >= 3 && int.TryParse(parts[0], out int frame) &&
                    Enum.TryParse(parts[2], ignoreCase: true, out JoyButton button))
                    _pads.Add(new PadStep(frame, parts[1].Equals("down", StringComparison.OrdinalIgnoreCase),
                        button, parts.Length > 3 && int.TryParse(parts[3], out int device) ? device : 0));
            }
            else if (arg.StartsWith("--ui-axis="))
            {
                string[] parts = arg["--ui-axis=".Length..].Split(':');
                if (parts.Length >= 3 && int.TryParse(parts[0], out int frame) &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
                    Enum.TryParse(parts[2], ignoreCase: true, out JoyAxis axis))
                    _axes.Add(new AxisStep(frame, axis, value,
                        parts.Length > 3 && int.TryParse(parts[3], out int device) ? device : 0));
            }
        }
        if (_trainingCycles > 0)
            GD.Print($"[MvpCycle] cycles={_trainingCycles}");
        if (_navTarget is not null)
            _autoStart = null;
        if (_directory is null && _keys.Count == 0 && _pads.Count == 0 && _axes.Count == 0 &&
            _logicKeys.Count == 0 && _logicPads.Count == 0 && _quitFrame <= 0)
        {
            SetProcess(false);
            return;
        }
        if (_directory is not null)
        {
            System.IO.Directory.CreateDirectory(_directory);
            RenderingServer.FramePostDraw += OnFramePostDraw;
        }
    }

    public override void _ExitTree()
    {
        if (_directory is not null)
            RenderingServer.FramePostDraw -= OnFramePostDraw;
        foreach (var capture in _captured)
            capture.Image.Dispose();
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_shutdownAt is { } started)
        {
            // --fixed-fps can finish 30 renders before the real-time audio mixer
            // releases the stopped MP3 playback. Drain both clocks on test exit.
            if (_frame >= _quitFrame && Time.GetTicksMsec() - started >= 300)
                GetTree().Quit();
            return;
        }
        foreach (var size in _windowSizes)
        {
            if (size.Frame != _frame || DisplayServer.GetName() == "headless") continue;
            DisplayServer.WindowSetSize(new Vector2I(size.Width, size.Height));
            GD.Print($"[WindowAudit] render={_frame} window={DisplayServer.WindowGetSize()}");
        }
        GameRoot? game = GetParent() as GameRoot;
        if (game is not null && _frame % 30 == 0 &&
            OS.GetCmdlineUserArgs().Contains("--ui-flow-audit"))
            game.PrintFlowAudit(_frame);
        if (game is not null)
        {
            int debugLogic = game.DebugLogicFrame;
            if (debugLogic >= 0 && debugLogic < _logicEpochLast)
                _logicFired.Clear(); // logic-key schedules re-arm per battle/reset
            _logicEpochLast = debugLogic;
        }
        if (_logLogic && game is not null)
            GD.Print($"[UiFrame] render={_frame} logic={game.DebugLogicFrame}");
        if (_autoUps.Count > 0)
        {
            foreach (Key key in _autoUps)
                SendKey(key, false);
            _autoUps.Clear();
        }
        if (_autoPadUps.Count > 0)
        {
            foreach ((int device, JoyButton button) in _autoPadUps)
                SendPad(device, button, false);
            _autoPadUps.Clear();
        }
        if (_autoStart is not null && !_autoStartConsumed && game is not null &&
            game.ShellScreen != "Battle" && _frame % 18 == 0)
        {
            switch (game.ShellScreen)
            {
                case "MainMenu" when _autoTrainingDowns < game.MainMenuIndex(_autoStart switch
                {
                    "training" => "menu.practice", "team" => "menu.team", "cpu" => "menu.cpu", _ => "menu.pvp",
                }):
                    SendP1Tap(FightAction.Down);
                    _autoTrainingDowns++;
                    break;
                case "StageSelect" when _autoStage is not null && game.ShellStageId != _autoStage:
                    SendP1Tap(FightAction.Left);
                    break;
                case "TeamSelect" when _autoStart == "team" && _autoTeamConfirm < 2:
                    {
                        int seat = _autoTeamConfirm;
                        Key key = InputBindings.Current.Keys(seat, FightAction.LightPunch)[0];
                        SendKey(key, true);
                        _autoUps.Add(key);
                        _autoTeamConfirm++;
                        break;
                    }
                case "CharacterSelect":
                    // Exercise the same visible roster toggle when a legacy-only acceptance
                    // fixture is being tested with both resource catalogs present.
                    if(game.SourceRosterActive&&OS.GetCmdlineUserArgs().Contains("--ui-auto-original-roster"))
                    {
                        SendKey(Key.Tab,true);_autoUps.Add(Key.Tab);break;
                    }
                    if ((_autoMode2 || _autoP2Default || _autoRb2Seat >= 0) && !_autoModeSelected)
                    {
                        if (_autoMode2) SendP1Tap(FightAction.Right);
                        if (_autoRb2Seat == 0) SendP1Tap(FightAction.Left);
                        if (_autoP2Default || _autoRb2Seat == 1)
                        {
                            Key key = InputBindings.Current.Keys(1, _autoP2Default ? FightAction.Left : FightAction.Right)[0];
                            SendKey(key, true);
                            _autoUps.Add(key);
                        }
                        _autoModeSelected = true;
                        break;
                    }
                    for (int seat = 0; seat < 2; seat++)
                    {
                        if (InputBindings.Current.Device(seat) == PlayerDevice.Gamepad &&
                            InputBindings.Current.PadIndex(seat) is int pad and >= 0)
                        {
                            SendPad(pad, JoyButton.A, true);
                            _autoPadUps.Add((pad, JoyButton.A));
                        }
                        else
                        {
                            Key key = InputBindings.Current.Keys(seat, FightAction.LightPunch)[0];
                            SendKey(key, true);
                            _autoUps.Add(key);
                        }
                    }
                    SendKey(Key.Enter, true);
                    _autoUps.Add(Key.Enter);
                    break;
                default:
                    SendKey(Key.Enter, true);
                    _autoUps.Add(Key.Enter);
                    break;
            }
        }
        if (game is not null && _logicPads.Count > 0)
        {
            int logic = game.DebugLogicFrame;
            var padDown = new HashSet<JoyButton>();
            for (int i = 0; i < _logicPads.Count; i++)
            {
                LogicPadStep step = _logicPads[i];
                if (logic < 0 || step.LogicFrame > logic || _logicFired.Contains(100000 + i))
                    continue;
                if (!step.Down && padDown.Contains(step.Button))
                    continue; // hold at least one logic frame even when catch-up batches down+up
                _logicFired.Add(100000 + i);
                if (step.Down)
                    padDown.Add(step.Button);
                using var pad = new InputEventJoypadButton
                {
                    Device = step.Device,
                    ButtonIndex = step.Button,
                    Pressed = step.Down,
                };
                Input.ParseInputEvent(pad);
                GD.Print($"[UiCapture] logic={logic} target={step.LogicFrame} pad={step.Button} " +
                    $"dev={step.Device} {(step.Down ? "down" : "up")}");
            }
        }
        if (game is not null && _logicKeys.Count > 0)
        {
            int logic = game.DebugLogicFrame;
            var keyTouched = new HashSet<Key>();
            for (int i = 0; i < _logicKeys.Count; i++)
            {
                LogicStep step = _logicKeys[i];
                if (logic < 0 || step.LogicFrame > logic || _logicFired.Contains(i))
                    continue;
                // Catch-up may make several transitions for one key due at once (down/up/down).
                // Deliver at most one transition per key per logic frame so double-tap edges survive.
                if (keyTouched.Contains(step.Key))
                    continue;
                _logicFired.Add(i);
                keyTouched.Add(step.Key);
                using var key = new InputEventKey
                {
                    Keycode = step.Key,
                    PhysicalKeycode = step.Key,
                    Pressed = step.Down,
                };
                Input.ParseInputEvent(key);
                GD.Print($"[UiCapture] logic={logic} target={step.LogicFrame} key={step.Key} " +
                    $"{(step.Down ? "down" : "up")}");
            }
        }
        foreach (var click in _mouse)
        {
            if (click.Frame != _frame) continue;
            // Feed logical canvas coordinates through the viewport and normal GUI hit testing.
            using var motion = new InputEventMouseMotion { Position = click.Point, GlobalPosition = click.Point };
            GetViewport().PushInput(motion, true);
            foreach (bool pressed in new[] { true, false })
            {
                using var button = new InputEventMouseButton { ButtonIndex = click.Button, Pressed = pressed,
                    Position = click.Point, GlobalPosition = click.Point, Factor = 1 };
                GetViewport().PushInput(button, true);
            }
        }
        foreach (KeyStep step in _keys)
        {
            if (step.Frame != _frame)
                continue;
            using var key = new InputEventKey
            {
                Keycode = step.Key,
                PhysicalKeycode = step.Key,
                Pressed = step.Down,
            };
            Input.ParseInputEvent(key);
            GD.Print($"[UiCapture] frame={_frame} key={step.Key} {(step.Down ? "down" : "up")}");
        }
        foreach (PadStep step in _pads)
        {
            if (step.Frame != _frame)
                continue;
            using var pad = new InputEventJoypadButton
            {
                Device = step.Device,
                ButtonIndex = step.Button,
                Pressed = step.Down,
            };
            Input.ParseInputEvent(pad);
            GD.Print($"[UiCapture] frame={_frame} pad={step.Button} dev={step.Device} " +
                $"{(step.Down ? "down" : "up")}");
        }
        foreach (AxisStep step in _axes)
        {
            if (step.Frame != _frame)
                continue;
            using var axis = new InputEventJoypadMotion
            {
                Device = step.Device,
                Axis = step.Axis,
                AxisValue = step.Value,
            };
            Input.ParseInputEvent(axis);
            GD.Print($"[UiCapture] frame={_frame} axis={step.Axis} dev={step.Device} value={step.Value}");
        }
        if (_flowScenario is not null && game is not null)
            DriveFlow(game);
        else if (_navTarget is not null && game is not null)
            DriveNav(game);
        else if (_trainingResetTest && game is not null)
            DriveTrainingReset(game);
        else if (_maxResetTest && game is not null)
            DriveMaxModeReset(game);
        else if (_e5Case == "walls" && game is not null)
            DriveE5Walls(game);
        else if (_e5Case == "matrix" && game is not null)
            DriveE5Matrix(game);
        else if (_e5Case == "lowhop" && game is not null)
            DriveE5LowHop(game);
        else if (_maxSuperTest && game is not null)
            DriveMaxSuper(game);
        else if (_trainingCycles > 0 && game is not null)
            DriveTrainingCycle(game);
        if (_quitFrame > 0 && _frame >= _quitFrame)
        {
            game?.PrepareQuit();
            _shutdownAt = Time.GetTicksMsec();
            _quitFrame = _frame + 30;
        }
    }

    /// <summary>E0 界面验收导航：主菜单 → 设置 → 目标界面，并执行固定方向序列。</summary>
    private void DriveNav(GameRoot game)
    {
        _navTimer++;
        string screen = game.ShellScreen;
        bool isBinds = _navTarget is "keyconfig" or "padconfig";
        bool isSelect = _navTarget is "training" or "pvp" or "pause";
        string target = _navTarget switch
        {
            "keyconfig" => "KeyConfig",
            "padconfig" => "PadConfig",
            "inputtest" => "InputTest",
            _ => "CharacterSelect",
        };

        if (_navPhase == 0)
        {
            if (screen == "Title")
            {
                if (_navTimer % 30 == 10)
                    SendTap(Key.Enter);
                return;
            }
            if (screen == "MainMenu")
            {
                if (!_navMenuInit)
                {
                    _navMenuInit = true;
                    _navTimer = 0;
                }
                int downs = game.MainMenuIndex(_navTarget switch
                {
                    "training" or "pause" => "menu.practice", "pvp" => "menu.pvp", _ => "menu.settings"
                });
                for (int i = 0; i < downs; i++)
                    if (_navTimer == 8 + i * 8)
                        SendP1Tap(FightAction.Down);
                if (_navTimer == 8 + downs * 8 + 10)
                    SendTap(Key.Enter);
            }
            else if (screen is "Settings" or "CharacterSelect")
            {
                _navPhase = 1;
                _navTimer = 0;
            }
            return;
        }

        if (_navPhase == 1)
        {
            if (isSelect)
            {
                _navPhase = 2;
                _navTimer = 0;
                return;
            }
            if (screen == target)
            {
                _navPhase = 2;
                _navTimer = 0;
                GD.Print($"[MvpNav] reached {target}");
                return;
            }
            if (screen != "Settings")
                return;
            int count = _navTarget == "keyconfig" ? 11 : _navTarget == "padconfig" ? 12 : 13;
            for (int i = 0; i < count; i++)
                if (_navTimer == 8 + i * 8)
                    SendP1Tap(FightAction.Down);
            if (_navTimer == 8 + count * 8 + 10)
                SendTap(Key.Enter);
            return;
        }

        if (_navPhase == 4)
        {
            if (_navStep == 0 && _navTimer == 10)
                SendTap(Key.Enter);
            if (_navStep == 0 && screen == "Battle" && game.DebugLogicFrame >= 40)
            {
                SendTap(Key.Escape);
                _navStep = 2;
                _navTimer = 0;
            }
            else if (_navStep == 2 && _navTimer >= 20)
            {
                Capture("10-pause-zh");
                GD.Print($"[MvpPauseAudit] screen={screen} logic={game.DebugLogicFrame} done=True");
                _navPhase = 5;
            }
            return;
        }
        if (_navPhase >= 3)
            return;
        if (isSelect && screen == "StageSelect")
        {
            if (_navTarget == "pause")
            {
                _navPhase = 4;
                _navStep = 0;
                _navTimer = 0;
                return;
            }
            // 最后一次确认后自动进入选图：中间没有额外 Enter。
            Capture("09-auto-stage-select");
            GD.Print($"[MvpSelectAuto] target={_navTarget} screen={screen} pass=True");
            _navPhase = 3;
            return;
        }
        if (screen != target)
            return;

        if (isBinds)
        {
            MenuCommand[] actions =
            {
                MenuCommand.Down, MenuCommand.Down, MenuCommand.Down, MenuCommand.Down,
                MenuCommand.Down, MenuCommand.Down, MenuCommand.Down, MenuCommand.Down,
                MenuCommand.Down, MenuCommand.Right, MenuCommand.Down, MenuCommand.Down,
                MenuCommand.Down, MenuCommand.Down, MenuCommand.Right,
            };
            string[] names =
            {
                "01-p1-cd", "02-p2-cd", "03-menu-confirm", "04-menu-back",
                "05-menu-pause", "06-button-reset", "07-button-back",
            };
            int due = 12 + _navStep * 10;
            if (_navStep < actions.Length && _navTimer == due)
            {
                if (actions[_navStep] == MenuCommand.Right)
                    SendP1Tap(FightAction.Right);
                else
                    SendP1Tap(FightAction.Down);
            }
            int shotIndex = _navStep - 8;
            if (shotIndex >= 0 && shotIndex < names.Length && _navTimer == due + 4)
                Capture(names[shotIndex]);
            if (_navStep < actions.Length && _navTimer == due + 7)
                _navStep++;
            if (_navStep >= actions.Length && _navTimer == due + 14)
            {
                bool pass = game.DebugBindIndex == 24;
                GD.Print($"[MvpBindNav] target={_navTarget} final={game.DebugBindIndex} " +
                    $"expected=24 pass={pass}");
                _navPhase = 3;
            }
            return;
        }

        if (_navTarget == "inputtest")
        {
            Key[][] sequence =
            {
                InputBindings.Current.Keys(0, FightAction.LightPunch).ToArray(),
                InputBindings.Current.Keys(0, FightAction.LightKick).ToArray(),
                InputBindings.Current.Keys(0, FightAction.HeavyPunch).ToArray(),
                InputBindings.Current.Keys(0, FightAction.HeavyKick).ToArray(),
                InputBindings.Current.Keys(0, FightAction.Avoid).ToArray(),
                InputBindings.Current.Keys(0, FightAction.Blowback).ToArray(),
                InputBindings.Current.Keys(1, FightAction.LightPunch).ToArray(),
                InputBindings.Current.Keys(1, FightAction.LightKick).ToArray(),
                InputBindings.Current.Keys(1, FightAction.HeavyPunch).ToArray(),
                InputBindings.Current.Keys(1, FightAction.HeavyKick).ToArray(),
                InputBindings.Current.Keys(1, FightAction.Avoid).ToArray(),
                InputBindings.Current.Keys(1, FightAction.Blowback).ToArray(),
            };
            int due = 12 + _navStep * 10;
            if (_navStep < sequence.Length && _navTimer == due && sequence[_navStep].Length > 0)
                SendTap(sequence[_navStep][0]);
            if (_navStep < sequence.Length && _navTimer == due + 7)
                _navStep++;
            if (_navStep >= sequence.Length && _navTimer == due + 20)
            {
                bool pass = screen == "InputTest";
                Capture("08-inputtest-still-open");
                GD.Print($"[MvpInputTest] screen={screen} pass={pass}");
                _navPhase = 3;
            }
            return;
        }

        // 选人：P1（练习）或 P1+P2（对战）各自确认后应自动进入选图。
        if (_navTimer == 8)
            Capture("00-character-select");
        int seat = _navStep switch { 0 => 0, 1 => 1, _ => -1 };
        int stepDue = 15 + _navStep * 20;
        if (seat >= 0 && _navTimer == stepDue)
        {
            Key key = InputBindings.Current.Keys(seat, FightAction.LightPunch)[0];
            SendTap(key);
        }
        if (_navStep < 2 && _navTimer == stepDue + 12)
            _navStep++;
        if (_navStep >= 2 && _navTimer >= stepDue + 40)
        {
            bool pass = screen == "StageSelect";
            Capture("09-auto-stage-select");
            GD.Print($"[MvpSelectAuto] target={_navTarget} screen={screen} pass={pass}");
            _navPhase = 3;
        }
    }

    private void Capture(string name)
    {
        if (_directory is null)
            return;
        Image image = GetViewport().GetTexture().GetImage();
        string path = System.IO.Path.Combine(_directory, name + ".png");
        Error result = image.SavePng(path);
        GD.Print($"[UiCapture] shot={name} result={result}");
        image.Dispose();
    }

    /// <summary>
    /// E0-10 验收驱动：练习中打开暂停 → “重置状态”，随后检查逻辑帧立即恢复推进
    /// （重置不得重播开场/READY 而再次暂停）。
    /// </summary>
    private void DriveTrainingReset(GameRoot game)
    {
        _cycleTimer++;
        string screen = game.ShellScreen;
        switch (_cyclePhase)
        {
            case 0:
                if (screen == "Battle" && game.DebugLogicFrame >= 40)
                {
                    SendTap(Key.Escape);
                    _cyclePhase = 1;
                    _cycleTimer = 0;
                }
                break;
            case 1:
                if (_cycleTimer is 6 or 12)
                    SendP1Tap(FightAction.Down);
                else if (_cycleTimer == 24)
                    SendTap(Key.Enter);
                if (_cycleTimer == 50)
                {
                    _cycleEntryLogic = game.DebugLogicFrame;
                    _cyclePhase = 2;
                    _cycleTimer = 0;
                }
                break;
            case 2:
                if (game.DebugLogicFrame >= _cycleEntryLogic + 40 || _cycleTimer >= 400)
                {
                    bool running = game.DebugLogicFrame >= _cycleEntryLogic + 40;
                    GD.Print($"[MvpReset] logicAfterConfirm={_cycleEntryLogic} " +
                        $"now={game.DebugLogicFrame} running={running}");
                    if (!running)
                        _cycleFailures++;
                    _cyclePhase = 3;
                }
                break;
            case 3:
                GD.Print($"[MvpReset] done failures={_cycleFailures}");
                _cyclePhase = 4;
                break;
        }
    }

    /// <summary>
    /// E1 验收驱动：练习中发动 MAX，暂停 → 重置状态，确认新会话的 MAX 计时归零。
    /// 计时/能量由 BattleScene 的 [MaxModeAudit] 记录；本驱动只负责真实输入与截图。
    /// </summary>
    private void DriveMaxModeReset(GameRoot game)
    {
        _cycleTimer++;
        string screen = game.ShellScreen;
        switch (_cyclePhase)
        {
            case 0:
                if (screen == "Battle" && game.DebugLogicFrame >= 60)
                {
                    _cycleEntryLogic = game.DebugLogicFrame;
                    foreach (FightAction action in new[]
                        { FightAction.LightPunch, FightAction.LightKick, FightAction.HeavyPunch })
                        foreach (Key key in InputBindings.Current.Keys(0, action))
                        {
                            SendTap(key);
                            break;
                        }
                    _cyclePhase = 1;
                    _cycleTimer = 0;
                }
                break;
            case 1:
                if (game.DebugLogicFrame >= _cycleEntryLogic + 30)
                {
                    SendTap(Key.Escape);
                    _cyclePhase = 2;
                    _cycleTimer = 0;
                }
                break;
            case 2:
                if (_cycleTimer is 6 or 12)
                    SendP1Tap(FightAction.Down);
                else if (_cycleTimer == 24)
                    SendTap(Key.Enter);
                if (_cycleTimer >= 70)
                {
                    Capture("11-max-reset-after");
                    GD.Print($"[MvpMaxReset] entry={_cycleEntryLogic} now={game.DebugLogicFrame} done=True");
                    _cyclePhase = 3;
                }
                break;
        }
    }

    /// <summary>↓↘→↓↘→ + 拳（3250）或脚（3150）；方向逐帧相邻，返回 true 表示输入完成。</summary>
    private bool DriveDoubleQuarterCircle(GameRoot game, bool buster)
    {
        if (_cycleTimer == 6)
        {
            ReleaseHeld();
            HoldTap(FightAction.Down);
        }
        else if (_cycleTimer == 10)
        {
            ReleaseHeld();
            HoldTap(FightAction.Down);
            HoldTap(FightAction.Right);
        }
        else if (_cycleTimer == 14)
        {
            ReleaseHeld();
            HoldTap(FightAction.Right);
        }
        else if (_cycleTimer == 18)
        {
            ReleaseHeld();
            HoldTap(FightAction.Down);
        }
        else if (_cycleTimer == 22)
        {
            ReleaseHeld();
            HoldTap(FightAction.Down);
            HoldTap(FightAction.Right);
        }
        else if (_cycleTimer == 26)
        {
            ReleaseHeld();
            HoldTap(FightAction.Right);
            if (buster)
            {
                HoldTap(FightAction.LightPunch);
                HoldTap(FightAction.HeavyPunch);
            }
            else
            {
                HoldTap(FightAction.LightKick);
                HoldTap(FightAction.HeavyKick);
            }
        }
        else if (_cycleTimer == 30)
        {
            ReleaseHeld();
            _maxSuperStartLogic = game.DebugLogicFrame;
            GD.Print($"[MvpMaxSuper] {(buster ? "buster" : "high")} input logic={game.DebugLogicFrame}");
        }
        return _cycleTimer >= 36;
    }

    /// <summary>E5 正式玩家输入：ABC 快捷键、246 单键、236236 单键与 Neutral 间隔容错。</summary>
    private bool DriveE5Input(GameRoot game)
    {
        if (_cycleTimer == 6)
            ReleaseHeld();
        switch (_e5Case)
        {
            case "abc":
                if (_cycleTimer == 8)
                {
                    Key key = InputBindings.Current.Keys(0, FightAction.MaxActivate).Count > 0
                        ? InputBindings.Current.Keys(0, FightAction.MaxActivate)[0] : Key.H;
                    SendKey(key, true);
                    _heldKeys.Add(key);
                    GD.Print($"[MvpE5] abc shortcut key={key}");
                }
                if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] abc input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "abc-physical":
                if (_cycleTimer == 8)
                {
                    foreach (FightAction action in new[]
                        { FightAction.LightPunch, FightAction.LightKick, FightAction.HeavyPunch })
                        HoldTap(action);
                    GD.Print("[MvpE5] abc physical chord");
                }
                if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] abc-physical input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "ab":
                if (_cycleTimer == 8)
                {
                    HoldTap(FightAction.Avoid);
                    GD.Print($"[MvpE5] ab shortcut logic={game.DebugLogicFrame}");
                }
                if (_cycleTimer == 14)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    return true;
                }
                break;
            case "abc-chord":
                // 物理三键跨帧：先按住 A+B（AB 组合等待 1 帧），下一帧 C 加入。
                if (_cycleTimer == 8)
                {
                    HoldTap(FightAction.LightPunch);
                    HoldTap(FightAction.LightKick);
                    GD.Print("[MvpE5] abc-chord A+B");
                }
                if (_cycleTimer == 10)
                {
                    HoldTap(FightAction.HeavyPunch);
                    GD.Print("[MvpE5] abc-chord +C");
                }
                if (_cycleTimer == 12)
                {
                    // 三键保持到 combo 识别后再释放，避免同一逻辑帧内按下又松开
                    // 把 A+B 压成只剩 C 的边沿（真实玩家不会在 16ms 内松手）。
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] abc-chord input logic={game.DebugLogicFrame}");
                }
                if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    return true;
                }
                break;
            case "abc-rolling":
                // 模拟无法同时保持三键的键盘：A、B 后松开 A，再按 C；依靠滚动边沿完成 ABC。
                if (_cycleTimer == 8)
                {
                    HoldTap(FightAction.LightPunch);
                    GD.Print("[MvpE5] abc-rolling A");
                }
                if (_cycleTimer == 10)
                {
                    HoldTap(FightAction.LightKick);
                    GD.Print("[MvpE5] abc-rolling +B");
                }
                if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.LightKick);
                    GD.Print("[MvpE5] abc-rolling -A");
                }
                if (_cycleTimer == 14)
                {
                    HoldTap(FightAction.HeavyPunch);
                    GD.Print("[MvpE5] abc-rolling +C");
                }
                if (_cycleTimer == 18)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] abc-rolling input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "geyser-a":
                // R9：236236+A → 普通 Buster Wolf（3200）；Power Geyser 改用 246+A（simple-a）。
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 16)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 24)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 28)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightPunch);
                }
                if (_cycleTimer == 32)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] geyser-a input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "simple-a-held-back":
                // 246 收尾时保持 ← 不松，验证 ←+→ 仍能识别 →。
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Left);
                }
                else if (_cycleTimer == 16)
                {
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightPunch);
                }
                if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] {_e5Case} input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "wall-max-geyser":
                // 先向右走到板边，再输入 246+AC；验证角落喷泉不再生成到墙外。
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 160)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 164)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Left);
                }
                else if (_cycleTimer == 168)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightPunch);
                    HoldTap(FightAction.HeavyPunch);
                }
                if (_cycleTimer == 172)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] {_e5Case} input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "buster-whiff":
                // 先向后拉开距离，再输入 236236+A；验证挥空不切爆炸姿态/语音。
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Left);
                }
                else if (_cycleTimer == 100)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 104)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 108)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 112)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 116)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 120)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightPunch);
                }
                if (_cycleTimer == 124)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] {_e5Case} input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "simple-a":
            case "simple-c":                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Left);
                }
                else if (_cycleTimer == 16)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(_e5Case == "simple-a" ? FightAction.LightPunch : FightAction.HeavyPunch);
                }
                if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] {_e5Case} input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "buster-a":
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 16)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 24)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 28)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightPunch);
                }
                if (_cycleTimer == 32)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] buster-a input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "max-geyser":
                // 246+AC：MAX Power Geyser（3000 气，非 MAX 也可作为 SDM 入口）。
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Left);
                }
                else if (_cycleTimer == 16)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightPunch);
                    HoldTap(FightAction.HeavyPunch);
                }
                if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] max-geyser input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "max-high":
                // 236236+BD：MAX High Angle Geyser。
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 16)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 24)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 28)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightKick);
                    HoldTap(FightAction.HeavyKick);
                }
                if (_cycleTimer == 32)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] max-high input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "max-buster":
                // 236236+AC：MAX Buster Wolf。
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 16)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 24)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 28)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightPunch);
                    HoldTap(FightAction.HeavyPunch);
                }
                if (_cycleTimer == 32)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] max-buster input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "high-b":
            case "high-d":
                if (_cycleTimer == 8)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 12)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 16)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 20)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 24)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer == 28)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(_e5Case == "high-b" ? FightAction.LightKick : FightAction.HeavyKick);
                }
                if (_cycleTimer == 32)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] {_e5Case} input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
            case "gaps":
                if (_cycleTimer is 8 or 24)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer is 12 or 28)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                    HoldTap(FightAction.Right);
                }
                else if (_cycleTimer is 16 or 32)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                }
                if (_cycleTimer is 18 or 19 or 20 or 34 or 35 or 36)
                    ReleaseHeld();
                if (_cycleTimer == 38)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightKick);
                }
                if (_cycleTimer == 42)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpE5] gaps input logic={game.DebugLogicFrame}");
                    return true;
                }
                break;
        }
        return false;
    }

    /// <summary>
    /// E5 拳脚映射矩阵：U/I/J/K 在站立、蹲姿、空中的真实按键。
    /// 期望值由 --move-audit 日志核对（5A/5B/5C/5D、蹲姿 400/430/410/440、AirA..AirD）。
    /// </summary>
    private void DriveE5Matrix(GameRoot game)
    {
        if (game.ShellScreen != "Battle" || game.DebugLogicFrame < 90)
            return;
        if (_matrixLogic < 0)
        {
            _matrixLogic = game.DebugLogicFrame;
            _matrixStep = 0;
        }
        int step = _matrixStep;
        if (step >= 12)
            return;
        int offset = game.DebugLogicFrame - _matrixLogic;
        int slot = step % 4;
        FightAction attack = slot switch
        {
            0 => FightAction.LightPunch,
            1 => FightAction.LightKick,
            2 => FightAction.HeavyPunch,
            _ => FightAction.HeavyKick,
        };
        int phase = step / 4; // 0 站立 1 蹲姿 2 空中
        int baseFrame = step * 50;
        if (offset == baseFrame + 5)
        {
            ReleaseHeld();
            if (phase == 1)
                HoldTap(FightAction.Down);
            if (phase == 2)
                HoldTap(FightAction.Up);
        }
        else if (offset == baseFrame + 20)
        {
            SendP1Tap(attack);
            GD.Print($"[MvpE5Matrix] phase={phase} action={attack} logic={game.DebugLogicFrame}");
        }
        else if (offset == baseFrame + (phase == 2 ? 45 : 35))
        {
            GD.Print($"[MvpE5Matrix] phase={phase} action={attack} end logic={game.DebugLogicFrame}");
            _matrixStep++;
        }
    }

    /// <summary>E5 低空身位：小影跳正面撞向站立假人，记录位置与跳跃类型。</summary>
    private void DriveE5LowHop(GameRoot game)
    {
        if (game.ShellScreen != "Battle" || game.DebugLogicFrame < 90)
            return;
        if (_matrixLogic < 0)
        {
            _matrixLogic = game.DebugLogicFrame;
            _matrixStep = 0;
        }
        int offset = game.DebugLogicFrame - _matrixLogic;
        if (offset == 5)
        {
            ReleaseHeld();
            HoldTap(FightAction.Down);
        }
        else if (offset == 9)
        {
            ReleaseHeld();
            HoldTap(FightAction.Right);
        }
        else if (offset == 12)
        {
            ReleaseHeld();
            SendP1Tap(FightAction.Up);
            GD.Print($"[MvpE5LowHop] jump input logic={game.DebugLogicFrame}");
        }
        else if (offset is 20 or 30 or 40 or 55 or 70)
        {
            GD.Print($"[MvpE5LowHop] mark={offset}");
        }
    }

    private void DriveE5Walls(GameRoot game)
    {
        if (game.ShellScreen != "Battle" || game.DebugLogicFrame < 90) return;
        if (_matrixLogic < 0)
        {
            _matrixLogic = game.DebugLogicFrame;
            for (int seat = 0; seat < 2; seat++)
            {
                var key = InputBindings.Current.Keys(seat, seat == 0 ? FightAction.Left : FightAction.Right)[0];
                SendKey(key, true);
                _heldKeys.Add(key);
            }
        }
        if (_matrixStep == 0 && game.DebugLogicFrame >= _matrixLogic + 180)
        {
            Capture("r11-both-walls");
            ReleaseHeld();
            _matrixStep++;
        }
    }

    private int _matrixLogic = -1;
    private int _matrixStep;

    /// <summary>
    /// E4 验收驱动：训练模式 → 暂停 → 训练菜单“恢复能量”（双方 3000）→ 关闭菜单 →
    /// 真实输入 MAX Power Geyser（↓←→ + 轻拳 + 重拳），按逻辑帧差截图多弹与命中。
    /// </summary>
    private void DriveMaxSuper(GameRoot game)
    {
        _cycleTimer++;
        string screen = game.ShellScreen;
        switch (_cyclePhase)
        {
            case 0:
                // 等训练开场与 READY 结束（期间输入被锁），再打开暂停。
                if (screen == "Battle" && game.DebugLogicFrame >= 90)
                {
                    SendTap(Key.Escape);
                    _cyclePhase = 1;
                    _cycleTimer = 0;
                }
                break;
            case 1: // 暂停菜单第 2 项“训练菜单”
                if (_cycleTimer == 8)
                    SendP1Tap(FightAction.Down);
                else if (_cycleTimer == 18)
                    SendTap(Key.Enter);
                if (_cycleTimer >= 30)
                {
                    _cyclePhase = 2;
                    _cycleTimer = 0;
                }
                break;
            case 2: // 训练菜单第 7 项“恢复能量”，随后 Esc 关闭并恢复战斗
                for (int i = 0; i < 6; i++)
                    if (_cycleTimer == 6 + i * 6)
                        SendP1Tap(FightAction.Down);
                if (_cycleTimer == 48)
                    SendTap(Key.Enter);
                if (_cycleTimer == 62)
                {
                    _maxSuperResumeLogic = game.DebugLogicFrame;
                    SendTap(Key.Escape);
                }
                if (_cycleTimer >= 78 && _maxSuperResumeLogic >= 0 &&
                    game.DebugLogicFrame >= _maxSuperResumeLogic + 15)
                {
                    _cyclePhase = 3;
                    _cycleTimer = 0;
                }
                break;
            case 3: // E5 简化指令 / ABC 爆气 / Neutral 容错
                if (_e5Case is not null && DriveE5Input(game))
                {
                    _cyclePhase = 4;
                    _cycleTimer = 0;
                }
                else if (_e5Case is not null)
                {
                    break;
                }
                // ↓←→+轻拳+重拳（3050）或 ↓↘→↓↘→+拳/脚（3150/3250）
                // 识别器要求方向历史逐条相邻：同一渲染帧内松开上一方向并按下下一方向，
                // 避免中间插入 Neutral 条目（真实搓招也不会在方向间回中）。
                if (_maxSuperHigh || _maxSuperBuster)
                {
                    if (DriveDoubleQuarterCircle(game, _maxSuperBuster))
                    {
                        _cyclePhase = 4;
                        _cycleTimer = 0;
                    }
                    break;
                }
                if (_cycleTimer == 10)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Down);
                }
                else if (_cycleTimer == 14)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Left);
                }
                else if (_cycleTimer == 18)
                {
                    ReleaseHeld();
                    HoldTap(FightAction.Right);
                    HoldTap(FightAction.LightPunch);
                    HoldTap(FightAction.HeavyPunch);
                }
                else if (_cycleTimer == 22)
                {
                    ReleaseHeld();
                    _maxSuperStartLogic = game.DebugLogicFrame;
                    GD.Print($"[MvpMaxSuper] input logic={game.DebugLogicFrame}");
                }
                if (_cycleTimer >= 28)
                {
                    _cyclePhase = 4;
                    _cycleTimer = 0;
                }
                break;
            case 4: // 逻辑帧差截图：弹幕生成、命中、举升
                if (_maxSuperStartLogic < 0)
                    break;
                int delta = game.DebugLogicFrame - _maxSuperStartLogic;
                int[] marks = _e5Case is "abc" or "abc-physical" or "abc-chord" or "ab" ? new[] { 5, 10, 20, 40 }
                    : _e5Case is "simple-a" or "simple-c" or "max-geyser" ? new[] { 45, 70, 95, 130 }
                    : _e5Case is "geyser-a" ? new[] { 4, 12, 30, 60, 100 }
                    : _e5Case is "high-b" or "high-d" or "buster-a" or "gaps" or "max-high"
                        ? new[] { 40, 56, 90, 125, 150 }
                    : _e5Case is "max-buster" ? new[] { 40, 60, 80, 100, 130 }
                    : _maxSuperHigh ? new[] { 40, 56, 90, 125, 150 }
                    : _maxSuperBuster ? new[] { 40, 60, 80, 100, 130 }
                    : new[] { 45, 70, 95, 130 };
                string prefix = _e5Case is not null ? $"e5-{_e5Case}"
                    : _maxSuperHigh ? "e4-3150" : _maxSuperBuster ? "e4-3250" : "e4-3050";
                while (_maxSuperShot < marks.Length && delta >= marks[_maxSuperShot])
                {
                    Capture($"{prefix}-{marks[_maxSuperShot]:D3}");
                    _maxSuperShot++;
                }
                if (_maxSuperShot >= marks.Length)
                {
                    GD.Print($"[MvpMaxSuper] done start={_maxSuperStartLogic} now={game.DebugLogicFrame}");
                    _cyclePhase = 5;
                }
                break;
        }
    }

    /// <summary>
    /// E0-9 验收驱动：练习模式 → 暂停 → 主菜单 → 再次练习，连续 N 次。
    /// 每轮记录新会话逻辑帧的推进量；若被暂停残留卡住则计为失败。
    /// </summary>
    private void DriveTrainingCycle(GameRoot game)
    {
        if (_cycleIndex >= _trainingCycles && _cyclePhase != 6)
            return;
        _cycleTimer++;
        string screen = game.ShellScreen;
        switch (_cyclePhase)
        {
            case 0:
                if (screen == "Battle" && game.DebugLogicFrame >= 40)
                {
                    _autoStartConsumed = true;
                    GD.Print($"[MvpCycle] begin cycle={_cycleIndex + 1}");
                    SendTap(Key.Escape);
                    _cyclePhase = 1;
                    _cycleTimer = 0;
                }
                break;
            case 1: // 暂停菜单：直接主菜单 / 重新选人
                {
                    int downs = _cycleExit == "charselect" ? 3 : 5;
                    for (int i = 0; i < downs; i++)
                        if (_cycleTimer == 6 + i * 6)
                            SendP1Tap(FightAction.Down);
                    if (_cycleTimer == 6 + downs * 6 + 12)
                        SendTap(Key.Enter);
                    if (_cycleExit == "charselect" && screen == "CharacterSelect")
                    {
                        _cyclePhase = 3;
                        _cycleTimer = 0;
                    }
                    else if (screen == "MainMenu")
                    {
                        _cyclePhase = 2;
                        _cycleTimer = 0;
                    }
                    break;
                }
            case 2:
                int target = game.MainMenuIndex("menu.practice");
                if (_cycleTimer >= 4 && (_cycleTimer - 4) % 6 == 0 && (_cycleTimer - 4) / 6 < target)
                    SendP1Tap(FightAction.Down);
                else if (_cycleTimer == 10 + target * 6)
                    SendTap(Key.Enter);
                if (screen == "CharacterSelect")
                {
                    _cyclePhase = 3;
                    _cycleTimer = 0;
                }
                break;
            case 3: // 只按 P1 的拳脚：确认自己 → 自动切到假人 → 再确认
                if (_cycleRoster && _cycleTimer is 4 or 22)
                    SendP1Tap(FightAction.Right);
                if (_cycleTimer == 10 || _cycleTimer == 28)
                    SendP1Confirm();
                if (screen == "StageSelect")
                {
                    _cyclePhase = 4;
                    _cycleTimer = 0;
                }
                break;
            case 4: // 选图确认 → 进入新会话
                if (_cycleTimer == 8)
                    SendTap(Key.Enter);
                if (screen == "Battle")
                {
                    _cyclePhase = 5;
                    _cycleEntryLogic = -1;
                    _cycleTimer = 0;
                }
                break;
            case 5:
                if (screen != "Battle")
                    break;
                if (_cycleEntryLogic < 0)
                    _cycleEntryLogic = game.DebugLogicFrame;
                if (game.DebugLogicFrame >= _cycleEntryLogic + 50)
                {
                    bool running = game.DebugLogicFrame > _cycleEntryLogic + 20;
                    if (!running)
                        _cycleFailures++;
                    GD.Print($"[MvpCycle] cycle={_cycleIndex + 1} entry={_cycleEntryLogic} " +
                        $"now={game.DebugLogicFrame} running={running}");
                    _cycleIndex++;
                    _cycleEntryLogic = -1;
                    _cycleTimer = 0;
                    _cyclePhase = _cycleIndex >= _trainingCycles ? 6 : 0;
                }
                break;
            case 6:
                GD.Print($"[MvpCycle] done cycles={_cycleIndex} failures={_cycleFailures}");
                _cyclePhase = 7;
                break;
        }
    }

    private readonly List<Key> _heldKeys = new();

    private void HoldTap(FightAction action)
    {
        foreach (Key key in InputBindings.Current.Keys(0, action))
        {
            SendKey(key, true);
            _heldKeys.Add(key);
            GD.Print($"[MvpMaxSuper] hold {action} key={key}");
            return;
        }
    }

    private void ReleaseHeld()
    {
        foreach (Key key in _heldKeys)
            SendKey(key, false);
        _heldKeys.Clear();
    }

    private void SendP1Tap(FightAction action)
    {
        foreach (Key key in InputBindings.Current.Keys(0, action))
        {
            SendTap(key);
            return;
        }
    }

    private void SendP1Confirm()
    {
        Key key = InputBindings.Current.Keys(0, FightAction.LightPunch)[0];
        SendTap(key);
    }

    private void SendTap(Key key)
    {
        SendKey(key, true);
        _autoUps.Add(key);
    }

    private static void SendPad(int device, JoyButton button, bool down)
    {
        using var input = new InputEventJoypadButton
        {            Device = device,
            ButtonIndex = button,
            Pressed = down,
        };
        Input.ParseInputEvent(input);
    }

    private static void SendKey(Key key, bool down)
    {
        using var input = new InputEventKey
        {
            Keycode = key,
            PhysicalKeycode = key,
            Pressed = down,
        };
        Input.ParseInputEvent(input);
    }

    private void OnFramePostDraw()
    {
        if (_directory is null)
            return;
        int logic = (GetParent() as GameRoot)?.CurrentLogicFrame ?? -1;
        bool byLogic = false;
        for (int i = 0; i < _logicShots.Count; i++)
        {
            int target = _logicShots[i];
            if (logic < 0 || target > logic || !_logicShotDone.Add(target))
                continue;
            byLogic = true;
        }
        if (!_shots.Contains(_frame) && !byLogic)
            return;
        Image image = GetViewport().GetTexture().GetImage();
        string name = logic >= 0 ? $"ui-{_frame:D5}-state-{logic:D5}.png" : $"ui-{_frame:D5}.png";
        string path = System.IO.Path.Combine(_directory, name);
        Error result = image.SavePng(path);
        GD.Print($"[UiCapture] frame={_frame} logic={logic} path={path} result={result}");
        image.Dispose();
    }
}
