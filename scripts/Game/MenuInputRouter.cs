using Godot;

namespace NewKOF.Game;

/// <summary>公共菜单动作（与具体界面无关的抽象层）。</summary>
public enum MenuCommand
{
    Up,
    Down,
    Left,
    Right,
    Confirm,
    Back,
    Pause,
    PreviousPalette,
    NextPalette,
}

/// <summary>一条菜单输入：命令 + 发起席位（-1 = 菜单通用键或双方合并后的公共输入）。</summary>
public readonly record struct MenuInput(MenuCommand Command, int Seat, bool FromEscape = false);

/// <summary>方向解析范围：公共界面合并双方方向，双席独立界面按席位分别解析。</summary>
public enum MenuInputScope
{
    /// <summary>双方方向键共同控制同一个光标；同帧同向只产生一次移动，反向互相抵消。</summary>
    Merged,

    /// <summary>每个席位各自控制自己的光标，互不串位。</summary>
    PerSeat,
}

/// <summary>
/// <b>统一菜单输入适配层</b>（MVP-D-Patch）：把 P1/P2 当前配置的方向键与四种拳脚键
/// 解析成公共菜单动作。所有界面共用同一套边沿触发、长按重复与事件消费规则，
/// 界面脚本不再硬编码任何物理键。
///
/// <para><b>规则</b>：</para>
/// <list type="bullet">
/// <item>方向：任一席位当前配置的方向键都可用；同帧同向合并为一次，反向（含跨席位）抵消，
///       不产生抖动；长按先经过 <see cref="RepeatDelay"/> 再以 <see cref="RepeatRate"/> 连续导航。</item>
/// <item>确认：P1/P2 各自的轻拳/轻脚/重拳/重脚（键盘与手柄）都是确认键，外加菜单确认键；
///       同一帧多个确认键只产生一次确认，按住不会重复触发。</item>
/// <item>返回 / 暂停：只使用菜单返回键、Esc、Backspace 与菜单暂停键，不与拳脚键复用。</item>
/// <item>边沿：只在「按下」时排队，界面切换时清空队列，因此上一界面的残留按键不会再次生效。</item>
/// </list>
/// </summary>
public sealed class MenuInputRouter
{
    private const float RepeatDelay = 0.30f;
    private const float RepeatRate = 0.09f;

    private static readonly FightAction[] DirectionActions =
    {
        FightAction.Up, FightAction.Down, FightAction.Left, FightAction.Right,
    };

    /// <summary>四种普通攻击键都可作为确认输入。</summary>
    private static readonly FightAction[] ConfirmActions =
    {
        FightAction.LightPunch, FightAction.LightKick,
        FightAction.HeavyPunch, FightAction.HeavyKick,
    };

    private readonly HashSet<Key> _heldKeys = new();
    private readonly HashSet<(int Device, JoyButton Button)> _heldPad = new();
    private readonly Dictionary<int, (float X, float Y)> _axes = new();

    private readonly int[] _pendingDirection = new int[2];
    private readonly int[] _pendingPalette = new int[2];
    private readonly bool[] _pendingConfirm = new bool[2];
    private bool _pendingMenuConfirm;
    private bool _pendingBack;
    private bool _pendingBackEscape;
    private bool _pendingPause;

    private readonly int[] _navDirection = { -1, -1, -1 };
    private readonly float[] _navTimer = new float[3];

    private readonly List<MenuInput> _buffer = new();

    public void ObserveKey(InputEventKey key, MenuInputScope scope)
    {
        if (key.Echo)
            return;
        if (key.Pressed)
        {
            _heldKeys.Add(key.Keycode);
            QueueKey(key.Keycode, scope);
        }
        else
        {
            _heldKeys.Remove(key.Keycode);
        }
    }

    public void ObservePad(InputEventJoypadButton pad, MenuInputScope scope, bool inCombat)
    {
        (int, JoyButton) id = (pad.Device, pad.ButtonIndex);
        if (pad.Pressed)
        {
            _heldPad.Add(id);
            QueuePad(pad.Device, pad.ButtonIndex, scope, inCombat);
        }
        else
        {
            _heldPad.Remove(id);
        }
    }

    public void ObserveAxis(InputEventJoypadMotion motion)
    {
        if (motion.Axis is not (JoyAxis.LeftX or JoyAxis.LeftY))
            return;
        _axes.TryGetValue(motion.Device, out (float X, float Y) current);
        _axes[motion.Device] = motion.Axis == JoyAxis.LeftX
            ? (motion.AxisValue, current.Y) : (current.X, motion.AxisValue);
    }

    /// <summary>界面切换：丢弃排队中的边沿，并把长按重复重新对齐到当前按住方向。</summary>
    public void ResetLatches()
    {
        Array.Clear(_pendingDirection);
        Array.Clear(_pendingPalette);
        Array.Clear(_pendingConfirm);
        _pendingMenuConfirm = false;
        _pendingBack = false;
        _pendingBackEscape = false;
        _pendingPause = false;
        _buffer.Clear();
        for (int scope = 0; scope < 3; scope++)
        {
            _navDirection[scope] = CurrentNav(scope);
            _navTimer[scope] = RepeatDelay;
        }
    }

