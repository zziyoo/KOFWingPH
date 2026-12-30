using System.Text;
using Godot;
using GFile = Godot.FileAccess;

namespace NewKOF.Game;

internal sealed record PaletteChoice(int Slot, string FighterId, PaletteAsset Asset, PalettePreset Preset)
{
    internal string Name => Preset.Name;
    internal bool HasBodyChanges => Asset.Banks.Any(bank =>
        !bank.Effect && Preset.Changes.Keys.Any(shade => shade.Bank == bank.Id));
    internal Color Swatch
    {
        get
        {
            int rgb = Preset.Changes.Count > 0 ? Preset.Changes.First().Value
                : Asset.Banks[0].Colors[Asset.Banks[0].Groups[0].Indices[0]];
            return Color.FromHtml($"#{rgb:X6}");
        }
    }

    internal SpritePalette CreatePalette() =>
        new(Asset.VisualId, Asset.Banks, Preset.ByBank(), Asset.AtlasSha256);
}

internal static class PaletteLibrary
{
    internal const int Capacity = 8;
    private static readonly Dictionary<string, PaletteAsset?> Assets = new(StringComparer.Ordinal);
    private sealed record SlotIndex(List<PaletteChoice> Choices, HashSet<int> Unreadable);
    private static readonly Dictionary<string, SlotIndex> Saved = new(StringComparer.Ordinal);

    // Per-fighter storage is deliberate: two forms can share the same physical atlas.
    private static string Location(string fighter, int slot)
    {
        if (slot is < 1 or > Capacity) throw new ArgumentOutOfRangeException(nameof(slot));
        string key = PaletteAsset.Digest(Encoding.UTF8.GetBytes(fighter));
        return ProjectSettings.GlobalizePath($"user://palettes/v1/{key}/{slot}.json");
    }

    internal static PaletteAsset? Find(RosterEntry entry)
    {
        string id = entry.VisualId;
        if (Assets.TryGetValue(id, out var known)) return known?.ForFighter(entry.FighterId);
        string path = $"res://data/palettes/{id}.json";
        if (!BattleCore.Presentation.SpriteBinding.ValidId(id) || !GFile.FileExists(path))
            return Assets[id] = null;
        try
        {
            string root = $"res://data/characters/{id}/";
            if (!GFile.FileExists(root + "manifest.json")) root = $"res://data/imported-characters/{id}/";
            var asset = PaletteAsset.Read(id, GFile.GetFileAsBytes(path),
                GFile.GetSha256(root + "manifest.json"),
                PaletteAsset.JsonDigest(GFile.GetFileAsBytes(root + "binding.json")));
            if (!SpritePalette.VerifyAtlas(id, asset.AtlasSha256))
                throw new InvalidDataException("Atlas content does not match the palette.");
            Assets[id] = asset;
            return asset.ForFighter(entry.FighterId);
        }
        catch (Exception ex) when (Recoverable(ex))
        {
            GD.PushWarning($"[Palette] {id} disabled: {ex.Message}");
            return Assets[id] = null;
        }
    }

    internal static bool Recoverable(Exception ex) => ex is IOException or UnauthorizedAccessException
        or InvalidDataException or System.Text.Json.JsonException or ArgumentException or InvalidOperationException
        or FormatException or OverflowException or KeyNotFoundException or NotSupportedException;

    internal static IReadOnlyList<PaletteChoice> Slots(RosterEntry entry) => Index(entry).Choices;
    internal static bool Unreadable(RosterEntry entry, int slot) => Index(entry).Unreadable.Contains(slot);

    private static SlotIndex Index(RosterEntry entry)
    {
        if (Saved.TryGetValue(entry.FighterId, out var slots)) return slots;
        slots = new(new(), new());
        for (int i = 1; i <= Capacity; ++i)
        {
            string path = Location(entry.FighterId, i);
            if (!File.Exists(path)) continue;
            if (Find(entry) is not { } asset) break;
            try
            {
                slots.Choices.Add(new(i, entry.FighterId, asset, Read(path, asset, entry.FighterId)));
            }
            catch (Exception ex) when (Recoverable(ex))
            {
                // An incompatible save is still occupied. Never offer it as a blank slot.
                slots.Unreadable.Add(i);
                GD.PushWarning($"[Palette] Skipping {entry.FighterId} slot {i}: {ex.Message}");
            }
        }
        return Saved[entry.FighterId] = slots;
    }

    internal static PalettePreset Read(string path, PaletteAsset asset, string fighter)
    {
        using var file = File.OpenRead(path);
        if (file.Length is <= 0 or > PaletteCodec.MaxBytes) throw new InvalidDataException();
        byte[] data = new byte[file.Length];
        file.ReadExactly(data);
        return PaletteCodec.Decode(asset, fighter, data);
    }

    internal static void Write(string path, PaletteAsset asset, string fighter, PalettePreset preset,
        bool overwrite = true)
    {
        byte[] bytes = PaletteCodec.Encode(asset, fighter, preset);
        string? parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, path, overwrite);
        }
        finally { File.Delete(temporary); }
    }

    internal static void Save(PaletteChoice choice, bool overwrite)
    {
        Write(Location(choice.FighterId, choice.Slot), choice.Asset, choice.FighterId, choice.Preset, overwrite);
        Saved.Remove(choice.FighterId);
    }

    internal static void Delete(string fighter, int slot)
    {
        File.Delete(Location(fighter, slot));
        Saved.Remove(fighter);
    }
}
