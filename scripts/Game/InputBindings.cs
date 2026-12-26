using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Input;

namespace NewKOF.Game;

public enum FightAction
{
    Up,
    Down,
    Left,
    Right,
    LightPunch,
    HeavyPunch,
    LightKick,
    HeavyKick,
    Avoid,
    Blowback,
    MaxActivate,
    Taunt,
}

public enum MenuAction
{
    Confirm,
    Back,
    Pause,
}

public enum PlayerDevice
{
    Keyboard,
    Gamepad,
}

/// <summary>
/// Persisted keyboard/gamepad bindings. Defaults reproduce the historical keyboard
/// layout (P1 WASD+JKUI, P2 arrows+punctuation/numpad) so automated input replays are
/// unchanged. Gamepads are assigned per seat by GUID, not by a fixed controller index.
/// </summary>
public sealed class InputBindings
{
    public const string Path = "user://input_bindings.json";
    private static InputBindings? _current;

    public static InputBindings Current => _current ??= Load();

    public Dictionary<FightAction, List<Key>> P1 { get; } = Defaults(0);
    public Dictionary<FightAction, List<Key>> P2 { get; } = Defaults(1);
    public Dictionary<MenuAction, List<Key>> Menu { get; } = new()
    {
        // 小键盘 Enter 与主键盘 Enter 是同一确认动作的物理别名。
        [MenuAction.Confirm] = new() { Key.Enter, Key.KpEnter },
        [MenuAction.Back] = new() { Key.Escape },
        [MenuAction.Pause] = new() { Key.F1 },
    };

    public Dictionary<FightAction, List<JoyButton>> P1Pad { get; } = PadDefaults(0);
    public Dictionary<FightAction, List<JoyButton>> P2Pad { get; } = PadDefaults(1);
    public Dictionary<MenuAction, List<JoyButton>> MenuPad { get; } = new()
    {
        [MenuAction.Confirm] = new() { JoyButton.A },
        [MenuAction.Back] = new() { JoyButton.B },
        [MenuAction.Pause] = new() { JoyButton.Start },
    };

    public PlayerDevice P1Device { get; set; } = PlayerDevice.Keyboard;
    public PlayerDevice P2Device { get; set; } = PlayerDevice.Keyboard;
    public string P1PadGuid { get; set; } = "";
    public string P2PadGuid { get; set; } = "";
    public string P1PadName { get; set; } = "";
    public string P2PadName { get; set; } = "";
    public int PadDeadzonePercent { get; set; } = 55;

    private int _p1PadIndex = -1;
    private int _p2PadIndex = -1;

    public PlayerDevice Device(int player) => player == 0 ? P1Device : P2Device;

    public void SetDevice(int player, PlayerDevice device)
    {
        if (player == 0) P1Device = device;
        else P2Device = device;
        RefreshDevices();
    }

    public int PadIndex(int player) => player == 0 ? _p1PadIndex : _p2PadIndex;

    public string PadGuid(int player) => player == 0 ? P1PadGuid : P2PadGuid;

    public static bool SimulatedPads => OS.GetCmdlineUserArgs().Contains("--sim-pad");

    public string PadLabel(int player)
    {
        if (Device(player) == PlayerDevice.Keyboard)
            return L10n.T("device.keyboard");
        int index = PadIndex(player);
        string name = player == 0 ? P1PadName : P2PadName;
        if (index < 0)
            return string.IsNullOrEmpty(name) ? L10n.T("device.disconnected") : $"{name} ({L10n.T("device.disconnected")})";
        if (PadGuid(player).StartsWith("sim-pad", StringComparison.Ordinal))
            return $"{name}  #{index}  [{L10n.T("device.simulated")}]";
        return $"{Input.GetJoyName(index)}  #{index}";
    }

    public float PadDeadzone => Math.Clamp(PadDeadzonePercent, 5, 95) / 100f;

    /// <summary>Resolve persisted GUIDs against currently connected devices. Disconnects never reassign a different pad.</summary>
    public void RefreshDevices()
    {
        _p1PadIndex = FindPad(P1PadGuid, P2PadGuid);
        _p2PadIndex = FindPad(P2PadGuid, P1PadGuid);
        if (P1Device == PlayerDevice.Gamepad && _p1PadIndex < 0 && string.IsNullOrEmpty(P1PadGuid))
            AssignFirstAvailable(0);
        if (P2Device == PlayerDevice.Gamepad && _p2PadIndex < 0 && string.IsNullOrEmpty(P2PadGuid))
            AssignFirstAvailable(1);
        _p1PadIndex = FindPad(P1PadGuid, P2PadGuid);
        _p2PadIndex = FindPad(P2PadGuid, P1PadGuid);
    }

