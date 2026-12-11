using Godot;
using NewKOF.BattleCore.Input;

namespace NewKOF.Game;

/// <summary>
/// 键位交换自检（仅诊断入口 <c>--bindings-selftest</c>）：在内存中构造确定的键位表，
/// 逐条验证自动交换、跨席位交换、手柄交换、菜单复用、未绑定与持久化。
/// 不读写玩家的 <c>user://input_bindings.json</c>——持久化用临时文件验证。
/// </summary>
public static class BindingsSelfTest
{
    private const string TempPath = "user://input_bindings_selftest.json";

    public static int Run()
    {
        int failures = 0;
        failures += CheckUnboundTarget();
        failures += CheckPunchSwap();
        failures += CheckKickSwap();
        failures += CheckDirectionSwap();
        failures += CheckShortcutSwap();
        failures += CheckSelfRebind();
        failures += CheckCrossSeatSwap();
        failures += CheckPadSwap();
        failures += CheckMenuReuse();
        failures += CheckUnboundSource();
        failures += CheckMaxShortcut();
        failures += CheckKpEnter();
        failures += CheckPersistence();
        failures += CheckResetDefaults();
        GD.Print($"[BindingsSelfTest] result failures={failures}");
        return failures;
    }

    private static InputBindings Fresh()
    {
        var bindings = new InputBindings();
        bindings.SavePath = TempPath;
        return bindings;
    }

    private static int Report(string name, bool ok, string detail)
    {
        GD.Print($"[BindingsSelfTest] {(ok ? "PASS" : "FAIL")} {name} {detail}");
        return ok ? 0 : 1;
    }

    private static string Describe(InputBindings b, int player, FightAction action) =>
        string.Join("/", b.Keys(player, action));

    private static int CheckUnboundTarget()
    {
        InputBindings b = Fresh();
        b.RebindKey(0, FightAction.HeavyKick, Key.X);
        return Report("unbound-target", b.Keys(0, FightAction.HeavyKick).SequenceEqual(new[] { Key.X }),
            $"heavyKick={Describe(b, 0, FightAction.HeavyKick)}");
    }

    private static int CheckPunchSwap()
    {
        InputBindings b = Fresh();
        InputBindings.RebindResult result = b.RebindKey(0, FightAction.HeavyPunch,
            b.Keys(0, FightAction.LightPunch)[0]);
        bool ok = result.Ok && result.Swapped &&
            result.Conflict.Player == 0 && result.Conflict.Fight == FightAction.LightPunch &&
            b.Keys(0, FightAction.HeavyPunch).SequenceEqual(new[] { Key.J }) &&
            b.Keys(0, FightAction.LightPunch).SequenceEqual(new[] { Key.K });
        return Report("swap-punch", ok,
            $"hp={Describe(b, 0, FightAction.HeavyPunch)} lp={Describe(b, 0, FightAction.LightPunch)} " +
            $"conflict={result.Conflict.Fight}");
    }

    private static int CheckKickSwap()
    {
        InputBindings b = Fresh();
        InputBindings.RebindResult result = b.RebindKey(0, FightAction.HeavyKick,
            b.Keys(0, FightAction.LightKick)[0]);
        bool ok = result.Ok && result.Swapped &&
            b.Keys(0, FightAction.HeavyKick).SequenceEqual(new[] { Key.U }) &&
            b.Keys(0, FightAction.LightKick).SequenceEqual(new[] { Key.I });
        return Report("swap-kick", ok,
            $"hk={Describe(b, 0, FightAction.HeavyKick)} lk={Describe(b, 0, FightAction.LightKick)}");
    }

