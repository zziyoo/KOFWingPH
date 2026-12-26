using Godot;

namespace NewKOF.Game;

internal sealed partial class PaletteEditor
{
    private readonly List<(Rect2 Area, Action Press)> _targets = new();
    private readonly LineEdit[] _numbers = new LineEdit[3];
    private LineEdit _name = null!, _hex = null!;
    private Vector2 _mouse = new(-1, -1);
    private const int TrackX = 592, TrackWidth = 354, TrackY = 473;

    private LineEdit Field(Rect2 area, int max, Action<string> commit, bool left = false)
    {
        var line = new LineEdit
        {
            Position = area.Position, Size = area.Size, MaxLength = max,
            Alignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            SelectAllOnFocus = true, CaretBlink = true, ContextMenuEnabled = true,
        };
        line.AddThemeFontOverride("font", _bold);
        line.AddThemeFontSizeOverride("font_size", 17);
        line.AddThemeColorOverride("font_color", Ink);
        line.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color("0a1426"), BorderColor = new Color("344662"),
            BorderWidthBottom = 1, ContentMarginLeft = 6, ContentMarginRight = 6
        });
        AddChild(line);
        line.TextSubmitted += _ => line.ReleaseFocus();
        line.FocusExited += () =>
        {
            if (IsInsideTree() && line.Editable) commit(line.Text.Trim());
        };
        return line;
    }

    private void CreateInputs()
    {
        _name = Field(new(117, 619, 293, 38), PaletteCodec.MaxName, text =>
        {
            if (text.Length > 0 && text != _draft.Name) Change(_draft with { Name = text });
            else _name.Text = _draft.Name;
        }, true);
        _hex = Field(new(1062, 529, 159, 34), 7, text =>
        {
            try
            {
                int rgb = PaletteCodec.Rgb(text.StartsWith('#') ? text : "#" + text);
                if (rgb != Pack(Current)) SetColor(Unpack(rgb));
            }
            catch (InvalidDataException) { _status = T("invalid"); QueueRedraw(); }
            SyncInputs();
        });
        for (int i = 0; i < 3; ++i)
        {
            int channel = i;
            _numbers[i] = Field(new(962, TrackY + 38 * i - 16, 68, 32), 3, text =>
            {
                if (int.TryParse(text, out int v) && v >= 0 && v <= Max(channel))
                {
                    if (v != Value(channel))
                        SetColor(Adjusted(Current, channel, (float)v / Max(channel)));
                }
                else { _status = T("invalid"); QueueRedraw(); }
                SyncInputs();
            });
        }
    }

    private int Max(int channel) => !_hsv ? 255 : channel == 0 ? 360 : 100;
    private int Value(int channel) => !_hsv ? channel switch
        { 0 => Current.R8, 1 => Current.G8, _ => Current.B8 }
        : Mathf.RoundToInt(channel switch { 0 => _hue * 360, 1 => Current.S * 100, _ => Current.V * 100 });

    private Color Adjusted(Color c, int channel, float value, bool preview = false)
    {
        if (!_hsv) { c[channel] = value; return c; }
        if (channel == 0 && !preview) _hue = value;
        return channel switch
        {
            0 => Color.FromHsv(value % 1f, preview ? 0.87f : c.S, preview ? 1 : c.V),
            1 => Color.FromHsv(_hue, value, c.V),
            _ => Color.FromHsv(_hue, c.S, value)
        };
    }

    private void SyncInputs()
    {
        for (int i = 0; i < _numbers.Length; ++i)
        {
            _numbers[i].Visible = _rows.Length > 0;
            _numbers[i].Editable = Editable;
            if (_rows.Length > 0) _numbers[i].Text = Value(i).ToString();
        }
        _hex.Visible = _rows.Length > 0;
        _hex.Editable = Editable;
        if (_rows.Length > 0) _hex.Text = $"#{Pack(Current):X6}";
    }

    private void Slide(float x) =>
        SetColor(Adjusted(_anchor, _drag, Mathf.Clamp((x - TrackX) / TrackWidth, 0, 1)), _start);

    private void EndDrag()
    {
        if (_start is not null) Record(_start);
        _drag = -1;
        _start = null;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_dialog) return;
        if (e is InputEventMouseMotion motion)
        {
            _mouse = motion.Position;
            if (_drag >= 0) Slide(_mouse.X);
            MouseDefaultCursorShape = _targets.Any(t => t.Area.HasPoint(_mouse)) ? CursorShape.PointingHand : CursorShape.Arrow;
            QueueRedraw();
        }
        if (e is not InputEventMouseButton button || button.ButtonIndex != MouseButton.Left) return;
        if (!button.Pressed) { EndDrag(); return; }
        GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
        _mouse = button.Position;
        foreach (var target in _targets)
            if (target.Area.HasPoint(_mouse))
            {
                target.Press();
                QueueRedraw();
                break;
            }
    }

    public override void _Input(InputEvent e)
    {
        if (_dialog || _drag >= 0 || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (GetViewport().GuiGetFocusOwner() is LineEdit line)
        {
            if (key.Keycode == Key.Escape || key.CtrlPressed && key.Keycode == Key.S)
            {
                line.ReleaseFocus();
                if (key.Keycode == Key.S) Save();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (key.CtrlPressed && key.Keycode == Key.S) Save();
        else if (key.CtrlPressed && key.Keycode == Key.Z) History(key.ShiftPressed);
        else if (key.CtrlPressed && key.Keycode == Key.Y) History(true);
        else if (key.Keycode == Key.Escape)
        {
            // A clean draft navigates synchronously and detaches this control.
            // Consume Escape while the viewport still belongs to the editor.
            GetViewport().SetInputAsHandled();
            Navigate(_back);
            return;
        }
        else if (key.Keycode == Key.Space) _paused = !_paused;
        else if (key.Keycode == Key.Tab) Tab(!_effect);
        else if (_rows.Length > 0 && key.Keycode is Key.Up or Key.Down)
            Choose((_row + (key.Keycode == Key.Down ? 1 : -1) + _rows.Length) % _rows.Length, -1);
        else if (_rows.Length > 0 && key.Keycode is Key.Left or Key.Right)
            Choose(_row, (_shade + (key.Keycode == Key.Right ? 1 : -1) + Group.Indices.Length) % Group.Indices.Length);
        else return;
        GetViewport().SetInputAsHandled();
        QueueRedraw();
    }
}
