using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.Game;

public sealed class StageFrame
{
    public required string SpritePath { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    public int Time { get; init; }
    public bool FlipH { get; init; }
}

public sealed class StageLayer
{
    public required string Name { get; init; }
    public required string Type { get; init; }
    public int LayerNo { get; init; }
    public float StartX { get; init; }
    public float StartY { get; init; }
    public float DeltaX { get; init; }
    public float DeltaY { get; init; }
    public int TileX { get; init; }
    public int TileY { get; init; }
    public float SpacingX { get; init; }
    public float SpacingY { get; init; }
    public string Trans { get; init; } = "none";
    public float AlphaSource { get; init; } = 1f;
    public string? SpritePath { get; init; }
    public int Action { get; init; }
    public IReadOnlyList<StageFrame> Frames { get; init; } = Array.Empty<StageFrame>();
}

public sealed class StageCamera
{
    public float StartX { get; init; }
    public float StartY { get; init; }
    public float BoundLeft { get; init; } = -125;
    public float BoundRight { get; init; } = 125;
    public float BoundHigh { get; init; } = -25;
    public float BoundLow { get; init; }
    public float VerticalFollow { get; init; } = 0.2f;
    public float FloorTension { get; init; }
    public float Tension { get; init; } = 50;
}

/// <summary>Imported stage metadata plus the authoritative playfield bounds used by BattleCore.</summary>
public sealed class StageRuntime
{
    public const float WorldGroundY = 155f;
    public const float WorldCenterX = 160f;
    // 290-unit logical view: ground sits at 85% screen height (Wing framing), leaving the
    // lower band for the floor and the future power gauge.
    public const float WorldCenterY = 53.5f;

    public required string StageId { get; init; }
    public required string DisplayName { get; init; }
    public required string Category { get; init; }
    public required string Author { get; init; }
    public required string SourcePath { get; init; }
    public required float WorldScale { get; init; }
    public required int ZOffset { get; init; }
    public required StageCamera Camera { get; init; }
    public required IReadOnlyList<StageLayer> Layers { get; init; }
    public required StageDefinition Definition { get; init; }
    public required float StartHalfDistance { get; init; }
    public required string ThumbnailPath { get; init; }
    public required string BgmPath { get; init; }
    public required IReadOnlyList<string> Unsupported { get; init; }

    public float GroundShift => WorldGroundY - ZOffset * WorldScale;
    public float CameraMinX => WorldCenterX + Camera.BoundLeft * WorldScale;
    public float CameraMaxX => WorldCenterX + Camera.BoundRight * WorldScale;

    public StageDefinition CreateDefinition(FixedPoint minimumSeparation) => Definition;