    private static int CheckDirectionSwap()
    {
        InputBindings b = Fresh();
        InputBindings.RebindResult result = b.RebindKey(0, FightAction.HeavyPunch, Key.W);
        bool ok = result.Ok && result.Swapped && result.Conflict.Fight == FightAction.Up &&
            b.Keys(0, FightAction.HeavyPunch).SequenceEqual(new[] { Key.W }) &&
            b.Keys(0, FightAction.Up).SequenceEqual(new[] { Key.K });
        return Report("swap-direction", ok,
            $"hp={Describe(b, 0, FightAction.HeavyPunch)} up={Describe(b, 0, FightAction.Up)}");
    }

    private static int CheckShortcutSwap()
    {
        InputBindings b = Fresh();
        InputBindings.RebindResult result = b.RebindKey(0, FightAction.LightPunch, Key.O);
        bool ok = result.Ok && result.Swapped && result.Conflict.Fight == FightAction.Avoid &&
            b.Keys(0, FightAction.LightPunch).SequenceEqual(new[] { Key.O }) &&
            b.Keys(0, FightAction.Avoid).SequenceEqual(new[] { Key.J });
        return Report("swap-shortcut", ok,
            $"lp={Describe(b, 0, FightAction.LightPunch)} ab={Describe(b, 0, FightAction.Avoid)}");
    }

    private static int CheckSelfRebind()
    {
        InputBindings b = Fresh();
        InputBindings.RebindResult result = b.RebindKey(0, FightAction.LightPunch, Key.J);
        bool ok = result.Ok && !result.Swapped &&
            b.Keys(0, FightAction.LightPunch).SequenceEqual(new[] { Key.J }) &&
            b.Keys(0, FightAction.HeavyPunch).SequenceEqual(new[] { Key.K });
        return Report("self-rebind", ok,
            $"lp={Describe(b, 0, FightAction.LightPunch)} hp={Describe(b, 0, FightAction.HeavyPunch)}");
    }

    private static int CheckCrossSeatSwap()
    {
        InputBindings b = Fresh();
        // P2 的默认重拳包含小键盘 2；把它绑给 P1 重脚应交换到 P1 原重脚键 I。
        KeyKey target = FirstKey(b, 1, FightAction.HeavyPunch);
        InputBindings.RebindResult result = b.RebindKey(0, FightAction.HeavyKick, target.Key);
        bool ok = result.Ok && result.Swapped && result.Conflict.Player == 1 &&
            result.Conflict.Fight == FightAction.HeavyPunch &&
            b.Keys(0, FightAction.HeavyKick).SequenceEqual(new[] { target.Key }) &&
            b.Keys(1, FightAction.HeavyPunch).SequenceEqual(new[] { Key.I });
        return Report("swap-cross-seat", ok,
            $"p1hk={Describe(b, 0, FightAction.HeavyKick)} p2hp={Describe(b, 1, FightAction.HeavyPunch)} " +
            $"conflictSeat={result.Conflict.Player}");
    }

    private static int CheckPadSwap()
    {
        InputBindings b = Fresh();
        JoyButton target = b.PadButtons(0, FightAction.LightPunch)[0];
        InputBindings.RebindResult result = b.RebindPad(0, FightAction.HeavyPunch, target);
        bool ok = result.Ok && result.Swapped &&
            b.PadButtons(0, FightAction.HeavyPunch).SequenceEqual(new[] { target }) &&
            b.PadButtons(0, FightAction.LightPunch).SequenceEqual(new[] { JoyButton.B });
        return Report("swap-pad", ok,
            $"hp={string.Join("/", b.PadButtons(0, FightAction.HeavyPunch))} " +
            $"lp={string.Join("/", b.PadButtons(0, FightAction.LightPunch))}");
    }

    private static int CheckMenuReuse()
    {
        InputBindings b = Fresh();
        InputBindings.RebindResult result = b.RebindKey(0, FightAction.LightPunch, Key.Enter);
        bool ok = result.Ok && !result.Swapped &&
            b.Keys(0, FightAction.LightPunch).SequenceEqual(new[] { Key.Enter }) &&
            b.Menu[MenuAction.Confirm].Contains(Key.Enter);
        return Report("menu-reuse", ok,
            $"lp={Describe(b, 0, FightAction.LightPunch)} menu={string.Join("/", b.Menu[MenuAction.Confirm])}");
    }

