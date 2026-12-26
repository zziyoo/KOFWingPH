using System.Globalization;
using System.Text;
using System.Text.Json;

namespace NewKOF;

internal sealed record PaletteGroup(string Label, string LabelZh, int[] Indices);

internal sealed record PaletteBank(string Id, bool Effect, Dictionary<int, int> Colors,
    int[] Sprites, PaletteGroup[] Groups, string Clip, string[]? FighterIds = null);

internal sealed record PaletteAsset(string VisualId, string Version, PaletteBank[] Banks,
    Dictionary<int, string> AtlasSha256)
{
    internal static PaletteAsset Read(string visualId, byte[] bytes, string manifestHash, string bindingHash)
    {
        using var doc = JsonDocument.Parse(bytes);
        var root = doc.RootElement;
        Require(root.GetProperty("schemaVersion").GetInt32() == 1 &&
            root.GetProperty("visualId").GetString() == visualId &&
            root.GetProperty("manifestSha256").GetString() == manifestHash &&
            root.GetProperty("bindingSha256").GetString() == bindingHash);
        var pages = root.GetProperty("atlasSha256").EnumerateObject().ToDictionary(
            p => int.Parse(p.Name, CultureInfo.InvariantCulture), p => p.Value.GetString()!);
        Require(pages.Count > 0 && pages.All(p => p.Key >= 0 && p.Value is { Length: 64 }));
        var banks = new List<PaletteBank>();
        var assigned = new HashSet<(bool, int)>();
        foreach (var b in root.GetProperty("banks").EnumerateArray())
        {
            string id = b.GetProperty("id").GetString()!;
            bool fx = b.GetProperty("effect").GetBoolean();
            var colors = b.GetProperty("colors").EnumerateObject().ToDictionary(
                p => PaletteCodec.Index(p.Name), p => PaletteCodec.Rgb(p.Value.GetString()));
            int[] sprites = Integers(b.GetProperty("sprites"));
            var groups = b.GetProperty("groups").EnumerateArray().Select(g => new PaletteGroup(
                g.GetProperty("label").GetString()!, g.GetProperty("labelZh").GetString()!,
                Integers(g.GetProperty("indices")))).ToArray();
            var editable = groups.SelectMany(g => g.Indices).ToArray();
            Require(!string.IsNullOrWhiteSpace(id) && banks.All(x => x.Id != id) &&
                sprites.Length > 0 && sprites.All(s => s >= 0 && assigned.Add((fx, s))) &&
                groups.Length > 0 && groups.All(g => g.Indices.Length > 0) &&
                editable.Distinct().Count() == editable.Length && editable.All(colors.ContainsKey) &&
                colors.Values.Distinct().Count() == colors.Count);
            string[]? fighters = b.TryGetProperty("fighterIds", out var ids)
                ? ids.EnumerateArray().Select(f => f.GetString()!).ToArray() : null;
            Require(fighters is null || fx && fighters.Length > 0 && !fighters.Any(string.IsNullOrWhiteSpace));
            banks.Add(new(id, fx, colors, sprites, groups, b.GetProperty("clip").GetString()!, fighters));
        }
        Require(banks.Any(b => !b.Effect));
        return new(visualId, Digest(bytes), banks.ToArray(), pages);
    }

    internal PaletteAsset ForFighter(string fighter) => this with
    {
        Banks = Banks.Where(b => b.FighterIds is null || b.FighterIds.Contains(fighter, StringComparer.Ordinal)).ToArray()
    };

    internal static string Digest(byte[] bytes) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();

    // Bindings are versioned text and may be checked out as CRLF on Windows.
    internal static string JsonDigest(byte[] bytes) =>
        Digest(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n")));

    private static int[] Integers(JsonElement list) => list.EnumerateArray().Select(i => i.GetInt32()).ToArray();
    private static void Require(bool ok)
    {
        if (!ok) throw new InvalidDataException("Incompatible sprite palette description.");
    }
}

internal readonly record struct Shade(string Bank, int Index);
internal sealed record PalettePreset(string Name, Dictionary<Shade, int> Changes)
{
    internal IReadOnlyDictionary<string, IReadOnlyDictionary<int, int>> ByBank() =>
        Changes.GroupBy(x => x.Key.Bank).ToDictionary(g => g.Key,
            g => (IReadOnlyDictionary<int, int>)g.ToDictionary(x => x.Key.Index, x => x.Value));
}

// The interchange format contains only *changed* opaque palette entries. No paths,
// sprite coordinates, alpha, slot numbers or masks can be supplied by an import.
internal static class PaletteCodec
{
    internal const int MaxBytes = 32768;
    internal const int MaxName = 24;

    internal static int Index(string key)
    {
        Check(int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int i) &&
            i is >= 1 and <= 255 && i.ToString(CultureInfo.InvariantCulture) == key);
        return i;
    }

    internal static int Rgb(string? hex)
    {
        if (hex is not { Length: 7 } || hex[0] != '#' || !hex.AsSpan(1).ContainsOnlyHex() ||
            !int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
            throw new InvalidDataException("Invalid RGB.");
        return rgb;
    }

    private static bool ContainsOnlyHex(this ReadOnlySpan<char> chars)
    {
        foreach (char c in chars)
            if (!char.IsAsciiHexDigit(c)) return false;
        return true;
    }

    internal static byte[] Encode(PaletteAsset asset, string fighterId, PalettePreset preset)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1,
            fighterId,
            visualId = asset.VisualId,
            resourceVersion = asset.Version,
            name = preset.Name,
            changes = preset.ByBank().ToDictionary(b => b.Key, b =>
                b.Value.ToDictionary(p => p.Key, p => $"#{p.Value:X6}"))
        }, new JsonSerializerOptions { WriteIndented = true });
        Decode(asset, fighterId, data);
        return data;
    }

    internal static PalettePreset Decode(PaletteAsset asset, string fighterId, byte[] data)
    {
        Check(data.Length is > 0 and <= MaxBytes);
        using var doc = JsonDocument.Parse(data, new JsonDocumentOptions { MaxDepth = 4 });
        var root = doc.RootElement;
        var keys = new HashSet<string> { "schemaVersion", "fighterId", "visualId", "resourceVersion", "name", "changes" };
        foreach (var property in Object(root)) Check(keys.Remove(property.Name));
        Check(keys.Count == 0 && root.GetProperty("schemaVersion").GetInt32() == 1 &&
            root.GetProperty("fighterId").GetString() == fighterId &&
            root.GetProperty("visualId").GetString() == asset.VisualId &&
            root.GetProperty("resourceVersion").GetString() == asset.Version);
        string name = root.GetProperty("name").GetString() ?? "";
        Check(name.Length is > 0 and <= MaxName && name == name.Trim() &&
            !name.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) is
                UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator));
        var changes = new Dictionary<Shade, int>();
        foreach (var table in Object(root.GetProperty("changes")))
        {
            PaletteBank bank = asset.Banks.SingleOrDefault(b => b.Id == table.Name)
                ?? throw new InvalidDataException("Unknown palette bank.");
            var editable = bank.Groups.SelectMany(g => g.Indices).ToHashSet();
            foreach (var entry in Object(table.Value))
            {
                int i = Index(entry.Name);
                int color = Rgb(entry.Value.GetString());
                Check(editable.Contains(i));
                if (bank.Colors[i] != color) changes.Add(new(bank.Id, i), color);
            }
        }
        return new(name, changes);
    }

    private static IEnumerable<JsonProperty> Object(JsonElement value)
    {
        Check(value.ValueKind == JsonValueKind.Object);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in value.EnumerateObject())
        {
            Check(keys.Add(p.Name));
            yield return p;
        }
    }

    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidDataException("Invalid or incompatible palette.");
    }
}
