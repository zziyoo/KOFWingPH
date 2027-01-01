using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NewKOF.Game;

/// <summary>
/// Closed file set for one data pack. Manifest names are lookup keys, never OS paths.
/// Read and authenticate the exact bytes consumed by the parsers/decoders once at startup.
/// </summary>
internal sealed class PackFiles
{
    private const int MiB = 1024 * 1024;
    private const int MaxFiles = 512;
    private const int MaxDepth = 6;
    private const int MaxPackBytes = 192 * MiB;
    private const int MaxJsonBytes = 16 * MiB;
    private readonly Dictionary<string, FileInfo> _disk = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _hashes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly PackBudget _budget;
    private long _bytes;
    private int _jsonBytes;

    internal string Id { get; }
    internal string Version { get; }
    internal string Digest { get; }
    internal JsonElement Manifest { get; }
    internal string Key(string name) => $"pack://{Id}/{name}";
    internal static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    internal PackFiles(DirectoryInfo directory, PackBudget budget)
    {
        _budget = budget;
        Index(directory, "", 0);
        if (!_disk.Remove("pack.json", out var manifest)) throw new InvalidDataException("Missing pack.json");
        byte[] bytes = Read(manifest, 256 * 1024);
        Manifest = Parse(bytes);
        Digest = Sha256(bytes);
        Fields(Manifest, "schemaVersion", "id", "version", "files", "characters", "stages", "bgm");
        if (!Manifest.TryGetProperty("schemaVersion", out var schema) || schema.GetInt32() != 1)
            throw new InvalidDataException("Unsupported pack schemaVersion");
        Id = Identifier(Manifest, "id");
        Version = Text(Manifest, "version", 32);
        if (!System.Version.TryParse(Version, out var version) || version.Build < 0 || version.Revision != -1 ||
            version.ToString() != Version)
            throw new InvalidDataException("Expected version major.minor.patch");
        foreach (var file in Manifest.GetProperty("files").EnumerateObject())
        {
            string? hash = file.Value.GetString();
            if (!_disk.ContainsKey(file.Name) || hash is not { Length: 64 } || !hash.All(char.IsAsciiHexDigit))
                throw new InvalidDataException($"Invalid file or SHA-256: {file.Name}");
            _hashes.Add(file.Name, hash);
        }
        if (_hashes.Count == 0 || _hashes.Count != _disk.Count)
            throw new InvalidDataException("Empty or unlisted pack files");
    }