    public bool AssignPad(int player, int deviceIndex)
    {
        if (deviceIndex < 0)
            return false;
        int other = player == 0 ? _p2PadIndex : _p1PadIndex;
        if (deviceIndex == other)
            return false;
        string guid = Input.GetJoyGuid(deviceIndex);
        string name = Input.GetJoyName(deviceIndex);
        if (player == 0)
        {
            P1PadGuid = guid;
            P1PadName = name;
            P1Device = PlayerDevice.Gamepad;
        }
        else
        {
            P2PadGuid = guid;
            P2PadName = name;
            P2Device = PlayerDevice.Gamepad;
        }
        RefreshDevices();
        return PadIndex(player) == deviceIndex;
    }

    private void AssignFirstAvailable(int player)
    {
        foreach (int index in Input.GetConnectedJoypads())
        {
            if (index == (player == 0 ? _p2PadIndex : _p1PadIndex))
                continue;
            if (player == 0)
            {
                P1PadGuid = Input.GetJoyGuid(index);
                P1PadName = Input.GetJoyName(index);
            }
            else
            {
                P2PadGuid = Input.GetJoyGuid(index);
                P2PadName = Input.GetJoyName(index);
            }
            return;
        }
    }

    private static int FindPad(string guid, string otherGuid)
    {
        if (string.IsNullOrEmpty(guid) || guid == otherGuid)
            return -1;
        if (SimulatedPads)
        {
            if (guid == "sim-pad-1")
                return 0;
            if (guid == "sim-pad-2")
                return 1;
        }
        foreach (int index in Input.GetConnectedJoypads())
            if (Input.GetJoyGuid(index) == guid)
                return index;
        return -1;
    }

    public IReadOnlyList<Key> Keys(int player, FightAction action) =>
        (player == 0 ? P1 : P2)[action];

    public IReadOnlyList<JoyButton> PadButtons(int player, FightAction action) =>
        (player == 0 ? P1Pad : P2Pad)[action];

    public bool TryAction(int player, Key key, out FightAction action)
    {
        foreach ((FightAction candidate, List<Key> keys) in (player == 0 ? P1 : P2))
            if (keys.Contains(key))
            {
                action = candidate;
                return true;
            }
        action = default;
        return false;
    }

    public bool TryPadAction(int player, JoyButton button, out FightAction action)
    {
        foreach ((FightAction candidate, List<JoyButton> buttons) in (player == 0 ? P1Pad : P2Pad))
            if (buttons.Contains(button))
            {
                action = candidate;
                return true;
            }
        action = default;
        return false;
    }

    public bool Matches(MenuAction action, Key key) => Menu[action].Contains(key);

    public bool MatchesPad(MenuAction action, JoyButton button) => MenuPad[action].Contains(button);

    public bool TryGetPadMenu(JoyButton button, out MenuAction action)
    {
        foreach ((MenuAction candidate, List<JoyButton> buttons) in MenuPad)
            if (buttons.Contains(button))
            {
                action = candidate;
                return true;
            }
        action = default;
        return false;
    }

    public bool IsBound(Key key) =>
        P1.Values.Concat(P2.Values).Concat(Menu.Values).Any(list => list.Contains(key));

    /// <summary>冲突键位原来所属的动作（交换后被改写的那个动作）。</summary>
    public readonly record struct RebindSwapTarget(int Player, FightAction? Fight, MenuAction? Menu);

    /// <summary>一次重绑的结果；<see cref="Conflict"/> 非空表示发生了自动交换。</summary>
    public readonly record struct RebindResult(bool Ok, RebindSwapTarget Conflict, string Error)
    {
        public bool Swapped => Conflict.Fight is not null || Conflict.Menu is not null;
    }

