using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.Game;

namespace NewKOF;

/// <summary>
/// Keyboard + gamepad sampling for a two-seat fight. A seat is assigned exactly one
/// device (keyboard or one gamepad identified by GUID). No controller-index ownership
/// rule is used, and a disconnected device contributes no input instead of falling
/// back to another controller. This is still a presentation-layer adapter: command
/// recognition, SOCD and all combat decisions stay in BattleCore.
/// </summary>
public sealed class KeyboardInputMap
{
    private const InputBits DirectionBits = InputBits.Up | InputBits.Down | InputBits.Left | InputBits.Right;

    private InputBuffer _buffer;
    private readonly HashSet<Key> _down = new();
    private readonly Dictionary<int, HashSet<JoyButton>> _padButtons = new();
    private readonly Dictionary<(int Device, JoyAxis Axis), float> _padAxes = new();
    private readonly HashSet<Key> _menuHeldKeys = new();
    private readonly HashSet<(int Device, JoyButton Button)> _menuHeldButtons = new();

    public bool TrackingMenuInput { get; private set; }

    private int _p1Pad = -1;
    private int _p2Pad = -1;

    public KeyboardInputMap(InputBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        _buffer = buffer;
        RefreshDevices();
    }

    public bool Handle(InputEvent @event)
    {
        if (@event is InputEventJoypadButton pad)
        {
            if (!_padButtons.TryGetValue(pad.Device, out HashSet<JoyButton>? buttons))
                _padButtons[pad.Device] = buttons = new HashSet<JoyButton>();
            if (pad.Pressed) buttons.Add(pad.ButtonIndex);
            else
            {
                buttons.Remove(pad.ButtonIndex);
                _menuHeldButtons.Remove((pad.Device, pad.ButtonIndex));
            }
            Publish();
            return true;
        }
        if (@event is InputEventJoypadMotion axis)
        {
            _padAxes[(axis.Device, axis.Axis)] = axis.AxisValue;
            Publish();
            return true;
        }
        if (@event is not InputEventKey key || key.Echo)
            return false;

        // 某些键盘/布局在多键同按时只报告 PhysicalKeycode，Keycode 可能为空；
        // 绑定按 Key 值保存，因此空 Keycode 时回退到物理键，避免第三键被静默丢弃。
        Key code = key.Keycode != Key.None ? key.Keycode : key.PhysicalKeycode;
        if (code == Key.None)
            return false;
        if (key.Pressed)
            _down.Add(code);
        else
        {
            _down.Remove(code);
            _menuHeldKeys.Remove(code);
        }

        Publish();
        return true;
    }

    /// <summary>Reload GUID assignments and drop state from devices that are gone or reassigned.</summary>
    public bool RefreshDevices()
    {
        InputBindings bindings = InputBindings.Current;
        int beforeP1 = _p1Pad;
        int beforeP2 = _p2Pad;
        bindings.RefreshDevices();
        _p1Pad = bindings.PadIndex(0);
        _p2Pad = bindings.PadIndex(1);

        bool changed = beforeP1 != _p1Pad || beforeP2 != _p2Pad;
        if (changed)
        {
            foreach (int device in _padButtons.Keys.ToArray())
                if (device != _p1Pad && device != _p2Pad)
                    _padButtons.Remove(device);
            foreach ((int device, JoyAxis axis) in _padAxes.Keys.ToArray())
                if (device != _p1Pad && device != _p2Pad)
                    _padAxes.Remove((device, axis));
            _menuHeldButtons.RemoveWhere(held => held.Device != _p1Pad && held.Device != _p2Pad);
            Publish();
        }
        return changed;
    }

    public void ReleaseDevice(int device)
    {
        bool changed = _padButtons.Remove(device);
        _menuHeldButtons.RemoveWhere(held => held.Device == device);
        foreach ((int dev, JoyAxis axis) in _padAxes.Keys.ToArray())
            if (dev == device)
                changed |= _padAxes.Remove((dev, axis));
        if (changed)
            Publish();
    }

    /// <summary>Release every held keyboard/pad bit (focus loss, pause, disconnect).</summary>
    public void ReleaseAll()
    {
        _menuHeldKeys.Clear();
        _menuHeldButtons.Clear();
        if (_down.Count == 0 && _padButtons.Count == 0 && _padAxes.Count == 0)
            return;
        _down.Clear();
        _padButtons.Clear();
        _padAxes.Clear();
        Publish();
    }

    public void BeginMenuPause() => TrackingMenuInput = true;

