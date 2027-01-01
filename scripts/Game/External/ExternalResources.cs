using System.Text;
using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Presentation;

namespace NewKOF.Game;

/// <summary>Process-local mount table. Installed once before menus, never hot-swapped during combat.</summary>
internal static class ExternalResources
{
    private static readonly List<ResourcePack> Mounted = new();
    private static readonly List<string> Errors = new();
    private static readonly Dictionary<string, Texture2D> Textures = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, AudioStream> Streams = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> Music = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, AnimationSet> Presentations = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, MugenSpriteVisual.PackVisual?> Visuals = new(StringComparer.Ordinal);
    internal static IReadOnlyList<ResourcePack> Packs => Mounted;
    internal static IReadOnlyList<string> Rejections => Errors;
    internal static string Fingerprint { get; private set; } = "";
    internal static string UserDirectory => ProjectSettings.GlobalizePath("user://mods");
    private static IEnumerable<string> Roots()
    {
        yield return UserDirectory;
        if (!OS.HasFeature("editor"))
            yield return Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "mods");
    }

    internal static bool IsExternal(string path) => path?.StartsWith("pack://", StringComparison.Ordinal) == true;
    internal static bool TryVisual(string id, out MugenSpriteVisual.PackVisual? visual) => Visuals.TryGetValue(id, out visual);
    internal static AnimationSet? Presentation(string id) => Presentations.GetValueOrDefault(id);
    internal static AudioStream? Stream(string key) => Streams.GetValueOrDefault(key);
    internal static Texture2D? Texture(string path) =>
        IsExternal(path) ? Textures.GetValueOrDefault(path)
        : !string.IsNullOrEmpty(path) && ResourceLoader.Exists(path, "Texture2D") ? ResourceLoader.Load<Texture2D>(path) : null;

    internal static string Bgm(string slot, string fallback) => Music.GetValueOrDefault(slot, fallback);
    internal static string BattleBgm(StageRuntime stage) =>
        IsExternal(stage.BgmPath) ? stage.BgmPath : Bgm("stage:" + stage.StageId, Bgm("battle", "res://data/audio/bgm/battle-dawn.mp3"));

    private static void Reject(string pack, string error)
    {
        string message = string.Concat($"{pack}: {error}".Take(240).Select(c => char.IsControl(c) ? ' ' : c));
        Errors.Add(message);
        GD.PrintErr($"[Resources] rejected {message}");
    }

    private static bool Recoverable(Exception ex) => ex is InvalidDataException or IOException or UnauthorizedAccessException
        or ArgumentException or JsonException or InvalidOperationException or KeyNotFoundException or OverflowException
        or FormatException or NotSupportedException or IndexOutOfRangeException or FighterDataException or PresentationDataException;

    internal static void Discover(ref RosterDatabase roster, ref IReadOnlyList<StageRuntime> stages)
    {
        if (ResourcePolicy.DisablePacks)
        {
            string policy = ResourcePolicy.Tournament ? "tournament" : "disabled";
            GD.Print($"[Resources] policy={policy} packs=0 fighters={roster.Selectable.Count} stages={stages.Count}");
            return;
        }
        var candidates = new List<ResourcePack>();
        var budget = new PackBudget();
        foreach (var path in Roots().Distinct(StringComparer.Ordinal))
        {
            try
            {
                var root = new DirectoryInfo(path);
                if (!root.Exists && root.LinkTarget is null) continue;
                PackFiles.CheckDirectory(root);
                var directories = root.EnumerateDirectories().Take(65).OrderBy(d => d.Name, StringComparer.Ordinal).ToArray();
                if (directories.Length > 64) throw new InvalidDataException("At most 64 pack directories per root");
                foreach (var directory in directories)
                {
                    try
                    {
                        if (!PackFiles.ValidComponent(directory.Name)) throw new InvalidDataException("Invalid pack folder");
                        candidates.Add(new ResourcePack(directory, budget, roster, stages));
                    }
                    catch (Exception ex) when (Recoverable(ex)) { Reject(directory.Name, ex.Message); }
                }
            }
            catch (Exception ex) when (Recoverable(ex)) { Reject("mods", ex.Message); }
        }

        if (candidates.Count > 0)
        {
            // Resolve conflicts globally, before publishing any pack. Directory ordering never breaks a tie.
            var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in roster.Entries)
            {
                reserved.UnionWith(ResourcePack.FighterKeys(entry));
                reserved.Add("visual:" + entry.VisualId);
            }
            foreach (var set in BattleScene.LoadPresentationSets().Values)
            {
                reserved.Add("fighter:" + set.FighterId);
                reserved.Add("visual:" + set.VisualId);
            }
            foreach (var stage in stages)
            {
                reserved.Add("stage:" + stage.StageId);
                reserved.Add("stage-name:" + stage.DisplayName);
                foreach (var name in L10n.Translations("stage." + stage.StageId))
                    reserved.Add("stage-name:" + name);
            }
            var duplicates = candidates.SelectMany(pack => pack.Claims()).GroupBy(key => key, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1 || reserved.Contains(group.Key))
                .Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var pack in candidates.OrderBy(pack => pack.Id, StringComparer.Ordinal))
            {
                if (pack.Claims().FirstOrDefault(duplicates.Contains) is { } conflict)
                {
                    Reject(pack.Id, "Reserved or ambiguous " + conflict);
                    pack.Dispose();
                    continue;
                }
                foreach (var item in pack.Characters)
                {
                    Presentations.Add(item.Entry.FighterId, item.Presentation);
                    if (!item.UsesBuiltin) Visuals.Add(item.Entry.VisualId, item.Visual);
                }
                foreach (var (key, texture) in pack.Assets.Textures) Textures.Add(key, texture);
                foreach (var (key, stream) in pack.Assets.Streams) Streams.Add(key, stream);
                foreach (var (key, track) in pack.Music) Music.Add(key, track);
                Mounted.Add(pack);
                GD.Print($"[Resources] accepted id={pack.Id} version={pack.Version} sha256={pack.Digest} " +
                    $"fighters={pack.Characters.Count} stages={pack.Stages.Count} bgm={pack.Music.Count}");
            }
            roster = roster.WithAdditional(Mounted.SelectMany(p => p.Characters.Select(c => c.Entry)));
            stages = stages.Concat(Mounted.SelectMany(p => p.Stages)).ToArray();
        }
        string index = string.Concat(Mounted.Select(pack => $"{pack.Id} {pack.Version} {pack.Digest}\n"));
        Fingerprint = PackFiles.Sha256(Encoding.UTF8.GetBytes(index));
        GD.Print($"[Resources] policy=local packs={Mounted.Count} rejected={Errors.Count} fighters={roster.Selectable.Count} " +
            $"stages={stages.Count} externalSha256={Fingerprint}");
    }

    internal static void Shutdown()
    {
        foreach (var pack in Mounted) pack.Dispose();
        Mounted.Clear();
        Errors.Clear();
        Textures.Clear();
        Streams.Clear();
        Music.Clear();
        Presentations.Clear();
        Visuals.Clear();
        Fingerprint = "";
    }
}