    /// <summary>
    /// 重新绑定战斗键位。目标键已被其他动作（含另一席位的战斗动作）占用时**自动交换**
    /// 两个动作的键位；菜单动作属于独立上下文，允许与战斗键位复用而不参与冲突判定。
    /// 交换与写盘是原子的：写盘失败时内存状态回滚，不会只生效一半。
    /// </summary>
    public RebindResult RebindKey(int player, FightAction action, Key key)
    {
        if ((player == 0 ? P1 : P2)[action] is { Count: 1 } current && current[0] == key)
            return new RebindResult(true, default, string.Empty);

        var next = new[] { Copy(P1), Copy(P2) };
        RebindSwapTarget conflict = default;
        List<Key> previous = new(next[player][action]);
        for (int seat = 0; seat < 2 && conflict.Fight is null; seat++)
        {
            foreach (FightAction candidate in Enum.GetValues<FightAction>())
            {
                if (seat == player && candidate == action)
                    continue;
                if (!next[seat][candidate].Contains(key))
                    continue;
                // 交换：占用方接收当前动作原有的键位（原动作为空则变为未绑定）。
                next[seat][candidate] = new List<Key>(previous);
                conflict = new RebindSwapTarget(seat, candidate, null);
                break;
            }
        }
        next[player][action] = new List<Key> { key };
        return Commit(next, CopyMenu(Menu), conflict);
    }

    /// <summary>重新绑定菜单键位；冲突仅在菜单动作之间交换，不与战斗键位冲突。</summary>
    public RebindResult RebindMenuKey(MenuAction action, Key key)
    {
        if (Menu[action] is { Count: 1 } current && current[0] == key)
            return new RebindResult(true, default, string.Empty);

        var next = CopyMenu(Menu);
        RebindSwapTarget conflict = default;
        List<Key> previous = new(next[action]);
        foreach (MenuAction candidate in Enum.GetValues<MenuAction>())
        {
            if (candidate == action || !next[candidate].Contains(key))
                continue;
            next[candidate] = new List<Key>(previous);
            conflict = new RebindSwapTarget(-1, null, candidate);
            break;
        }
        next[action] = new List<Key> { key };
        return Commit(new[] { Copy(P1), Copy(P2) }, next, conflict);
    }

    /// <summary>手柄战斗键位重绑；冲突仅在两个席位的战斗键位之间交换。</summary>
    public RebindResult RebindPad(int player, FightAction action, JoyButton button)
    {
        if ((player == 0 ? P1Pad : P2Pad)[action] is { Count: 1 } current && current[0] == button)
            return new RebindResult(true, default, string.Empty);

        var next = new[] { CopyPad(P1Pad), CopyPad(P2Pad) };
        RebindSwapTarget conflict = default;
        List<JoyButton> previous = new(next[player][action]);
        for (int seat = 0; seat < 2 && conflict.Fight is null; seat++)
        {
            foreach (FightAction candidate in Enum.GetValues<FightAction>())
            {
                if (seat == player && candidate == action)
                    continue;
                if (!next[seat][candidate].Contains(button))
                    continue;
                next[seat][candidate] = new List<JoyButton>(previous);
                conflict = new RebindSwapTarget(seat, candidate, null);
                break;
            }
        }
        next[player][action] = new List<JoyButton> { button };
        return CommitPad(next, CopyMenuPad(MenuPad), conflict);
    }

    /// <summary>手柄菜单键位重绑；冲突仅在菜单键位之间交换。</summary>
    public RebindResult RebindMenuPad(MenuAction action, JoyButton button)
    {
        if (MenuPad[action] is { Count: 1 } current && current[0] == button)
            return new RebindResult(true, default, string.Empty);

        var next = CopyMenuPad(MenuPad);
        RebindSwapTarget conflict = default;
        List<JoyButton> previous = new(next[action]);
        foreach (MenuAction candidate in Enum.GetValues<MenuAction>())
        {
            if (candidate == action || !next[candidate].Contains(button))
                continue;
            next[candidate] = new List<JoyButton>(previous);
            conflict = new RebindSwapTarget(-1, null, candidate);
            break;
        }
        next[action] = new List<JoyButton> { button };
        return CommitPad(new[] { CopyPad(P1Pad), CopyPad(P2Pad) }, next, conflict);
    }

    private RebindResult Commit(Dictionary<FightAction, List<Key>>[] next,
        Dictionary<MenuAction, List<Key>> menu, RebindSwapTarget conflict)
    {
        Dictionary<FightAction, List<Key>>[] before = { Copy(P1), Copy(P2) };
        Dictionary<MenuAction, List<Key>> beforeMenu = CopyMenu(Menu);
        Replace(P1, next[0]);
        Replace(P2, next[1]);
        ReplaceMenu(Menu, menu);
        if (Save())
            return new RebindResult(true, conflict, string.Empty);
        Replace(P1, before[0]);
        Replace(P2, before[1]);
        ReplaceMenu(Menu, beforeMenu);
        return new RebindResult(false, default, L10n.T("keys.saveFailed"));
    }