    public void EndMenuPause()
    {
        if (!TrackingMenuInput)
            return;
        TrackingMenuInput = false;
        // A menu press contributes held directions only, even when another seat
        // maps the same physical key to an attack. Buttons need a fresh down.
        _menuHeldKeys.UnionWith(_down);
        foreach (var (device, buttons) in _padButtons)
            foreach (JoyButton button in buttons)
                _menuHeldButtons.Add((device, button));

        _buffer.ResynchronizeHeld(Read(0), Read(1), DirectionBits);
    }

    private void Publish()
    {
        if (!TrackingMenuInput)
            _buffer.Sample(Read(0), Read(1));
    }

    public void RebindBuffer(InputBuffer buffer)
    {
        _buffer = buffer;
        Publish();
    }

    /// <summary>Capture keys already held before the battle scene was created.</summary>
    public void CaptureHeldDevices()
    {
        var bindings = InputBindings.Current;
        foreach (Key key in bindings.P1.Values.Concat(bindings.P2.Values).SelectMany(keys => keys).Distinct())
            if (Godot.Input.IsKeyPressed(key) || Godot.Input.IsPhysicalKeyPressed(key)) _down.Add(key);
        foreach (int device in new[] { _p1Pad, _p2Pad }.Where(i => i >= 0).Distinct())
        {
            var buttons = new HashSet<JoyButton>();
            foreach (JoyButton button in Enum.GetValues<JoyButton>())
                if ((int)button >= 0 && button < JoyButton.Max && Godot.Input.IsJoyButtonPressed(device, button)) buttons.Add(button);
            _padButtons[device] = buttons;
            foreach (var axis in new[] { JoyAxis.LeftX, JoyAxis.LeftY })
                _padAxes[(device, axis)] = Godot.Input.GetJoyAxis(device, axis);
        }
        Publish();
    }

    public InputBits HeldMask(int player) => Read(player);

    public IReadOnlyList<Key> HeldKeys => _down.OrderBy(k => (int)k).ToArray();

    public IReadOnlyList<(int Device, JoyButton Button, bool Down)> PadButtons => _padButtons
        .SelectMany(pair => pair.Value.Select(button => (pair.Key, button, true)))
        .ToArray();

    public IReadOnlyList<(int Device, JoyAxis Axis, float Value)> PadAxes => _padAxes
        .Select(pair => (pair.Key.Device, pair.Key.Axis, pair.Value))
        .ToArray();

    private InputBits Read(int player)
    {
        InputBindings bindings = InputBindings.Current;
        PlayerDevice device = bindings.Device(player);
        InputBits bits = InputBits.None;

        if (device == PlayerDevice.Keyboard)
        {
            foreach (Key key in _down)
                if (KeyboardAction(player, bindings, key, out FightAction action))
                    bits |= ActionBits(action, _menuHeldKeys.Contains(key));
            return bits;
        }

        int pad = player == 0 ? _p1Pad : _p2Pad;
        if (pad < 0)
            return InputBits.None;

        if (_padButtons.TryGetValue(pad, out HashSet<JoyButton>? buttons))
            foreach (JoyButton button in buttons)
                if (bindings.TryPadAction(player, button, out FightAction action))
                    bits |= ActionBits(action, _menuHeldButtons.Contains((pad, button)));

        float deadzone = bindings.PadDeadzone;
        if (_padAxes.TryGetValue((pad, JoyAxis.LeftX), out float x))
        {
            if (x <= -deadzone) bits |= InputBits.Left;
            else if (x >= deadzone) bits |= InputBits.Right;
        }
        if (_padAxes.TryGetValue((pad, JoyAxis.LeftY), out float y))
        {
            if (y <= -deadzone) bits |= InputBits.Up;
            else if (y >= deadzone) bits |= InputBits.Down;
        }
        return bits;
    }

    private static InputBits ActionBits(FightAction action, bool heldFromMenu)
    {
        InputBits bits = InputBindings.ToBits(action);
        return heldFromMenu ? bits & DirectionBits : bits;
    }

    private static bool KeyboardAction(int player, InputBindings bindings, Key key, out FightAction action)
    {
        if (bindings.TryAction(player, key, out action))
            return true;
        action = default;
        return false;
    }

    /// <summary>Physical key → (player, bit), retained for diagnostics/tests.</summary>
    public static bool TryMap(Key key, out int player, out InputBits bit)
    {
        for (int seat = 0; seat < 2; seat++)
        {
            if (InputBindings.Current.Device(seat) != PlayerDevice.Keyboard)
                continue;
            if (InputBindings.Current.TryAction(seat, key, out FightAction action))
            {
                player = seat;
                bit = InputBindings.ToBits(action);
                return true;
            }
        }
        player = -1;
        bit = InputBits.None;
        return false;
    }
}
