using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.BattleCore.Adaptive;

/// <summary>Headless counterpart of StageRuntime.Load. Read only the stage geometry, never textures.</summary>
public sealed record ArenaStage(string Id, StageDefinition Bounds, FixedPoint StartHalfDistance)
{
    public static ArenaStage Galaxy { get; } =
        new("wing-galaxy", StageDefinition.CreatePlayerArena(-380, 380, 60, true), 70);

    public static ArenaStage Load(string root, string stageFile)
    {
        if (Path.GetFileName(stageFile) != stageFile || !stageFile.EndsWith(".json", StringComparison.Ordinal))
            throw new ArgumentException("Expected a stage JSON file name.", nameof(stageFile));
        using var file = File.OpenRead(Path.Combine(root, "data", "stages", stageFile));
        using var json = JsonDocument.Parse(file);
        var stage = json.RootElement;
        if (stage.GetProperty("schemaVersion").GetInt32() != 1)
            throw new InvalidDataException("Unsupported arena stage schema.");
        string id = stage.GetProperty("stageId").GetString()!;
        float scale = stage.GetProperty("worldScale").GetSingle();
        float halfWidth = stage.GetProperty("localCoord")[0].GetInt32() * scale * .5f;
        var camera = stage.GetProperty("camera");
        int left = (int)MathF.Round(camera.GetProperty("boundLeft").GetSingle() * scale - halfWidth);
        int right = (int)MathF.Round(camera.GetProperty("boundRight").GetSingle() * scale + halfWidth);
        if (left >= right)
        {
            var bounds = stage.GetProperty("playBounds");
            left = bounds.GetProperty("left").GetInt32();
            right = bounds.GetProperty("right").GetInt32();
        }
        var player = stage.GetProperty("player");
        float half = MathF.Max(30, MathF.Min(MathF.Abs(player.GetProperty("p1StartX").GetSingle()),
            MathF.Abs(player.GetProperty("p2StartX").GetSingle())) * scale);
        return new(id, StageDefinition.CreatePlayerArena(left, right, 60, id != "interactive-training"),
            FixedPoint.FromRaw((long)(half * FixedPoint.Scale)));
    }
}

public sealed partial class TrainingArena
{
    /// <summary>Use the installed public roster. A package never supplies a fighter file or path.</summary>
    public static FightRoster Load(string root, string? p1 = null, string? p2 = null, Action<string>? onP1Loaded = null)
    {
        using var manifest = File.OpenRead(Path.Combine(root, "data", "roster.json"));
        using var roster = JsonDocument.Parse(manifest);
        if (roster.RootElement.GetProperty("schemaVersion").GetInt32() != 1)
            throw new InvalidDataException("Unsupported roster schema.");
        var entries = roster.RootElement.GetProperty("characters").EnumerateArray()
            .Where(e => !e.TryGetProperty("hidden", out var hidden) || !hidden.GetBoolean())
            .ToDictionary(e => e.GetProperty("fighterId").GetString()!, StringComparer.Ordinal);

        (FighterDefinition Definition, int? AirTech) Resolve(string id)
        {
            if (!entries.TryGetValue(id, out var entry))
                throw new InvalidDataException($"No released character with fighterId '{id}'.");
            string path = entry.GetProperty("fighterPath").GetString()!;
            if (!path.StartsWith("res://data/", StringComparison.Ordinal) || path.Contains(".."))
                throw new InvalidDataException("Invalid roster fighterPath.");
            string json = File.ReadAllText(Path.Combine(root, path["res://".Length..]));
            var fighter = FighterDataLoader.LoadDocument(json, path).Definition;
            if (fighter.FighterId != id) throw new InvalidDataException("Fighter ID differs from roster.");
            if (id == p1) onP1Loaded?.Invoke(json);
            return (fighter, AirTechFrames(root, entry.GetProperty("visualId").GetString() ?? id));
        }

        p1 ??= entries.Keys.First();
        p2 ??= p1;
        var first = Resolve(p1);
        var second = p1 == p2 ? first : Resolve(p2);
        return new FightRoster(first.Definition, second.Definition, usePlayerRecoveryRules: true,
            p1AirTechAnimationFrames: first.AirTech, p2AirTechAnimationFrames: second.AirTech);
    }

    // Match MugenSpriteVisual.ReadAutomaticAirTechFrames even when locally installed art provides
    // a non-default AIR duration. In a clean code checkout the same no-art fallback applies.
    private static int? AirTechFrames(string root, string visualId)
    {
        if (!SpriteBinding.ValidId(visualId)) return null;
        try { return ReadAirTechFrames(root, visualId); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException
            or ArgumentException or OverflowException or FormatException or IOException or UnauthorizedAccessException)
        {
            // Match the live visual adapter if the optional local template is invalid.
            return null;
        }
    }

    private static int? ReadAirTechFrames(string root, string visualId)
    {
        foreach (string directory in new[] { "characters", "imported-characters" })
        {
            string path = Path.Combine(root, "data", directory, visualId);
            string binding = Path.Combine(path, "binding.json");
            string manifest = Path.Combine(path, "manifest.json");
            if (!File.Exists(binding) || !File.Exists(manifest)) continue;
            var clips = SpriteBinding.Parse(File.ReadAllText(binding), visualId).Clips;
            if (!clips.TryGetValue(AirTechPose.AuthoredSpriteClip, out var clip)) return null;
            using var stream = File.OpenRead(manifest);
            using var data = JsonDocument.Parse(stream);
            foreach (var action in data.RootElement.GetProperty("actions").EnumerateArray())
            {
                if (action.GetProperty("action").GetInt32() != clip.Action) continue;
                var frames = action.GetProperty("frames");
                if (frames.GetArrayLength() == 0) continue;
                if (clip.FrameSchedule?.Any(i => i >= frames.GetArrayLength()) == true) return null;
                var start = action.GetProperty("loop_start");
                int loop = start.ValueKind == JsonValueKind.Null ? 0 : start.GetInt32();
                var times = frames.EnumerateArray().Select(f => f.GetProperty("time").GetInt32());
                return clip.FirstPassFrames(new SpriteTimeline(times, loop < frames.GetArrayLength() ? loop : 0,
                    clip.Loop, clip.FirstFrame, clip.LastFrame));
            }
            return null;
        }
        return null;
    }
}