    private RebindResult CommitPad(Dictionary<FightAction, List<JoyButton>>[] next,
        Dictionary<MenuAction, List<JoyButton>> menu, RebindSwapTarget conflict)
    {
        Dictionary<FightAction, List<JoyButton>>[] before = { CopyPad(P1Pad), CopyPad(P2Pad) };
        Dictionary<MenuAction, List<JoyButton>> beforeMenu = CopyMenuPad(MenuPad);
        ReplacePad(P1Pad, next[0]);
        ReplacePad(P2Pad, next[1]);
        ReplaceMenuPad(MenuPad, menu);
        if (Save())
            return new RebindResult(true, conflict, string.Empty);
        ReplacePad(P1Pad, before[0]);
        ReplacePad(P2Pad, before[1]);
        ReplaceMenuPad(MenuPad, beforeMenu);
        return new RebindResult(false, default, L10n.T("keys.saveFailed"));
    }

    private static Dictionary<FightAction, List<Key>> Copy(Dictionary<FightAction, List<Key>> source) =>
        source.ToDictionary(pair => pair.Key, pair => new List<Key>(pair.Value));

    private static Dictionary<MenuAction, List<Key>> CopyMenu(Dictionary<MenuAction, List<Key>> source) =>
        source.ToDictionary(pair => pair.Key, pair => new List<Key>(pair.Value));

    private static Dictionary<FightAction, List<JoyButton>> CopyPad(
        Dictionary<FightAction, List<JoyButton>> source) =>
        source.ToDictionary(pair => pair.Key, pair => new List<JoyButton>(pair.Value));

    private static Dictionary<MenuAction, List<JoyButton>> CopyMenuPad(
        Dictionary<MenuAction, List<JoyButton>> source) =>
        source.ToDictionary(pair => pair.Key, pair => new List<JoyButton>(pair.Value));

    private static void ReplaceMenu(Dictionary<MenuAction, List<Key>> target,
        Dictionary<MenuAction, List<Key>> source)
    {
        target.Clear();
        foreach ((MenuAction action, List<Key> keys) in source)
            target[action] = new List<Key>(keys);
    }

    private static void ReplaceMenuPad(Dictionary<MenuAction, List<JoyButton>> target,
        Dictionary<MenuAction, List<JoyButton>> source)
    {
        target.Clear();
        foreach ((MenuAction action, List<JoyButton> buttons) in source)
            target[action] = new List<JoyButton>(buttons);
    }

    public void ResetDefaults()
    {
        Replace(P1, Defaults(0));
        Replace(P2, Defaults(1));
        ReplacePad(P1Pad, PadDefaults(0));
        ReplacePad(P2Pad, PadDefaults(1));
        Menu[MenuAction.Confirm] = new() { Key.Enter, Key.KpEnter };
        Menu[MenuAction.Back] = new() { Key.Escape };
        Menu[MenuAction.Pause] = new() { Key.F1 };
        MenuPad[MenuAction.Confirm] = new() { JoyButton.A };
        MenuPad[MenuAction.Back] = new() { JoyButton.B };
        MenuPad[MenuAction.Pause] = new() { JoyButton.Start };
        PadDeadzonePercent = 55;
        P1Device = PlayerDevice.Keyboard;
        P2Device = PlayerDevice.Keyboard;
        P1PadGuid = P2PadGuid = "";
        P1PadName = P2PadName = "";
        RefreshDevices();
    }

    private static void Replace(Dictionary<FightAction, List<Key>> target,
        Dictionary<FightAction, List<Key>> source)
    {
        target.Clear();
        foreach ((FightAction action, List<Key> keys) in source)
            target[action] = new List<Key>(keys);
    }

    private static void ReplacePad(Dictionary<FightAction, List<JoyButton>> target,
        Dictionary<FightAction, List<JoyButton>> source)
    {
        target.Clear();
        foreach ((FightAction action, List<JoyButton> buttons) in source)
            target[action] = new List<JoyButton>(buttons);
    }

