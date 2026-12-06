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
}

public enum MenuAction
{
    Confirm,
    Back,
    Pause,
}

/// <summary>
/// Persisted keyboard bindings. Defaults reproduce the historical debug layout
/// (P1 WASD+JKUI, P2 arrows+punctuation/numpad) so automated input replays are unchanged.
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
        [MenuAction.Confirm] = new() { Key.Enter },
        [MenuAction.Back] = new() { Key.Escape },
        [MenuAction.Pause] = new() { Key.F1 },
    };

    public IReadOnlyList<Key> Keys(int player, FightAction action) =>
        (player == 0 ? P1 : P2)[action];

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

    public bool Matches(MenuAction action, Key key) => Menu[action].Contains(key);

    public bool IsBound(Key key) =>
        P1.Values.Concat(P2.Values).Concat(Menu.Values).Any(list => list.Contains(key));

    public bool TryRebind(int player, FightAction action, Key key, out string error)
    {
        if (IsUsedElsewhere(key, player, action, null))
        {
            error = $"{key} is already assigned.";
            return false;
        }
        (player == 0 ? P1 : P2)[action] = new List<Key> { key };
        error = string.Empty;
        return true;
    }

    public bool TryRebind(MenuAction action, Key key, out string error)
    {
        if (IsUsedElsewhere(key, -1, null, action))
        {
            error = $"{key} is already assigned.";
            return false;
        }
        Menu[action] = new List<Key> { key };
        error = string.Empty;
        return true;
    }

    private bool IsUsedElsewhere(Key key, int player, FightAction? fight, MenuAction? menu)
    {
        foreach ((int seat, Dictionary<FightAction, List<Key>> map) in new[] { (0, P1), (1, P2) })
            foreach ((FightAction action, List<Key> keys) in map)
            {
                if (seat == player && fight == action)
                    continue;
                if (keys.Contains(key))
                    return true;
            }
        foreach ((MenuAction action, List<Key> keys) in Menu)
        {
            if (menu == action)
                continue;
            if (keys.Contains(key))
                return true;
        }
        return false;
    }

    public void ResetDefaults()
    {
        Replace(P1, Defaults(0));
        Replace(P2, Defaults(1));
        Menu[MenuAction.Confirm] = new() { Key.Enter };
        Menu[MenuAction.Back] = new() { Key.Escape };
        Menu[MenuAction.Pause] = new() { Key.F1 };
    }

    private static void Replace(Dictionary<FightAction, List<Key>> target,
        Dictionary<FightAction, List<Key>> source)
    {
        target.Clear();
        foreach ((FightAction action, List<Key> keys) in source)
            target[action] = new List<Key>(keys);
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
        };
    }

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
        _ => InputBits.None,
    };

    public void Save()
    {
        var root = new Dictionary<string, object>
        {
            ["schemaVersion"] = 1,
            ["p1"] = ToObject(P1),
            ["p2"] = ToObject(P2),
            ["menu"] = Menu.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value.Select(k => k.ToString()).ToArray()),
        };
        using var file = Godot.FileAccess.Open(Path, Godot.FileAccess.ModeFlags.Write);
        file?.StoreString(JsonSerializer.Serialize(root, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static Dictionary<string, string[]> ToObject(Dictionary<FightAction, List<Key>> map) =>
        map.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value.Select(k => k.ToString()).ToArray());

    public static InputBindings Load()
    {
        var result = new InputBindings();
        if (!Godot.FileAccess.FileExists(Path))
            return result;
        try
        {
            using var file = Godot.FileAccess.Open(Path, Godot.FileAccess.ModeFlags.Read);
            if (file is null)
                return result;
            using var document = JsonDocument.Parse(file.GetAsText());
            JsonElement root = document.RootElement;
            if (root.TryGetProperty("p1", out var p1))
                ReadPlayer(result.P1, p1);
            if (root.TryGetProperty("p2", out var p2))
                ReadPlayer(result.P2, p2);
            if (root.TryGetProperty("menu", out var menu))
                ReadMenu(result.Menu, menu);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException)
        {
            GD.PushWarning($"[InputBindings] ignoring invalid {Path}: {ex.Message}");
        }
        return result;
    }

    private static void ReadPlayer(Dictionary<FightAction, List<Key>> target, JsonElement element)
    {
        foreach ((FightAction action, List<Key> defaults) in target.ToArray())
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
}