    /// <summary>清空所有按住状态（失焦、暂停、设备变更）。</summary>
    public void ReleaseAll()
    {
        _heldKeys.Clear();
        _heldPad.Clear();
        _axes.Clear();
        ResetLatches();
        for (int scope = 0; scope < 3; scope++)
        {
            _navDirection[scope] = -1;
            _navTimer[scope] = 0;
        }
    }

    /// <summary>
    /// 推进一次输入解析。双席各自的方向、换色和确认按顺序处理。
    /// </summary>
    public IReadOnlyList<MenuInput> Poll(float delta, MenuInputScope scope)
    {
        _buffer.Clear();
        bool perSeat = scope == MenuInputScope.PerSeat;

        if (perSeat)
        {
            for (int seat = 0; seat < 2; seat++)
            {
                int pressed = Socd(_pendingDirection[seat]);
                if (pressed != 0)
                    _buffer.Add(new MenuInput(ToCommand(pressed), seat));
            }
        }
        else
        {
            int pressed = Socd(_pendingDirection[0] | _pendingDirection[1]);
            if (pressed != 0)
                _buffer.Add(new MenuInput(ToCommand(pressed), -1));
        }
        Array.Clear(_pendingDirection);

        // AB/CD 专用键仅在选人时换色。双键同时按下抵消，不触发连发或跨界面输入。
        if (perSeat)
        {
            for (int seat = 0; seat < 2; seat++)
                if (_pendingPalette[seat] is 1 or 2)
                    _buffer.Add(new MenuInput(_pendingPalette[seat] == 1
                        ? MenuCommand.PreviousPalette : MenuCommand.NextPalette, seat));
        }
        Array.Clear(_pendingPalette);

        // 同一帧的多个确认键只算一次；公共界面跨席位也合并为一次。
        if (perSeat)
        {
            for (int seat = 0; seat < 2; seat++)
                if (_pendingConfirm[seat])
                    _buffer.Add(new MenuInput(MenuCommand.Confirm, seat));
        }
        else
        {
            int seat = _pendingConfirm[0] ? 0 : _pendingConfirm[1] ? 1 : -1;
            if (seat >= 0)
                _buffer.Add(new MenuInput(MenuCommand.Confirm, seat));
        }
        Array.Clear(_pendingConfirm);
        // 仅独立按下的公共确认键会到这里。复用同一物理按键时只派发席位动作。
        if (_pendingMenuConfirm &&
            (perSeat || !_buffer.Exists(item => item.Command == MenuCommand.Confirm)))
            _buffer.Add(new MenuInput(MenuCommand.Confirm, -1));
        _pendingMenuConfirm = false;

        if (_pendingBack)
        {
            _buffer.Add(new MenuInput(MenuCommand.Back, -1, _pendingBackEscape));
            _pendingBack = false;
            _pendingBackEscape = false;
        }
        if (_pendingPause)
        {
            _buffer.Add(new MenuInput(MenuCommand.Pause, -1));
            _pendingPause = false;
        }

        float step = delta <= 0 ? 1f / 60f : (float)delta;
        for (int index = perSeat ? 1 : 0; index < (perSeat ? 3 : 1); index++)
        {
            int seat = perSeat ? index - 1 : -1;
            int nav = CurrentNav(index);
            if (nav < 0)
            {
                _navDirection[index] = -1;
                continue;
            }
            if (_buffer.Exists(item => DirectionIndex(item.Command) == nav && item.Seat == seat))
            {
                _navDirection[index] = nav;
                _navTimer[index] = RepeatDelay;
                continue;
            }
            if (nav != _navDirection[index])
            {
                _navDirection[index] = nav;
                _navTimer[index] = RepeatDelay;
                _buffer.Add(new MenuInput((MenuCommand)nav, seat));
                continue;
            }
            _navTimer[index] -= step;
            if (_navTimer[index] > 0)
                continue;
            _navTimer[index] = RepeatRate;
            _buffer.Add(new MenuInput((MenuCommand)nav, seat));
        }

        return _buffer;
    }

    /// <summary>方向命令的索引（0..3），非方向返回 -1，与 <see cref="DirectionActions"/> 顺序一致。</summary>
    private static int DirectionIndex(MenuCommand command) => command switch
    {
        MenuCommand.Up => 0,
        MenuCommand.Down => 1,
        MenuCommand.Left => 2,
        MenuCommand.Right => 3,
        _ => -1,
    };