    private static Dictionary<FightAction, List<Key>> Defaults(int player)
    {
        if (player == 0)
        {
            return new()
            {
                [FightAction.Up] = new() { Key.W },
                [FightAction.Down] = new() { Key.S },
                [FightAction.Left] = new() { Key.A },
                [FightAction.Right] = new() { Key.D },
                [FightAction.LightPunch] = new() { Key.J },
                [FightAction.HeavyPunch] = new() { Key.K },
                [FightAction.LightKick] = new() { Key.U },
                [FightAction.HeavyKick] = new() { Key.I },
                [FightAction.Avoid] = new() { Key.O },
                [FightAction.Blowback] = new() { Key.P },
                [FightAction.MaxActivate] = new() { Key.H },
                [FightAction.Taunt] = new() { Key.T },
            };
        }
        return new()
        {
            [FightAction.Up] = new() { Key.Up },
            [FightAction.Down] = new() { Key.Down },
            [FightAction.Left] = new() { Key.Left },
            [FightAction.Right] = new() { Key.Right },
            [FightAction.LightPunch] = new() { Key.Kp1, Key.Comma },
            [FightAction.HeavyPunch] = new() { Key.Kp2, Key.Period },
            [FightAction.LightKick] = new() { Key.Kp4, Key.Slash },
            [FightAction.HeavyKick] = new() { Key.Kp5, Key.Semicolon },
            [FightAction.Avoid] = new() { Key.L },
            [FightAction.Blowback] = new() { Key.Apostrophe },
            [FightAction.MaxActivate] = new() { Key.Kp3 },
            [FightAction.Taunt] = new() { Key.Y },
        };
    }

    private static Dictionary<FightAction, List<JoyButton>> PadDefaults(int player) => new()
    {
        [FightAction.Up] = new() { JoyButton.DpadUp },
        [FightAction.Down] = new() { JoyButton.DpadDown },
        [FightAction.Left] = new() { JoyButton.DpadLeft },
        [FightAction.Right] = new() { JoyButton.DpadRight },
        [FightAction.LightPunch] = new() { player == 0 ? JoyButton.A : JoyButton.X },
        [FightAction.LightKick] = new() { player == 0 ? JoyButton.X : JoyButton.A },
        [FightAction.HeavyPunch] = new() { player == 0 ? JoyButton.B : JoyButton.Y },
        [FightAction.HeavyKick] = new() { player == 0 ? JoyButton.Y : JoyButton.B },
        [FightAction.Avoid] = new() { JoyButton.LeftShoulder },
        [FightAction.Blowback] = new() { JoyButton.RightShoulder },
        [FightAction.MaxActivate] = new() { player == 0 ? JoyButton.LeftStick : JoyButton.RightStick },
        [FightAction.Taunt] = new() { JoyButton.Back },
    };

    public static InputBits ToBits(FightAction action) => action switch
    {
        FightAction.Up => InputBits.Up,
        FightAction.Down => InputBits.Down,
        FightAction.Left => InputBits.Left,
        FightAction.Right => InputBits.Right,
        FightAction.LightPunch => InputBits.LightPunch,
        FightAction.HeavyPunch => InputBits.HeavyPunch,
        FightAction.LightKick => InputBits.LightKick,
        FightAction.HeavyKick => InputBits.HeavyKick,
        FightAction.Avoid => InputBits.LightPunch | InputBits.LightKick,
        FightAction.Blowback => InputBits.HeavyPunch | InputBits.HeavyKick,
        FightAction.MaxActivate => InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch,
        FightAction.Taunt => InputBits.Taunt,
        _ => InputBits.None,
    };

    /// <summary>持久化路径（仅诊断自检会改写到临时文件，正常运行永远是 <see cref="Path"/>）。</summary>
    public string SavePath { get; set; } = Path;

