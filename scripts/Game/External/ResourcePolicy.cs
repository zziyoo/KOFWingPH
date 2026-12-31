using Godot;

namespace NewKOF.Game;

/// <summary>One immutable startup policy, including direct Game/Battle scene launches.</summary>
internal static class ResourcePolicy
{
    private static readonly string[] UserArgs = OS.GetCmdlineUserArgs();
    private static readonly string[] EngineArgs = OS.GetCmdlineArgs();
    private static bool Requested(string name) =>
        UserArgs.Contains(name, StringComparer.Ordinal) || EngineArgs.Contains(name, StringComparer.Ordinal);

#if NEWKOF_TOURNAMENT
    internal static bool TournamentBuild => true;
#else
    internal static bool TournamentBuild => OS.HasFeature("newkof_tournament");
#endif
    internal static readonly bool Tournament = TournamentBuild || Requested("--tournament");
    internal static readonly bool DisablePacks = Tournament || Requested("--no-mods") ||
        UserArgs.Any(arg => arg.StartsWith("--ui-roster=", StringComparison.Ordinal));

    internal static bool AllowEntry(Node node)
    {
        if (!Tournament) return true;
        // Do not dispatch the legacy battle CLI, player-defined roster, object plans, sidecars,
        // simulated inputs, or any future development switches from an event package.
        // Some historical shell diagnostics also accept flags on Godot's side of "--".
        if (UserArgs.All(arg => arg is "--tournament" or "--no-mods") &&
            !EngineArgs.Any(arg => arg is "--check-packs" or "--bindings-selftest" ||
                arg.StartsWith("--ui-", StringComparison.Ordinal)) &&
            (node is not BattleScene || BattleScene.InjectedCatalog is not null))
            return true;
        GD.PrintErr("[Resources] tournament: unsupported arguments or unmanaged battle; refusing startup");
        node.ProcessMode = Node.ProcessModeEnum.Disabled;
        node.GetTree().Quit(2);
        return false;
    }
}
