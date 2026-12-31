using Godot;

namespace NewKOF.Game;

/// <summary>Staging area. Nothing is published until every dependency and all identities pass.</summary>
internal sealed class ResourcePack : IDisposable
{
    internal string Id { get; }
    internal string Version { get; }
    internal string Digest { get; }
    internal PackAssets Assets { get; }
    internal readonly List<PackCharacter> Characters = new();
    internal readonly List<StageRuntime> Stages = new();
    internal readonly Dictionary<string, string> Music = new(StringComparer.Ordinal);

    internal ResourcePack(DirectoryInfo directory, PackBudget budget, RosterDatabase roster,
        IReadOnlyList<StageRuntime> builtinStages)
    {
        var files = new PackFiles(directory, budget);
        Id = files.Id;
        Version = files.Version;
        Digest = files.Digest;
        Assets = new PackAssets(files, budget);
        try
        {
            if (files.Manifest.TryGetProperty("characters", out var characters))
            {
                if (characters.GetArrayLength() > 16) throw new InvalidDataException("Too many fighters");
                foreach (var row in characters.EnumerateArray())
                    Characters.Add(PackCharacter.Load(files, Assets, row, roster));
            }
            if (files.Manifest.TryGetProperty("stages", out var stages))
            {
                if (stages.GetArrayLength() > 32) throw new InvalidDataException("Too many stages");
                foreach (var file in stages.EnumerateArray())
                    Stages.Add(PackStage.Load(files, Assets, file.GetString() ?? ""));
            }
            if (files.Manifest.TryGetProperty("bgm", out var music))
                foreach (var track in music.EnumerateObject())
                {
                    if (track.Name is not ("menu" or "select" or "battle") &&
                        !builtinStages.Any(stage => track.Name == "stage:" + stage.StageId))
                        throw new InvalidDataException($"Unknown BGM slot: {track.Name}");
                    Music.Add(track.Name, Assets.Audio(track.Value.GetString() ?? ""));
                }
            files.RequireClosed();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal static IEnumerable<string> FighterKeys(RosterEntry row)
    {
        yield return "fighter:" + row.FighterId;
        var modes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { row.Mode };
        if (row.Mode is "Default" or "Mode 2")
            modes.UnionWith(L10n.Translations(row.Mode == "Default" ? "mode.default" : "mode.mode2"));
        foreach (string mode in modes)
        {
            yield return $"name-en:{row.DisplayName}|{mode}";
            yield return $"name-zh:{row.DisplayNameZh}|{mode}";
        }
    }

    internal IEnumerable<string> Claims()
    {
        yield return "pack:" + Id;
        foreach (var character in Characters)
        {
            foreach (string key in FighterKeys(character.Entry)) yield return key;
            if (!character.UsesBuiltin) yield return "visual:" + character.Entry.VisualId;
        }
        foreach (var stage in Stages)
        {
            yield return "stage:" + stage.StageId;
            yield return "stage-name:" + stage.DisplayName;
        }
        foreach (string target in Music.Keys) yield return "bgm:" + target;
    }

    public void Dispose() => Assets.Dispose();
}
