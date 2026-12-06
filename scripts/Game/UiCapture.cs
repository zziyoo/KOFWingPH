using Godot;

namespace NewKOF.Game;

/// <summary>
/// Development screenshot driver for the shell. Render-frame based (never logic frames).
/// Enabled only with --ui-shot-dir; has zero effect in normal launches.
/// </summary>
public sealed partial class UiCapture : Node
{
    private readonly record struct KeyStep(int Frame, bool Down, Key Key);
    private readonly List<KeyStep> _keys = new();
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
        }
        if (_directory is null && _keys.Count == 0 && _quitFrame <= 0)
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