    private void QueueKey(Key key, MenuInputScope scope)
    {
        InputBindings bindings = InputBindings.Current;
        bool seatAction = false;
        for (int seat = 0; seat < 2; seat++)
        {
            for (int i = 0; i < DirectionActions.Length; i++)
                if (bindings.Keys(seat, DirectionActions[i]).Contains(key))
                    _pendingDirection[seat] |= 1 << i;
            for (int i = 0; i < ConfirmActions.Length; i++)
                if (bindings.Keys(seat, ConfirmActions[i]).Contains(key))
                {
                    seatAction = true;
                    _pendingConfirm[seat] = true;
                }
            if (scope == MenuInputScope.PerSeat)
            {
                int palette = (bindings.Keys(seat, FightAction.Avoid).Contains(key) ? 1 : 0)
                    | (bindings.Keys(seat, FightAction.Blowback).Contains(key) ? 2 : 0);
                _pendingPalette[seat] |= palette;
                seatAction |= palette != 0;
            }
        }
        if (scope == MenuInputScope.PerSeat && seatAction) return;
        if (bindings.Matches(MenuAction.Confirm, key) || key is Key.Space or Key.KpEnter)
            _pendingMenuConfirm = true;
        if (bindings.Matches(MenuAction.Back, key) || key == Key.Backspace || key == Key.Escape)
        {
            _pendingBack = true;
            if (key == Key.Escape)
                _pendingBackEscape = true;
        }
        if (bindings.Matches(MenuAction.Pause, key) || key == Key.Escape)
            _pendingPause = true;
    }

    private void QueuePad(int device, JoyButton button, MenuInputScope scope, bool inCombat)
    {
        InputBindings bindings = InputBindings.Current;
        bool back = bindings.MatchesPad(MenuAction.Back, button);
        for (int seat = 0; seat < 2; seat++)
        {
            if (bindings.PadIndex(seat) != device)
                continue;
            for (int i = 0; i < DirectionActions.Length; i++)
                if (bindings.PadButtons(seat, DirectionActions[i]).Contains(button))
                    _pendingDirection[seat] |= 1 << i;
            if (scope == MenuInputScope.PerSeat)
            {
                int palette = (bindings.PadButtons(seat, FightAction.Avoid).Contains(button) ? 1 : 0)
                    | (bindings.PadButtons(seat, FightAction.Blowback).Contains(button) ? 2 : 0);
                if (palette != 0)
                {
                    _pendingPalette[seat] |= palette;
                    return;
                }
            }
            // A is both a punch/kick and menu confirm. One press must not ready
            // P1 and then immediately confirm the dummy. B is Back in menus,
            // but its combat binding must never open pause during a round.
            foreach (FightAction action in ConfirmActions)
            {
                if (!bindings.PadButtons(seat, action).Contains(button)) continue;
                if (inCombat) return;
                if (back) _pendingBack = true;
                else _pendingConfirm[seat] = true;
                return;
            }
        }
        if (bindings.MatchesPad(MenuAction.Confirm, button))
            _pendingMenuConfirm = true;
        if (back)
            _pendingBack = true;
        if (bindings.MatchesPad(MenuAction.Pause, button))
            _pendingPause = true;
    }

    /// <summary>当前按住的方向（含手柄摇杆），按席位求出后做 SOCD 抵消；返回 0..3 或 -1。</summary>
    private int CurrentNav(int scope)
    {
        if (scope == 0)
            return NavIndex(Socd(HeldDirection(0) | HeldDirection(1)));
        return NavIndex(Socd(HeldDirection(scope - 1)));
    }

    private int HeldDirection(int seat)
    {
        InputBindings bindings = InputBindings.Current;
        int mask = 0;
        for (int i = 0; i < DirectionActions.Length; i++)
        {
            bool held = bindings.Keys(seat, DirectionActions[i]).Any(_heldKeys.Contains);
            if (!held)
                held = bindings.PadButtons(seat, DirectionActions[i]).Any(button =>
                    bindings.PadIndex(seat) >= 0 && _heldPad.Contains((bindings.PadIndex(seat), button)));
            if (held)
                mask |= 1 << i;
        }
        int pad = bindings.PadIndex(seat);
        if (pad >= 0 && _axes.TryGetValue(pad, out (float X, float Y) axis))
        {
            float deadzone = bindings.PadDeadzone;
            if (axis.Y <= -deadzone) mask |= 1 << 0;
            if (axis.Y >= deadzone) mask |= 1 << 1;
            if (axis.X <= -deadzone) mask |= 1 << 2;
            if (axis.X >= deadzone) mask |= 1 << 3;
        }
        return mask;
    }

    /// <summary>SOCD：上下同按互相抵消，左右同按互相抵消（防止光标抖动）。</summary>
    private static int Socd(int mask)
    {
        if ((mask & 0b0011) == 0b0011)
            mask &= ~0b0011;
        if ((mask & 0b1100) == 0b1100)
            mask &= ~0b1100;
        return mask;
    }

    /// <summary>斜向输入取确定的竖直优先，避免同一帧产生两次移动。</summary>
    private static MenuCommand ToCommand(int mask) => (MenuCommand)NavIndex(mask);

    /// <summary>方向位掩码 → 命令索引（0=上 1=下 2=左 3=右；无方向为 -1）。</summary>
    private static int NavIndex(int mask)
    {
        if ((mask & 1) != 0) return 0;
        if ((mask & 2) != 0) return 1;
        if ((mask & 4) != 0) return 2;
        if ((mask & 8) != 0) return 3;
        return -1;
    }
}