    internal static void CheckDirectory(DirectoryInfo directory)
    {
        directory.Refresh();
        if (!directory.Exists || directory.LinkTarget is not null ||
            (directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Missing or linked directory");
    }

    private void Index(DirectoryInfo directory, string prefix, int depth)
    {
        CheckDirectory(directory);
        if (depth > MaxDepth) throw new InvalidDataException("Excessive directory depth");
        foreach (var child in directory.EnumerateFileSystemInfos())
        {
            string name = prefix + child.Name;
            if (name.Length > 180 || !ValidComponent(child.Name) || !_names.Add(name) ||
                _names.Count > MaxFiles + 64 || child.LinkTarget is not null ||
                (child.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                throw new InvalidDataException($"Invalid, linked or ambiguous pack entry: {name}");
            if (child is DirectoryInfo sub) Index(sub, name + "/", depth + 1);
            else if (child is FileInfo file && file.Extension is ".json" or ".png" or ".wav" or ".mp3" &&
                     _disk.Count <= MaxFiles)
                _disk.Add(name, file);
            else throw new InvalidDataException($"Unsupported pack entry: {name}");
        }
    }

    internal static bool ValidComponent(string name)
    {
        if (name.Length is 0 or > 96 || !char.IsAsciiLetterOrDigit(name[0]) || name.EndsWith('.') ||
            name.Contains("..", StringComparison.Ordinal) ||
            !name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')) return false;
        string stem = name.Split('.')[0].ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL") &&
            !(stem.Length == 4 && stem[..3] is "COM" or "LPT" && char.IsAsciiDigit(stem[3]));
    }

    private byte[] Read(FileInfo file, int maximum)
    {
        // Check each directory again just before opening. Symlinks/junctions have no valid use here.
        for (var parent = file.Directory; parent is not null; parent = parent.Parent)
            CheckDirectory(parent);
        file.Refresh();
        if (!file.Exists || file.LinkTarget is not null || (file.Attributes & FileAttributes.ReparsePoint) != 0 ||
            file.Length <= 0 || file.Length > maximum || (_bytes += file.Length) > MaxPackBytes)
            throw new InvalidDataException($"Invalid file or size limit: {file.Name}");
        _budget.ChargeBytes(file.Length);
        byte[] bytes = new byte[file.Length];
        using var stream = file.Open(FileMode.Open, System.IO.FileAccess.Read, FileShare.Read);
        if (stream.Length != file.Length) throw new InvalidDataException("File changed during discovery");
        stream.ReadExactly(bytes);
        return bytes;
    }

    internal byte[] Bytes(string name, int maximum)
    {
        if (!_disk.TryGetValue(name, out var file))
            throw new InvalidDataException($"Missing or unsafe pack dependency: {name}");
        byte[] bytes = Read(file, maximum);
        if (!string.Equals(Sha256(bytes), _hashes[name], StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SHA-256 mismatch: {name}");
        _used.Add(name);
        return bytes;
    }

    internal JsonElement Json(string name)
    {
        if (!name.EndsWith(".json", StringComparison.Ordinal)) throw new InvalidDataException("Expected JSON");
        byte[] bytes = Bytes(name, MaxJsonBytes - _jsonBytes);
        _jsonBytes += bytes.Length;
        return Parse(bytes);
    }

    internal void RequireClosed()
    {
        foreach (string name in _disk.Keys)
            if (!_used.Contains(name)) throw new InvalidDataException($"Unreferenced pack file: {name}");
    }

    private static JsonElement Parse(byte[] bytes)
    {
        ReadOnlySpan<byte> json = bytes;
        if (json.StartsWith(Encoding.UTF8.Preamble)) json = json[Encoding.UTF8.Preamble.Length..];
        var reader = new Utf8JsonReader(json);
        var keys = new Stack<HashSet<string>>();
        int tokens = 0;
        while (reader.Read())
        {
            if (++tokens > 1_500_000) throw new InvalidDataException("Too many JSON tokens");
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject: keys.Push(new(StringComparer.OrdinalIgnoreCase)); break;
                case JsonTokenType.EndObject: keys.Pop(); break;
                case JsonTokenType.PropertyName:
                    if (!keys.Peek().Add(reader.GetString()!))
                        throw new InvalidDataException($"Ambiguous property: {reader.GetString()}");
                    break;
            }
        }
        return JsonSerializer.Deserialize<JsonElement>(json);
    }

    internal static void Fields(JsonElement item, params string[] allowed)
    {
        foreach (var field in item.EnumerateObject())
            if (!allowed.Contains(field.Name, StringComparer.Ordinal))
                throw new InvalidDataException($"Unsupported property: {field.Name}");
    }

    internal static string Text(JsonElement item, string name, int max = 80, string? fallback = null)
    {
        if (!item.TryGetProperty(name, out var field))
            return fallback ?? throw new InvalidDataException($"Missing {name}");
        string? value = field.GetString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > max || value != value.Trim() || !value.IsNormalized() ||
            value.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator))
            throw new InvalidDataException($"Invalid {name}");
        return value;
    }

    internal static string Identifier(JsonElement item, string name)
    {
        string id = Text(item, name);
        return ValidComponent(id) && !id.Contains('.') ? id : throw new InvalidDataException($"Invalid {name}");
    }
}

/// <summary>Bound work across all candidates, including rejected packs.</summary>
internal sealed class PackBudget
{
    private long _bytes, _pixels;
    internal void ChargeBytes(long bytes)
    {
        if ((_bytes += bytes) > 512L * 1024 * 1024) throw new InvalidDataException("External file budget exceeded");
    }
    internal void ChargePixels(long pixels)
    {
        if ((_pixels += pixels) > 96L * 1024 * 1024) throw new InvalidDataException("External pixel budget exceeded");
    }
}
