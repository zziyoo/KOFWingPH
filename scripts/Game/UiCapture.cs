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
    private readonly List<KeyStep> _keys = new();
    private readonly List<PadStep> _pads = new();
    private readonly List<AxisStep> _axes = new();
    private readonly HashSet<int> _shots = new();
    private readonly List<(int Frame, Image Image)> _captured = new();
    private string? _directory;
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
        if (_directory is null && _keys.Count == 0 && _pads.Count == 0 && _axes.Count == 0 && _quitFrame <= 0)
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

    private void OnFramePostDraw()
    {
        if (_directory is null || !_shots.Contains(_frame))
            return;
        Image image = GetViewport().GetTexture().GetImage();
        string path = System.IO.Path.Combine(_directory, $"ui-{_frame:D5}.png");
        Error result = image.SavePng(path);
        GD.Print($"[UiCapture] frame={_frame} path={path} result={result}");
        image.Dispose();
    }
}
