using Godot;
using NewKOF.BattleCore.Input;
using NewKOF.Game;

namespace NewKOF;

/// <summary>
/// 键盘 → <see cref="InputBits"/> 的映射与采样。**表现层唯一接触 Godot 输入 API 的地方。**
///
/// <para>
/// 设计要点：
/// </para>
/// <list type="bullet">
/// <item>按<b>按键事件</b>而不是每渲染帧轮询：这样「同一渲染帧内按下又松开」也能被
///       捕获成边沿，不会因为轮询时机错过。</item>
/// <item>按住状态用「按下的物理键集合」推导，因此一个输入位可以绑定多个键
///       （数字小键盘 + 标点键都映射到 P2 攻击），同时按也不会互相抵消。</item>
/// <item>本类不做任何指令识别、不做 SOCD——那属于核心层
///       （<see cref="DirectionResolver"/>）。</item>
/// </list>
///
/// <para><b>默认键位</b></para>
/// <list type="table">
/// <item><term>P1</term><description>W/A/S/D 移动，J = A（轻拳），K = B（重拳），
///       U = C（轻脚），I = D（重脚）</description></item>
/// <item><term>P2</term><description>↑/↓/←/→ 移动，小键盘 1/2/4/5 或
///       , . / ; = A/B/C/D（笔记本无小键盘时用标点键）</description></item>
/// </list>
/// </summary>
public sealed class KeyboardInputMap
{
    private readonly InputBuffer _buffer;
    private readonly HashSet<Key> _down = new();
    private readonly HashSet<(int Device, JoyButton Button)> _padButtons = new();
    private readonly HashSet<(int Device, InputBits Bit)> _padAxes = new();

    public KeyboardInputMap(InputBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        _buffer = buffer;
    }

    /// <summary>
    /// 处理一个输入事件；按键事件会被转换并立即提交一次采样。
    /// </summary>
    /// <returns>是否为被本类消费的键盘事件（非键盘或回显事件返回 false）。</returns>
    public bool Handle(InputEvent @event)
    {
        if (@event is InputEventJoypadButton pad)
        {
            var padKey = (pad.Device, pad.ButtonIndex);
            if (pad.Pressed) _padButtons.Add(padKey);
            else _padButtons.Remove(padKey);
            Publish();
            return true;
        }
        if (@event is InputEventJoypadMotion axis)
        {
            (int Device, InputBits Bit)[] mapped = axis.Axis switch
            {
                JoyAxis.LeftX when axis.AxisValue < -0.55f => new[] { (axis.Device, InputBits.Left) },
                JoyAxis.LeftX when axis.AxisValue > 0.55f => new[] { (axis.Device, InputBits.Right) },
                JoyAxis.LeftY when axis.AxisValue < -0.55f => new[] { (axis.Device, InputBits.Up) },
                JoyAxis.LeftY when axis.AxisValue > 0.55f => new[] { (axis.Device, InputBits.Down) },
                _ => Array.Empty<(int, InputBits)>(),
            };
            foreach (var entry in mapped)
                _padAxes.Add(entry);
            if (mapped.Length == 0)
            {
                _padAxes.Remove((axis.Device, InputBits.Left));
                _padAxes.Remove((axis.Device, InputBits.Right));
                _padAxes.Remove((axis.Device, InputBits.Up));
                _padAxes.Remove((axis.Device, InputBits.Down));
            }
            Publish();
            return true;
        }
        if (@event is not InputEventKey key || key.Echo)
            return false;

        if (key.Pressed)
            _down.Add(key.Keycode);
        else
            _down.Remove(key.Keycode);

        Publish();
        return true;
    }

    /// <summary>
    /// 释放全部按键（窗口失焦时调用）。不丢弃已闩锁的按下边沿：
    /// 玩家确实按过，只是松开事件不会再送达。
    /// </summary>
    public void ReleaseAll()
    {
        if (_down.Count == 0 && _padButtons.Count == 0 && _padAxes.Count == 0)
            return;
        _down.Clear();
        _padButtons.Clear();
        _padAxes.Clear();
        Publish();
    }

    private void Publish() => _buffer.Sample(Read(0), Read(1));

    /// <summary>取某玩家当前按住的输入位掩码（只读；诊断用，不改变任何状态）。</summary>
    public InputBits HeldMask(int player) => Read(player);

    /// <summary>当前按住键名的稳定快照（诊断用）。</summary>
    public IReadOnlyList<Key> HeldKeys => _down.OrderBy(k => (int)k).ToArray();

    private InputBits Read(int player)
    {
        InputBits bits = InputBits.None;
        foreach (Key key in _down)
        {
            if (TryMap(key, out int owner, out InputBits bit) && owner == player)
                bits |= bit;
        }
        foreach ((int device, JoyButton button) in _padButtons)
        {
            if (PadOwner(device) != player)
                continue;
            bits |= button switch
            {
                JoyButton.DpadUp => InputBits.Up,
                JoyButton.DpadDown => InputBits.Down,
                JoyButton.DpadLeft => InputBits.Left,
                JoyButton.DpadRight => InputBits.Right,
                JoyButton.A => InputBits.LightPunch,
                JoyButton.B => InputBits.HeavyPunch,
                JoyButton.X => InputBits.LightKick,
                JoyButton.Y => InputBits.HeavyKick,
                _ => InputBits.None,
            };
        }
        foreach ((int device, InputBits bit) in _padAxes)
            if (PadOwner(device) == player)
                bits |= bit;

        return bits;
    }

    /// <summary>Controller 0 drives P1; every other connected controller drives P2.</summary>
    public static int PadOwner(int device) => device == 0 ? 0 : 1;

    /// <summary>物理键 → (玩家索引, 输入位)。未映射的键返回 false。</summary>
    public static bool TryMap(Key key, out int player, out InputBits bit)
    {
        for (int seat = 0; seat < 2; seat++)
        {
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
