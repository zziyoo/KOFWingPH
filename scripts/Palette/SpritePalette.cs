using System.Runtime.CompilerServices;
using Godot;
using NewKOF.BattleCore.Presentation;

namespace NewKOF;

/// <summary>
/// A single visual's sparse, verified index substitutions. Each bank describes a
/// set of source frames in which its RGB → SFF index mapping is unambiguous.
/// Body and effect frames never consult one another's table, even for a linked
/// sprite or an identical RGB. No fallback to a nearest colour is permitted.
/// </summary>
internal sealed class SpritePalette
{
    internal string VisualId { get; }
    private readonly IReadOnlyDictionary<int, string> _atlasSha256;
    private readonly Dictionary<(bool Effect, int Sprite), Texture2D> _tables = new();

    internal SpritePalette(string visualId, IReadOnlyList<PaletteBank> banks,
        IReadOnlyDictionary<string, IReadOnlyDictionary<int, int>> changes,
        IReadOnlyDictionary<int, string> atlasSha256)
    {
        VisualId = visualId;
        _atlasSha256 = atlasSha256;
        foreach (var bank in banks)
        {
            if (!changes.TryGetValue(bank.Id, out var edits)) continue;
            // Compile RGB → source index → destination once, before rendering.
            // Dictionary.Add rejects competing definitions instead of shadowing one.
            if (bank.Colors.Values.Distinct().Count() != bank.Colors.Count)
                throw new InvalidDataException("Ambiguous sprite palette.");
            var table = new SortedDictionary<int, int>();
            foreach (var (index, replacement) in edits)
            {
                if (index is < 1 or > 255 || replacement is < 0 or > 0xffffff ||
                    !bank.Colors.TryGetValue(index, out int original))
                    throw new InvalidDataException("Invalid sprite palette entry.");
                if (original != replacement) table.Add(original, replacement);
            }
            if (table.Count == 0) continue;
            // The shader searches the sorted first row by exact source RGB.
            // Its second row is the corresponding replacement. At most 255 pairs.
            var bytes = new byte[table.Count * 2 * 4];
            int offset = 0;
            foreach (int rgb in table.Keys.Concat(table.Values))
            {
                bytes[offset++] = (byte)(rgb >> 16);
                bytes[offset++] = (byte)(rgb >> 8);
                bytes[offset++] = (byte)rgb;
                bytes[offset++] = 255;
            }
            using var image = Image.CreateFromData(table.Count, 2, false, Image.Format.Rgba8, bytes);
            var lookup = ImageTexture.CreateFromImage(image);
            foreach (int sprite in bank.Sprites) _tables.Add((bank.Effect, sprite), lookup);
        }
    }

    internal bool VerifyPage(int page, Texture2D texture) =>
        _atlasSha256.TryGetValue(page, out var digest) && Verify(texture, digest);

    internal Texture2D? Lookup(bool effect, int sprite, int page, Texture2D texture) =>
        _tables.TryGetValue((effect, sprite), out var table) && VerifyPage(page, texture) ? table : null;

    // Only the digest of an immutable, imported atlas can be shared across seats.
    private static readonly ConditionalWeakTable<Texture2D, string> Digests = new();

    internal static bool VerifyAtlas(string visualId, IReadOnlyDictionary<int, string> atlasSha256)
    {
        if (atlasSha256.Count == 0 || !SpriteBinding.ValidId(visualId) ||
            MugenSpriteVisual.ResolveDirectory(visualId) is not { } directory) return false;
        foreach (var (page, expected) in atlasSha256)
        {
            string path = $"{directory}atlas-{page:000}.png";
            if (!ResourceLoader.Exists(path, "Texture2D") ||
                ResourceLoader.Load<Texture2D>(path) is not { } texture) return false;
            if (!Verify(texture, expected)) return false;
        }
        return true;
    }

    private static bool Verify(Texture2D texture, string expected)
    {
        if (Digests.TryGetValue(texture, out string? known)) return known == expected;
        // The headless renderer can return a shared Image. Own the copy before conversion or disposal.
        using var image = texture.GetImage()?.Duplicate() as Image;
        if (image is null || image.IsCompressed() && image.Decompress() != Error.Ok) return false;
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        if (image.HasMipmaps()) image.ClearMipmaps();
        byte[] rgba = image.GetData();
        // fix_alpha_border can change the hidden RGB under transparent pixels.
        // Every visible colour and every alpha byte is included in the digest.
        for (int i = 0; i < rgba.Length; i += 4)
            if (rgba[i + 3] == 0) rgba[i] = rgba[i + 1] = rgba[i + 2] = 0;
        string digest = PaletteAsset.Digest(rgba);
        Digests.Add(texture, digest);
        return digest == expected;
    }
}