    private static int CheckUnboundSource()
    {
        InputBindings b = Fresh();
        b.P1[FightAction.HeavyKick].Clear(); // 当前动作未绑定
        InputBindings.RebindResult result = b.RebindKey(0, FightAction.HeavyKick, Key.J);
        bool ok = result.Ok && result.Swapped && result.Conflict.Fight == FightAction.LightPunch &&
            b.Keys(0, FightAction.HeavyKick).SequenceEqual(new[] { Key.J }) &&
            b.Keys(0, FightAction.LightPunch).Count == 0;
        return Report("unbound-source", ok,
            $"hk={Describe(b, 0, FightAction.HeavyKick)} lp={(b.Keys(0, FightAction.LightPunch).Count == 0 ? "UNBOUND" : Describe(b, 0, FightAction.LightPunch))}");
    }

    private static int CheckMaxShortcut()
    {
        InputBindings b = Fresh();
        InputBits bits = InputBindings.ToBits(FightAction.MaxActivate);
        bool ok = bits == (InputBits.LightPunch | InputBits.LightKick | InputBits.HeavyPunch) &&
            b.Keys(0, FightAction.MaxActivate).SequenceEqual(new[] { Key.H }) &&
            b.PadButtons(0, FightAction.MaxActivate).SequenceEqual(new[] { JoyButton.LeftStick });
        return Report("max-shortcut", ok,
            $"bits={bits} key={Describe(b, 0, FightAction.MaxActivate)} " +
            $"pad={string.Join("/", b.PadButtons(0, FightAction.MaxActivate))}");
    }

    private static int CheckKpEnter()
    {
        InputBindings b = Fresh();
        bool ok = b.Menu[MenuAction.Confirm].Contains(Key.Enter) &&
            b.Menu[MenuAction.Confirm].Contains(Key.KpEnter);
        return Report("kp-enter", ok, $"confirm={string.Join("/", b.Menu[MenuAction.Confirm])}");
    }

    private static int CheckPersistence()
    {
        InputBindings b = Fresh();
        b.RebindKey(0, FightAction.HeavyPunch, Key.J);
        bool saved = b.Save();
        bool ok = saved && Godot.FileAccess.FileExists(TempPath);
        // 重新解析：写入文件的内容必须能按 schema 5 读回同样的交换结果。
        if (ok)
        {
            using var file = Godot.FileAccess.Open(TempPath, Godot.FileAccess.ModeFlags.Read);
            using var document = System.Text.Json.JsonDocument.Parse(file!.GetAsText());
            var p1 = document.RootElement.GetProperty("p1");
            string heavy = p1.GetProperty("HeavyPunch")[0].GetString() ?? "";
            string light = p1.GetProperty("LightPunch")[0].GetString() ?? "";
            ok = heavy == "J" && light == "K" &&
                document.RootElement.GetProperty("schemaVersion").GetInt32() == 6;
        }
        return Report("persistence", ok, $"saved={saved}");
    }

    private static int CheckResetDefaults()
    {
        InputBindings b = Fresh();
        b.RebindKey(0, FightAction.HeavyPunch, Key.J);
        b.ResetDefaults();
        bool ok = b.Keys(0, FightAction.LightPunch).SequenceEqual(new[] { Key.J }) &&
            b.Keys(0, FightAction.HeavyPunch).SequenceEqual(new[] { Key.K });
        return Report("reset-defaults", ok,
            $"lp={Describe(b, 0, FightAction.LightPunch)} hp={Describe(b, 0, FightAction.HeavyPunch)}");
    }

    private readonly record struct KeyKey(Key Key);

    private static KeyKey FirstKey(InputBindings b, int player, FightAction action) =>
        new(b.Keys(player, action)[0]);
}