    public bool Save()
    {
        var root = new Dictionary<string, object>
        {
            ["schemaVersion"] = 6,
            ["p1"] = ToObject(P1),
            ["p2"] = ToObject(P2),
            ["menu"] = Menu.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value.Select(k => k.ToString()).ToArray()),
            ["p1Pad"] = ToPadObject(P1Pad),
            ["p2Pad"] = ToPadObject(P2Pad),
            ["menuPad"] = MenuPad.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value.Select(b => b.ToString()).ToArray()),
            ["p1Device"] = P1Device.ToString(),
            ["p2Device"] = P2Device.ToString(),
            ["p1PadGuid"] = P1PadGuid,
            ["p2PadGuid"] = P2PadGuid,
            ["p1PadName"] = P1PadName,
            ["p2PadName"] = P2PadName,
            ["padDeadzonePercent"] = Math.Clamp(PadDeadzonePercent, 5, 95),
        };
        using var file = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Write);
        if (file is null)
        {
            GD.PushWarning($"[InputBindings] cannot open {SavePath} for writing");
            return false;
        }
        file.StoreString(JsonSerializer.Serialize(root, new JsonSerializerOptions { WriteIndented = true }));
        return file.GetError() == Error.Ok;
    }

    private static Dictionary<string, string[]> ToObject(Dictionary<FightAction, List<Key>> map) =>
        map.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value.Select(k => k.ToString()).ToArray());

    private static Dictionary<string, string[]> ToPadObject(Dictionary<FightAction, List<JoyButton>> map) =>
        map.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value.Select(b => b.ToString()).ToArray());

    public static InputBindings Load()
    {
        var result = new InputBindings();
        // An offline challenge may fail validation. Even the normal automatic
        // bindings migration must remain in memory when opening an external model.
        bool localAi = GameBoot.IsLocalAi(OS.GetCmdlineUserArgs());
        // Frozen replays must not depend on the developer's mutable user:// bindings.
        if (OS.GetCmdlineUserArgs().Contains("--frozen-default-bindings", StringComparer.Ordinal))
        {
            result.RefreshDevices();
            return result;
        }
        if (!localAi && OS.GetCmdlineUserArgs().Contains("--reset-default-bindings", StringComparer.Ordinal))
        {
            result.RefreshDevices();
            result.Save();
            GD.Print("[Bindings] reset defaults and saved");
            return result;
        }
        int schemaOrZero = 0;
        if (!Godot.FileAccess.FileExists(Path))
        {
            result.RefreshDevices();
            GD.Print($"[Bindings] schema=fresh p1.AB={string.Join("/", result.P1[FightAction.Avoid])} " +
                $"p1.CD={string.Join("/", result.P1[FightAction.Blowback])}");
            return result;
        }
        try
        {
            using var file = Godot.FileAccess.Open(Path, Godot.FileAccess.ModeFlags.Read);
            if (file is null)
            {
                result.RefreshDevices();
                return result;
            }
            using var document = JsonDocument.Parse(file.GetAsText());
            JsonElement root = document.RootElement;
            int schema = root.TryGetProperty("schemaVersion", out var version) &&
                version.TryGetInt32(out int parsedVersion) ? parsedVersion : 2;
            schemaOrZero = schema;
            HashSet<FightAction> presentP1 = PresentActions(root, "p1");
            HashSet<FightAction> presentP2 = PresentActions(root, "p2");
            if (root.TryGetProperty("p1", out var p1))
                ReadPlayer(result.P1, p1);
            if (root.TryGetProperty("p2", out var p2))
                ReadPlayer(result.P2, p2);
            if (root.TryGetProperty("menu", out var menu))
                ReadMenu(result.Menu, menu);
            // 旧配置只有主键盘 Enter：补上小键盘 Enter 的物理别名（不改动其它自定义键）。
            if (result.Menu[MenuAction.Confirm].Contains(Key.Enter) &&
                !result.Menu[MenuAction.Confirm].Contains(Key.KpEnter))
                result.Menu[MenuAction.Confirm].Add(Key.KpEnter);
            if (root.TryGetProperty("p1Pad", out var p1Pad))
                ReadPad(result.P1Pad, p1Pad);
            if (root.TryGetProperty("p2Pad", out var p2Pad))
                ReadPad(result.P2Pad, p2Pad);
            if (root.TryGetProperty("menuPad", out var menuPad))
                ReadMenuPad(result.MenuPad, menuPad);
            result.P1Device = ReadDevice(root, "p1Device", PlayerDevice.Keyboard);
            result.P2Device = ReadDevice(root, "p2Device", PlayerDevice.Keyboard);
            result.P1PadGuid = ReadString(root, "p1PadGuid", "");
            result.P2PadGuid = ReadString(root, "p2PadGuid", "");
            result.P1PadName = ReadString(root, "p1PadName", "");
            result.P2PadName = ReadString(root, "p2PadName", "");
            if (root.TryGetProperty("padDeadzonePercent", out var deadzone) && deadzone.TryGetInt32(out int value))
                result.PadDeadzonePercent = Math.Clamp(value, 5, 95);
            RetainNewBinding(presentP1, result.P1, result.P2, result.Menu, 0);
            RetainNewBinding(presentP2, result.P2, result.P1, result.Menu, 1);
            foreach (var (map, section) in new[] { (result.P1Pad, "p1Pad"), (result.P2Pad, "p2Pad") })
                if (!PresentActions(root, section).Contains(FightAction.Taunt) &&
                    (map.Any(p => p.Key != FightAction.Taunt && p.Value.Contains(JoyButton.Back)) ||
                        result.MenuPad.Values.Any(v => v.Contains(JoyButton.Back))))
                    map[FightAction.Taunt].Clear();
            // Migrate only after every persisted section is loaded, so the rewrite cannot
            // clobber menu/pad settings that this build just read.
            if (schema < 4)
            {
                FillMissingShortcuts(result.P1, presentP1, result.Menu, Defaults(0));
                FillMissingShortcuts(result.P2, presentP2, result.Menu, Defaults(1));
            }
            if (schema < 6)
            {
                MigrateMaxActivate(result.P1, presentP1, result.P2, result.Menu, 0);
                MigrateMaxActivate(result.P2, presentP2, result.P1, result.Menu, 1);
                MigrateMaxActivatePad(result.P1Pad, result.P2Pad, 0);
                MigrateMaxActivatePad(result.P2Pad, result.P1Pad, 1);
            }
            if (schema < 6 && !localAi)
                result.Save();
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            GD.PushWarning($"[InputBindings] ignoring invalid {Path}: {ex.Message}");
        }
        result.RefreshDevices();
        GD.Print($"[Bindings] schema={schemaOrZero} p1.AB={string.Join("/", result.P1[FightAction.Avoid])} " +
            $"p1.CD={string.Join("/", result.P1[FightAction.Blowback])} " +
            $"p2.AB={string.Join("/", result.P2[FightAction.Avoid])} " +
            $"p2.CD={string.Join("/", result.P2[FightAction.Blowback])}");
        return result;
    }

    private static PlayerDevice ReadDevice(JsonElement root, string name, PlayerDevice fallback) =>        root.TryGetProperty(name, out var value) &&
        Enum.TryParse(value.GetString(), ignoreCase: true, out PlayerDevice parsed)
            ? parsed : fallback;

    private static string ReadString(JsonElement root, string name, string fallback) =>
        root.TryGetProperty(name, out var value) ? value.GetString() ?? fallback : fallback;

    // Schema 4 only fills shortcut actions that the old file never contained. A stored
    // Avoid/Blowback row is the player's own choice (even if it is Space or another key)
    // and must survive the upgrade; repeated launches never touch it again.
    private static void FillMissingShortcuts(Dictionary<FightAction, List<Key>> map,
        HashSet<FightAction> present, Dictionary<MenuAction, List<Key>> menu,
        Dictionary<FightAction, List<Key>> defaults)
    {
        foreach (FightAction action in new[] { FightAction.Avoid, FightAction.Blowback })
        {
            if (present.Contains(action))
                continue;
            Key key = defaults[action][0];
            if (IsKeyUsedByOther(map, action, key))
                continue;
            if (menu.Values.Any(keys => keys.Contains(key)))
                continue;
            map[action] = new List<Key> { key };
        }
    }

    // Schema 6 adds the ABC MAX shortcut. The default key is assigned only while it is free
    // for both seats and the menu; otherwise the action stays explicitly unbound.
    private static void MigrateMaxActivate(Dictionary<FightAction, List<Key>> map,
        HashSet<FightAction> present, Dictionary<FightAction, List<Key>> otherSeat,
        Dictionary<MenuAction, List<Key>> menu, int player)
    {
        if (present.Contains(FightAction.MaxActivate))
            return;
        Key key = Defaults(player)[FightAction.MaxActivate][0];
        if (IsKeyUsedByOther(map, FightAction.MaxActivate, key) ||
            otherSeat[FightAction.MaxActivate].Contains(key) ||
            otherSeat.Any(pair => pair.Value.Contains(key)) ||
            menu.Values.Any(keys => keys.Contains(key)))
        {
            map[FightAction.MaxActivate] = new List<Key>();
            return;
        }
        map[FightAction.MaxActivate] = new List<Key> { key };
    }

    private static void MigrateMaxActivatePad(Dictionary<FightAction, List<JoyButton>> map,
        Dictionary<FightAction, List<JoyButton>> otherSeat, int player)
    {
        JoyButton button = PadDefaults(player)[FightAction.MaxActivate][0];
        bool used = map.Any(pair => pair.Key != FightAction.MaxActivate && pair.Value.Contains(button)) ||
            otherSeat.Any(pair => pair.Value.Contains(button));
        map[FightAction.MaxActivate] = used ? new List<JoyButton>() : new List<JoyButton> { button };
    }

    private static HashSet<FightAction> PresentActions(JsonElement root, string player)
    {
        var present = new HashSet<FightAction>();
        if (!root.TryGetProperty(player, out JsonElement element) ||
            element.ValueKind != JsonValueKind.Object)
            return present;
        foreach (FightAction action in Enum.GetValues<FightAction>())
            if (element.TryGetProperty(action.ToString(), out JsonElement keys) &&
                keys.ValueKind == JsonValueKind.Array)
                present.Add(action);
        return present;
    }

    private static void RetainNewBinding(HashSet<FightAction> present, Dictionary<FightAction, List<Key>> map,
        Dictionary<FightAction, List<Key>> other, Dictionary<MenuAction, List<Key>> menu, int seat)
    {
        if (present.Contains(FightAction.Taunt))
            return;
        Key key = Defaults(seat)[FightAction.Taunt][0];
        if (IsKeyUsedByOther(map, FightAction.Taunt, key) || other.Values.Any(v => v.Contains(key)) ||
            menu.Values.Any(v => v.Contains(key)))
            map[FightAction.Taunt].Clear();
    }

    private static bool IsKeyUsedByOther(Dictionary<FightAction, List<Key>> map, FightAction except, Key key) =>
        map.Any(pair => pair.Key != except && pair.Value.Contains(key));

    private static void ReadPlayer(Dictionary<FightAction, List<Key>> target, JsonElement element)
    {        foreach ((FightAction action, List<Key> defaults) in target.ToArray())
        {
            if (!element.TryGetProperty(action.ToString(), out var keys) || keys.ValueKind != JsonValueKind.Array)
                continue;
            var parsed = new List<Key>();
            foreach (JsonElement key in keys.EnumerateArray())
                if (Enum.TryParse(key.GetString(), out Key value))
                    parsed.Add(value);
            // 空数组是显式的“未绑定”（E5 ABC 快捷键允许留空），不能回退到默认键。
            target[action] = parsed;
        }
    }

    private static void ReadMenu(Dictionary<MenuAction, List<Key>> target, JsonElement element)
    {
        foreach ((MenuAction action, List<Key> defaults) in target.ToArray())
        {
            if (!element.TryGetProperty(action.ToString(), out var keys) || keys.GetArrayLength() == 0)
                continue;
            var parsed = new List<Key>();
            foreach (JsonElement key in keys.EnumerateArray())
                if (Enum.TryParse(key.GetString(), out Key value))
                    parsed.Add(value);
            if (parsed.Count > 0)
                target[action] = parsed;
        }
    }

    private static void ReadPad(Dictionary<FightAction, List<JoyButton>> target, JsonElement element)
    {
        foreach ((FightAction action, List<JoyButton> defaults) in target.ToArray())
        {
            if (!element.TryGetProperty(action.ToString(), out var buttons) || buttons.ValueKind != JsonValueKind.Array)
                continue;
            var parsed = new List<JoyButton>();
            foreach (JsonElement button in buttons.EnumerateArray())
                if (Enum.TryParse(button.GetString(), out JoyButton value))
                    parsed.Add(value);
            target[action] = parsed;
        }
    }

    private static void ReadMenuPad(Dictionary<MenuAction, List<JoyButton>> target, JsonElement element)
    {
        foreach ((MenuAction action, List<JoyButton> defaults) in target.ToArray())
        {
            if (!element.TryGetProperty(action.ToString(), out var buttons) || buttons.GetArrayLength() == 0)
                continue;
            var parsed = new List<JoyButton>();
            foreach (JsonElement button in buttons.EnumerateArray())
                if (Enum.TryParse(button.GetString(), out JoyButton value))
                    parsed.Add(value);
            if (parsed.Count > 0)
                target[action] = parsed;
        }
    }
}
