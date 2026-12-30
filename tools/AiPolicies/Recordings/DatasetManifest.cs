using System.Text.Json;

namespace NewKOF.AiPolicies;

internal sealed record Selection(string Name, string Sha256, string SetupSha256,
    DatasetSplit? Split, string? GroupWith);

// Only sibling NKMR names. A manifest is an explicit selection, never a search root.
internal sealed record DatasetManifest(string Directory, uint? Seed, IReadOnlyList<Selection> Entries)
{
    internal const int MaxFiles = 64;
    private const int MaxBytes = 65536;

    private static Dictionary<string, JsonElement> Fields(JsonElement item, params string[] allowed)
    {
        if (item.ValueKind != JsonValueKind.Object) throw new InvalidDataException();
        var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var p in item.EnumerateObject())
            if (!allowed.Contains(p.Name) || !result.TryAdd(p.Name, p.Value))
                throw new InvalidDataException("Duplicate or unknown field.");
        return result;
    }

    private static string Text(Dictionary<string, JsonElement> fields, string key) =>
        fields.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()! : throw new InvalidDataException("Missing string.");

    internal static string Digest(string value) =>
        value.Length == 64 && value.All(char.IsAsciiHexDigitUpper)
            ? value : throw new InvalidDataException("Expected uppercase SHA-256.");

    internal static DatasetManifest Read(string path)
    {
        string local = AiExchange.Program.Local(path);
        if (!local.EndsWith(".json", StringComparison.Ordinal)) throw new InvalidDataException();
        var manifest = new FileInfo(local);
        for (var dir = manifest.Directory; dir != null; dir = dir.Parent)
            if (dir.LinkTarget != null) throw new InvalidDataException("Directory link.");
        if (manifest.LinkTarget != null) throw new InvalidDataException("Manifest link.");
        var bytes = CreditAudit.ReadLocal(local, MaxBytes);
        try { return Parse(manifest.DirectoryName!, bytes); }
        // JsonDocument defers decoding property names and string values. Invalid
        // UTF-8 and unpaired surrogate escapes can fail only when accessed.
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new InvalidDataException("Malformed manifest text.", ex);
        }
    }

    private static DatasetManifest Parse(string directory, byte[] bytes)
    {
        using var doc = JsonDocument.Parse(bytes, new() { MaxDepth = 4 });
        var root = Fields(doc.RootElement, "version", "seed", "files");
        if (!root.TryGetValue("version", out var v) || v.ValueKind != JsonValueKind.Number ||
            !v.TryGetInt32(out int version) || version != 1 ||
            !root.TryGetValue("files", out var files) || files.ValueKind != JsonValueKind.Array ||
            files.GetArrayLength() is < 1 or > MaxFiles)
            throw new InvalidDataException("Expected a bounded v1 manifest.");
        uint? seed = null;
        if (root.TryGetValue("seed", out var s))
        {
            if (s.ValueKind != JsonValueKind.Number || !s.TryGetUInt32(out uint parsed))
                throw new InvalidDataException("Invalid partition seed.");
            seed = parsed;
        }
        var entries = new Dictionary<string, Selection>(StringComparer.Ordinal);
        foreach (var item in files.EnumerateArray())
        {
            var row = Fields(item, "file", "sha256", "setupSha256", "split", "groupWith");
            var name = Text(row, "file");
            if (name.Length is < 6 or > 85 || !name.EndsWith(".nkmr", StringComparison.Ordinal) ||
                name[..^5].Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')))
                throw new InvalidDataException("Not a sibling recording name.");
            if (seed.HasValue == row.ContainsKey("split"))
                throw new InvalidDataException("Use explicit partitions or one seed.");
            DatasetSplit? split = seed.HasValue ? null : Text(row, "split") switch
            {
                "train" => DatasetSplit.Train, "validation" => DatasetSplit.Validation, "test" => DatasetSplit.Test,
                _ => throw new InvalidDataException("Unknown split.")
            };
            var entry = new Selection(name, Digest(Text(row, "sha256")), Digest(Text(row, "setupSha256")), split,
                row.ContainsKey("groupWith") ? Digest(Text(row, "groupWith")) : null);
            if (!entries.TryAdd(name, entry) && entries[name] != entry)
                throw new DatasetConflictException("Conflicting pins or assignments for one recording name.");
        }
        return new(directory, seed, entries.Values.ToArray());
    }
}