    public static StageRuntime Load(string path)
    {
        using var access = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read)
            ?? throw new InvalidOperationException($"Cannot read stage: {path}");
        using var document = JsonDocument.Parse(access.GetAsText());
        JsonElement root = document.RootElement;
        if (root.GetProperty("schemaVersion").GetInt32() != 1)
            throw new InvalidOperationException($"Unsupported stage schema: {path}");
        float worldScale = (float)root.GetProperty("worldScale").GetDouble();
        JsonElement camera = root.GetProperty("camera");
        JsonElement play = root.GetProperty("playBounds");
        int jsonLeft = play.GetProperty("left").GetInt32();
        int jsonRight = play.GetProperty("right").GetInt32();
        int localWidth = root.GetProperty("localCoord")[0].GetInt32();
        JsonElement bounds = root.GetProperty("bounds");
        float screenLeft = (float)bounds.GetProperty("screenLeft").GetDouble() * worldScale;
        float screenRight = (float)bounds.GetProperty("screenRight").GetDouble() * worldScale;
        float halfWidth = localWidth * worldScale * 0.5f;
        float cameraLeft = (float)camera.GetProperty("boundLeft").GetDouble() * worldScale;
        float cameraRight = (float)camera.GetProperty("boundRight").GetDouble() * worldScale;
        // MUGEN 的 [Bound] 是「摄像机停住后画面边缘还能走多远」：
        // 玩家边界 = 摄像机边界 ∓ (画面半宽 − screenLeft/right)，不能用 camera bound 本身。
        int left = (int)MathF.Round(cameraLeft - (halfWidth - screenLeft));
        int right = (int)MathF.Round(cameraRight + (halfWidth - screenRight));
        if (left >= right)
        {
            left = jsonLeft;
            right = jsonRight;
        }
        if (left >= right)
            throw new InvalidOperationException($"{path}: invalid playBounds");
        var definition = new StageDefinition(
            FixedPoint.FromInt(left), FixedPoint.FromInt(right), FixedPoint.Zero, FixedPoint.FromInt(60));
        JsonElement player = root.GetProperty("player");
        float p1 = (float)player.GetProperty("p1StartX").GetDouble();
        float p2 = (float)player.GetProperty("p2StartX").GetDouble();
        float half = MathF.Max(30f, MathF.Min(MathF.Abs(p1), MathF.Abs(p2)) * worldScale);
        var layers = new List<StageLayer>();
        foreach (JsonElement layer in root.GetProperty("layers").EnumerateArray())
        {
            var frames = new List<StageFrame>();
            if (layer.TryGetProperty("frames", out var frameArray))
            {
                foreach (JsonElement frame in frameArray.EnumerateArray())
                {
                    frames.Add(new StageFrame
                    {
                        SpritePath = frame.GetProperty("sprite").GetString() ?? string.Empty,
                        X = frame.GetProperty("x").GetInt32(),
                        Y = frame.GetProperty("y").GetInt32(),
                        Time = frame.GetProperty("time").GetInt32(),
                        FlipH = frame.GetProperty("flip").GetInt32() != 0,
                    });
                }
            }
            JsonElement start = layer.GetProperty("start");
            JsonElement delta = layer.GetProperty("delta");
            JsonElement tile = layer.GetProperty("tile");
            JsonElement spacing = layer.GetProperty("tileSpacing");
            JsonElement alpha = layer.GetProperty("alpha");
            layers.Add(new StageLayer
            {
                Name = layer.GetProperty("name").GetString() ?? "bg",
                Type = layer.GetProperty("type").GetString() ?? "normal",
                LayerNo = layer.GetProperty("layer").GetInt32(),
                StartX = (float)start[0].GetDouble(),
                StartY = (float)start[1].GetDouble(),
                DeltaX = (float)delta[0].GetDouble(),
                DeltaY = (float)delta[1].GetDouble(),
                TileX = tile[0].GetInt32(),
                TileY = tile[1].GetInt32(),
                SpacingX = (float)spacing[0].GetDouble(),
                SpacingY = (float)spacing[1].GetDouble(),
                Trans = layer.GetProperty("trans").GetString() ?? "none",
                AlphaSource = Math.Clamp((float)alpha[0].GetDouble() / 256f, 0f, 1f),
                SpritePath = layer.TryGetProperty("sprite", out var sprite) ? sprite.GetString() : null,
                Action = layer.TryGetProperty("action", out var action) ? action.GetInt32() : 0,
                Frames = frames,
            });
        }
        var unsupported = new List<string>();
        if (root.TryGetProperty("unsupported", out var unsupportedJson))
            foreach (JsonElement item in unsupportedJson.EnumerateArray())
                unsupported.Add(item.GetString() ?? string.Empty);

        string stageId = root.GetProperty("stageId").GetString() ?? Path.GetFileNameWithoutExtension(path);
        string bgm = root.TryGetProperty("bgm", out var bgmJson) ? bgmJson.GetString() ?? string.Empty : string.Empty;
        string guessed = $"res://data/audio/bgm/{stageId}.wav";
        if (string.IsNullOrEmpty(bgm) && ResourceLoader.Exists(guessed))
            bgm = guessed;
        return new StageRuntime
        {
            StageId = stageId,
            DisplayName = root.GetProperty("displayName").GetString() ?? stageId,
            Category = root.TryGetProperty("category", out var category)
                ? category.GetString() ?? "competitive" : "competitive",
            Author = root.GetProperty("author").GetString() ?? string.Empty,
            SourcePath = root.GetProperty("source").GetString() ?? path,
            WorldScale = worldScale,
            ZOffset = root.GetProperty("zOffset").GetInt32(),
            Camera = new StageCamera
            {
                StartX = (float)camera.GetProperty("startX").GetDouble(),
                StartY = (float)camera.GetProperty("startY").GetDouble(),
                BoundLeft = (float)camera.GetProperty("boundLeft").GetDouble(),
                BoundRight = (float)camera.GetProperty("boundRight").GetDouble(),
                BoundHigh = (float)camera.GetProperty("boundHigh").GetDouble(),
                BoundLow = (float)camera.GetProperty("boundLow").GetDouble(),
                VerticalFollow = (float)camera.GetProperty("verticalFollow").GetDouble(),
                FloorTension = (float)camera.GetProperty("floorTension").GetDouble(),
                Tension = (float)camera.GetProperty("tension").GetDouble(),
            },
            Layers = layers,
            Definition = definition,
            StartHalfDistance = half,
            ThumbnailPath = root.TryGetProperty("thumbnail", out var thumb) ? thumb.GetString() ?? string.Empty : string.Empty,
            BgmPath = bgm,
            Unsupported = unsupported,
        };
    }
}

public static class StageCatalog
{
    public static IReadOnlyList<StageRuntime> Load(string directory = "res://data/stages")
    {
        string[] files = DirAccess.GetFilesAt(directory)
            .Where(name => name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        if (files.Length == 0)
            throw new InvalidOperationException($"No stage JSON under {directory}");
        return files.Select(name => StageRuntime.Load($"{directory}/{name}")).ToArray();
    }
}
