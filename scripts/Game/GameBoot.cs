using Godot;

namespace NewKOF.Game;

/// <summary>
/// Preserves the historical research entry point. Normal launches open Game.tscn;
/// research/validation arguments (which never asked for the game shell) open Battle.tscn.
/// </summary>
public sealed partial class GameBoot : Node
{
    public override void _Ready() => CallDeferred(nameof(Open));

    private void Open()
    {
        if (!ResourcePolicy.AllowEntry(this)) return;
        string[] args = OS.GetCmdlineUserArgs();
        if (args.Contains("--netplay"))
        {
            GetTree().ChangeSceneToFile("res://scenes/FriendRoom.tscn");
            return;
        }
        bool ui = args.Any(arg => arg == "--check-packs" || arg.StartsWith("--ui-", StringComparison.Ordinal));
        string target = !ui && WantsLegacyBattle(args)
            ? "res://scenes/Battle.tscn"
            : "res://scenes/Game.tscn";
        GetTree().ChangeSceneToFile(target);
    }

    private static bool WantsLegacyBattle(string[] args)
    {
        string[] prefixes =
        {
            "--shot=", "--capture-input-only", "--capture-dir=", "--p1-fighter-file=",
            "--p2-fighter-file=", "--p1-object-plan=", "--p2-object-plan=", "--p1-visual=", "--p2-visual=", "--visual-audit",
            "--sprite-frame-audit", "--entity-audit", "--move-audit", "--command-audit",
            "--reversal-audit", "--damage-audit", "--reentry-audit", "--scripted-pause-audit",
            "--inputdiag", "--duel=", "--stage-bounds=", "--fixed-fps", "--fps=",
            "--realtime-render=", "--renderkey=", "--key=", "--p1=ai", "--p2=ai",
            "--ai-auto-next", "--ai-seeded-teams", "--hp=",
        };
        return args.Any(arg => prefixes.Any(prefix =>
            argumentMatches(arg, prefix)));
    }

    private static bool argumentMatches(string arg, string prefix) =>
        prefix.EndsWith('=') || prefix.StartsWith("--") && prefix.Contains('=')
            ? arg.StartsWith(prefix, StringComparison.Ordinal)
            : arg.Equals(prefix, StringComparison.Ordinal);
}
