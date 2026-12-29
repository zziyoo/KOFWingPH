using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Commands;

namespace NewKOF.Game;

/// <summary>Persisted player-facing settings (user://settings.json).</summary>
public sealed class GameSettings
{
    public const string Path = "user://settings.json";
    private static GameSettings? _current;
    public static GameSettings Current => _current ??= Load();

    public int MasterVolume { get; set; } = 80;   // 0..100
    public int BgmVolume { get; set; } = 65;
    public int SfxVolume { get; set; } = 80;
    public int RoundsToWin { get; set; } = 2;
    public int MaxRounds { get; set; } = 5;
    public int RoundTimeSeconds { get; set; } = 99;
    public int AiDifficulty { get; set; } = 1;    // matches AiDifficulty enum order
    public int WindowWidth { get; set; } = 1280;
    public bool LowStageQuality { get; set; }
    public int WindowHeight { get; set; } = 720;
    public string Language { get; set; } = "zh_CN";

    private int _runBlurPercent, _hyperJumpBlurPercent;
    public int RunBlurPercent
    {
        get => _runBlurPercent;
        set => _runBlurPercent = Math.Clamp(value, 0, 100);
    }
    public int HyperJumpBlurPercent
    {
        get => _hyperJumpBlurPercent;
        set => _hyperJumpBlurPercent = Math.Clamp(value, 0, 100);
    }

    private int? _actionBufferFrames;
    /// <summary>Null selects the shared default; zero disables queued actions, not input recognition.
    /// Applies to the next round/bout. Set this property and call Save to persist an editor change.</summary>
    public int? ActionBufferFrames
    {
        get => _actionBufferFrames;
        set => _actionBufferFrames = value is >= 0 ? Math.Min(value.Value, ActionBufferOptions.MaximumFrames) : null;
    }
    public int EffectiveActionBufferFrames => ActionBufferFrames ?? ActionBufferOptions.DefaultFrames;

    public void Save()
    {
        var document = new
        {
            schemaVersion = 1,
            masterVolume = Math.Clamp(MasterVolume, 0, 100),
            bgmVolume = Math.Clamp(BgmVolume, 0, 100),
            sfxVolume = Math.Clamp(SfxVolume, 0, 100),
            roundsToWin = Math.Clamp(RoundsToWin, 1, 5),
            maxRounds = Math.Clamp(MaxRounds, 1, 9),
            roundTimeSeconds = Math.Clamp(RoundTimeSeconds, 30, 99),
            aiDifficulty = Math.Clamp(AiDifficulty, 0, 3),
            windowWidth = Math.Clamp(WindowWidth, 640, 3840),
            windowHeight = Math.Clamp(WindowHeight, 360, 2160),
            lowStageQuality = LowStageQuality,
            runBlurPercent = RunBlurPercent,
            hyperJumpBlurPercent = HyperJumpBlurPercent,
            language = Language,
            actionBufferFrames = ActionBufferFrames,
        };
        using var file = Godot.FileAccess.Open(Path, Godot.FileAccess.ModeFlags.Write);
        file?.StoreString(JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static GameSettings Load()
    {
        var settings = new GameSettings();
        if (!Godot.FileAccess.FileExists(Path))
            return settings;
        try
        {
            using var file = Godot.FileAccess.Open(Path, Godot.FileAccess.ModeFlags.Read);
            if (file is null)
                return settings;
            using var document = JsonDocument.Parse(file.GetAsText());
            JsonElement root = document.RootElement;
            settings.MasterVolume = ClampInt(root, "masterVolume", settings.MasterVolume, 0, 100);
            settings.BgmVolume = ClampInt(root, "bgmVolume", settings.BgmVolume, 0, 100);
            settings.SfxVolume = ClampInt(root, "sfxVolume", settings.SfxVolume, 0, 100);
            settings.RoundsToWin = ClampInt(root, "roundsToWin", settings.RoundsToWin, 1, 5);
            settings.MaxRounds = ClampInt(root, "maxRounds", settings.MaxRounds, 1, 9);
            settings.RoundTimeSeconds = ClampInt(root, "roundTimeSeconds", settings.RoundTimeSeconds, 30, 99);
            settings.AiDifficulty = ClampInt(root, "aiDifficulty", settings.AiDifficulty, 0, 3);
            settings.WindowWidth = ClampInt(root, "windowWidth", settings.WindowWidth, 640, 3840);
            settings.LowStageQuality = root.TryGetProperty("lowStageQuality", out var low) && low.ValueKind == JsonValueKind.True;
            settings.RunBlurPercent = ClampInt(root, "runBlurPercent", 0, 0, 100);
            settings.HyperJumpBlurPercent = ClampInt(root, "hyperJumpBlurPercent", 0, 0, 100);
            settings.WindowHeight = ClampInt(root, "windowHeight", settings.WindowHeight, 360, 2160);
            if (root.TryGetProperty("actionBufferFrames", out var buffer) && buffer.ValueKind == JsonValueKind.Number &&
                buffer.TryGetInt32(out int bufferFrames))
                settings.ActionBufferFrames = bufferFrames;
            if (root.TryGetProperty("language", out var language) && language.GetString() is { } lang &&
                lang is "zh_CN" or "en")
                settings.Language = lang;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            GD.PushWarning($"[GameSettings] ignoring invalid {Path}: {ex.Message}");
        }
        return settings;
    }

    private static int ClampInt(JsonElement root, string name, int fallback, int min, int max) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int parsed)
            ? Math.Clamp(parsed, min, max)
            : fallback;

    public void ResetDefaults()
    {
        MasterVolume = 80;
        BgmVolume = 65;
        SfxVolume = 80;
        RoundsToWin = 2;
        MaxRounds = 5;
        RoundTimeSeconds = 99;
        AiDifficulty = 1;
        WindowWidth = 1280;
        WindowHeight = 720;
        LowStageQuality = false;
        RunBlurPercent = 0;
        HyperJumpBlurPercent = 0;
        Language = "zh_CN";
        ActionBufferFrames = null;
    }
}
