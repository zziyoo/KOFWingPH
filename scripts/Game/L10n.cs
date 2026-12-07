using Godot;
using System.Text.Json;

namespace NewKOF.Game;

/// <summary>Single localization entry point. UI reads keys; no per-screen translations.</summary>
public static class L10n
{
    private static readonly Dictionary<string, Dictionary<string, string>> Cache = new(StringComparer.Ordinal);

    public static string Language => GameSettings.Current.Language;

    public static bool Chinese => Language == "zh_CN";

    public static string T(string key, string? fallback = null)
    {
        Dictionary<string, string> table = Table(Language);
        if (table.TryGetValue(key, out string? text))
            return text;
        if (Language != "zh_CN" && Table("zh_CN").TryGetValue(key, out string? zh))
            return zh;
        return fallback ?? key;
    }

    public static string StageName(string stageId, string fallback) =>
        T("stage." + stageId, fallback);

    public static string ModeName(string mode) => mode switch
    {
        "Default" => T("mode.default"),
        "Mode 2" => T("mode.mode2"),
        _ => mode,
    };

    public static string MoveName(string moveId) => T("move." + moveId, moveId);

    private static Dictionary<string, string> Table(string language)
    {
        if (Cache.TryGetValue(language, out Dictionary<string, string>? cached))
            return cached;
        var table = new Dictionary<string, string>(StringComparer.Ordinal);
        string path = $"res://data/localization/{language}.json";
        if (Godot.FileAccess.FileExists(path))
        {
            using var access = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            if (access is not null)
            {
                try
                {
                    using var document = JsonDocument.Parse(access.GetAsText());
                    foreach (JsonProperty property in document.RootElement.EnumerateObject())
                        if (property.Value.ValueKind == JsonValueKind.String)
                            table[property.Name] = property.Value.GetString() ?? string.Empty;
                }
                catch (JsonException ex)
                {
                    GD.PushWarning($"[L10n] invalid {path}: {ex.Message}");
                }
            }
        }
        Cache[language] = table;
        return table;
    }
}
