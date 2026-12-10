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
    private readonly List<KeyStep> _keys = new();
    private readonly List<PadStep> _pads = new();
    private readonly List<AxisStep> _axes = new();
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
    private string? _autoStage;
    private int _autoTrainingDowns;
    private int _autoTeamConfirm;
    private readonly List<Key> _autoUps = new();
    private readonly List<(int Device, JoyButton Button)> _autoPadUps = new();
    private int _frame;
    private int _quitFrame = -1;
    private bool _shutdownStarted;

    public override void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--ui-shot-dir="))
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
        GameRoot? game = GetParent() as GameRoot;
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
        if (_autoStart is not null && game is not null && game.ShellScreen != "Battle" &&
            _frame % 18 == 0)
        {
            switch (game.ShellScreen)
            {
                case "MainMenu" when _autoTrainingDowns < (_autoStart switch
                {
                    "training" => 3, "team" => 2, "cpu" => 1, _ => 0,
                }):
                    SendKey(Key.Down, true);
                    _autoUps.Add(Key.Down);
                    _autoTrainingDowns++;
                    break;
                case "StageSelect" when _autoStage is not null && game.ShellStageId != _autoStage:
                    SendKey(Key.Left, true);
                    _autoUps.Add(Key.Left);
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
        if (_quitFrame > 0 && _frame >= _quitFrame)
        {
            if (!_shutdownStarted)
            {
                _shutdownStarted = true;
                (GetParent() as GameRoot)?.PrepareQuit();
                _quitFrame = _frame + 30;
                return;
            }
            GetTree().Quit();
        }
    }

    private static void SendPad(int device, JoyButton button, bool down)
    {
        using var input = new InputEventJoypadButton
        {
            Device = device,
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
