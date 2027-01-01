using System.Text.Json;
using static NewKOF.Game.PackFiles;

namespace NewKOF.Game;

/// <summary>Validate the data-only 2D subset, then use the same arena and layer parser as res://.</summary>
internal static class PackStage
{
    internal static StageRuntime Load(PackFiles files, PackAssets assets, string name)
    {
        JsonElement root = files.Json(name);
        Fields(root, "schemaVersion", "stageId", "displayName", "category", "author", "training",
            "localCoord", "worldScale", "zOffset", "camera", "player", "playBounds", "layers", "thumbnail", "bgm",
            "name", "source", "sourceSha256", "sffSha256", "bounds", "startZoom", "unsupported", "bgmSource", "importedBitmap");
        if (L10n.Translations("stage." + Identifier(root, "stageId")).Any())
            throw new InvalidDataException("Reserved stage translation key");
        Text(root, "displayName", 48);
        Text(root, "author");
        Text(root, "thumbnail", 180);
        if (root.TryGetProperty("bgm", out _)) Text(root, "bgm", 180);
        if (Text(root, "category", fallback: "competitive") is not ("competitive" or "training") ||
            (root.TryGetProperty("training", out var training) && training.ValueKind is not (JsonValueKind.True or JsonValueKind.False)))
            throw new InvalidDataException("Invalid stage category/training");
        var local = Pair(root, "localCoord");
        int width = Integer(local[0], 1, 8192);
        Integer(local[1], 1, 8192);
        float scale = Number(root.GetProperty("worldScale"), 0.03125f, 16);
        Integer(root.GetProperty("zOffset"), -8192, 8192);
        var play = root.GetProperty("playBounds");
        Fields(play, "left", "right");
        Integer(play.GetProperty("left"), -8192, -1);
        Integer(play.GetProperty("right"), 1, 8192);
        var cam = root.GetProperty("camera");
        Fields(cam, "startX", "startY", "boundLeft", "boundRight", "boundHigh", "boundLow", "verticalFollow", "floorTension", "tension");
        foreach (var field in cam.EnumerateObject()) Number(field.Value);
        float left = Number(cam.GetProperty("boundLeft"), -8192, 0);
        float right = Number(cam.GetProperty("boundRight"), 0, 8192);
        Number(cam.GetProperty("startX"), left, right);
        Number(cam.GetProperty("verticalFollow"), 0, 1);
        Number(cam.GetProperty("floorTension"), 0);
        Number(cam.GetProperty("tension"), 0);
        var player = root.GetProperty("player");
        Fields(player, "p1StartX", "p2StartX", "p1StartY", "p2StartY", "p1Facing", "p2Facing");
        float p1 = Number(player.GetProperty("p1StartX"), -8192, -1);
        float p2 = Number(player.GetProperty("p2StartX"), 1, 8192);
        if (cam.GetProperty("boundHigh").GetSingle() > cam.GetProperty("boundLow").GetSingle() ||
            (right - left + width) * scale > 8192 || width * scale < 160 ||
            p1 < left - width * .5f || p2 > right + width * .5f || Math.Min(-p1, p2) * scale < 30)
            throw new InvalidDataException("Invalid stage camera or spawn bounds");

        var layers = root.GetProperty("layers");
        if (layers.GetArrayLength() is < 1 or > 64) throw new InvalidDataException("Invalid stage layer count");
        int frames = 0;
        foreach (var layer in layers.EnumerateArray())
        {
            Fields(layer, "name", "type", "layer", "start", "delta", "tile", "tileSpacing", "trans", "alpha",
                "sprite", "action", "frames", "mask", "overlaySource");
            if (Text(layer, "name").IndexOfAny(['.', ':', '@', '/', '"', '%', '\\']) >= 0)
                throw new InvalidDataException("Invalid layer node name");
            Integer(layer.GetProperty("layer"), -10, 10);
            foreach (string pair in new[] { "start", "delta", "tileSpacing", "tile", "alpha" })
                foreach (var value in Pair(layer, pair).EnumerateArray())
                {
                    if (pair == "tile") Integer(value, 0, 1);
                    else if (pair == "alpha") Integer(value, 0, 256);
                    else Number(value);
                }
            if (Text(layer, "trans") is not ("none" or "add" or "add1" or "addalpha" or "sub"))
                throw new InvalidDataException("Invalid stage blend mode");
            bool animated = Text(layer, "type") switch
            {
                "normal" or "parallax" => false, "anim" => true,
                _ => throw new InvalidDataException("Invalid stage layer type")
            };
            if (animated == layer.TryGetProperty("sprite", out _) ||
                animated != layer.TryGetProperty("frames", out var list))
                throw new InvalidDataException("Expected exactly one layer sprite or animation");
            if (!animated) continue;
            if (list.GetArrayLength() == 0 || (frames += list.GetArrayLength()) > 2048)
                throw new InvalidDataException("Invalid stage animation size");
            foreach (var frame in list.EnumerateArray())
            {
                Fields(frame, "sprite", "x", "y", "time", "flip", "blend");
                Integer(frame.GetProperty("time"), 1, 36000);
                Integer(frame.GetProperty("flip"), 0, 1);
                Integer(frame.GetProperty("x"), -8192, 8192);
                Integer(frame.GetProperty("y"), -8192, 8192);
            }
        }
        return StageRuntime.Parse(root, files.Key(name), assets);
    }

    private static JsonElement Pair(JsonElement item, string name)
    {
        var pair = item.GetProperty(name);
        return pair.GetArrayLength() == 2 ? pair : throw new InvalidDataException($"Expected pair: {name}");
    }

    private static float Number(JsonElement item, float min = -8192, float max = 8192)
    {
        float n = item.GetSingle();
        return float.IsFinite(n) && n >= min && n <= max ? n : throw new InvalidDataException("Stage value out of range");
    }

    private static int Integer(JsonElement item, int min, int max)
    {
        int n = item.GetInt32();
        return n >= min && n <= max ? n : throw new InvalidDataException("Stage integer out of range");
    }
}
