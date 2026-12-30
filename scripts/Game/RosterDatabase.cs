using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;

namespace NewKOF.Game;

/// <summary>One playable roster entry. Metadata is presentation-only; combat data comes from JSON.</summary>
public sealed class RosterEntry
{
    public required string FighterId { get; init; }
    public required string DisplayName { get; init; }
    public required string Subtitle { get; init; }
    public required string DisplayNameZh { get; init; }
    public required string SubtitleZh { get; init; }
    public required string Mode { get; init; }
    internal string CombatDigest { get; init; } = "";
    public required string FighterPath { get; init; }
    public required string PortraitPath { get; init; }
    public required string FullBodyPath { get; init; }
    public required string VisualId { get; init; }
    public required bool Hidden { get; init; }
    public string? CpuRivalId { get; init; }
    public required FighterCatalogEntry CatalogEntry { get; init; }

    public string LocalName => L10n.Chinese ? DisplayNameZh : DisplayName;

    public string LocalSubtitle => L10n.Chinese && SubtitleZh.Length > 0 ? SubtitleZh : Subtitle;
}

/// <summary>Data-driven player roster loaded from res://data/roster.json.</summary>
public sealed class RosterDatabase
{
    private readonly Dictionary<string, RosterEntry> _byId;

    private RosterDatabase(IReadOnlyList<RosterEntry> entries)
    {
        Entries = entries;
        Selectable = entries.Where(e => !e.Hidden).ToArray();
        if (Selectable.Count == 0)
            throw new InvalidOperationException("Roster requires at least one visible fighter.");
        _byId = entries.ToDictionary(e => e.FighterId, StringComparer.Ordinal);
        Catalog = new FighterCatalog(entries.Select(e => e.CatalogEntry));
    }

    public IReadOnlyList<RosterEntry> Entries { get; }
    public FighterCatalog Catalog { get; }
    public IReadOnlyList<RosterEntry> Selectable { get; }

    public RosterEntry Get(string fighterId) =>
        _byId.TryGetValue(fighterId, out var entry)
            ? entry
            : throw new ArgumentException($"Unknown roster fighter: {fighterId}");

    internal int CpuRivalIndex(int player)
    {
        string? preferred = Selectable[player].CpuRivalId;
        if (preferred is not null)
            for (int i = 0; i < Selectable.Count; i++)
                if (i != player && Selectable[i].FighterId == preferred)
                    return i;
        return (player + 1) % Selectable.Count;
    }

    public static RosterDatabase Load(string path = "res://data/roster.json")
    {
        using var access = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read)
            ?? throw new InvalidOperationException($"Cannot read roster: {path}");
        using var document = JsonDocument.Parse(access.GetAsText());
        JsonElement root = document.RootElement;
        if (root.GetProperty("schemaVersion").GetInt32() != 1)
            throw new InvalidOperationException("Unsupported roster schema.");

        var entries = new List<RosterEntry>();
        foreach (JsonElement item in root.GetProperty("characters").EnumerateArray())
        {
            string fighterId = item.GetProperty("fighterId").GetString()
                ?? throw new InvalidOperationException("Roster fighterId missing.");
            string fighterPath = item.GetProperty("fighterPath").GetString()
                ?? throw new InvalidOperationException($"Roster {fighterId}: fighterPath missing.");
            using var fighterAccess = Godot.FileAccess.Open(fighterPath, Godot.FileAccess.ModeFlags.Read)
                ?? throw new InvalidOperationException($"Roster {fighterId}: cannot read {fighterPath}");
            string json = fighterAccess.GetAsText();
            FighterDataResult data = FighterDataLoader.LoadDocument(json, fighterPath);
            if (data.FighterId != fighterId)
                throw new InvalidOperationException(
                    $"Roster {fighterId}: fighter JSON declares {data.FighterId}.");
            string display = item.GetProperty("displayName").GetString() ?? data.DisplayName;
            var catalogEntry = new FighterCatalogEntry(fighterId, display, fighterPath, data.Definition);
            entries.Add(new RosterEntry
            {
                FighterId = fighterId,
                DisplayName = display,
                Subtitle = item.GetProperty("subtitle").GetString() ?? string.Empty,
                DisplayNameZh = item.TryGetProperty("displayNameZh", out var zh) ? zh.GetString() ?? display : display,
                SubtitleZh = item.TryGetProperty("subtitleZh", out var subZh) ? subZh.GetString() ?? string.Empty : string.Empty,
                Mode = item.GetProperty("mode").GetString() ?? string.Empty,
                FighterPath = fighterPath,
                CombatDigest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(json))),
                PortraitPath = item.GetProperty("portrait").GetString() ?? string.Empty,
                FullBodyPath = item.GetProperty("fullBody").GetString() ?? string.Empty,
                VisualId = item.GetProperty("visualId").GetString() ?? fighterId,
                Hidden = item.TryGetProperty("hidden", out var hidden) && hidden.GetBoolean(),
                CpuRivalId = item.TryGetProperty("cpuRivalId", out var rival) ? rival.GetString() : null,
                CatalogEntry = catalogEntry,
            });
        }

        return new RosterDatabase(entries);
    }
}
