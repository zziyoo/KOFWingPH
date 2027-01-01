using System.Text.Json;
using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Presentation;
using NewKOF.Game;

namespace NewKOF;

internal sealed partial class MugenSpriteVisual
{
    /// <summary>An already validated template and resident atlas pages. No external file reads during a bout.</summary>
    internal sealed class PackVisual
    {
        private readonly SpriteTemplate _template;
        private readonly string _directory;
        private readonly Dictionary<string, Texture2D> _textures;
        internal int? AirTechFrames { get; }

        internal PackVisual(PackFiles files, PackAssets assets, string directory, string visualId, FighterDefinition fighter)
        {
            string prefix = directory + "/";
            _directory = files.Key(prefix);
            _textures = assets.Textures;
            JsonElement root = files.Json(prefix + "manifest.json");
            JsonElement map = files.Json(prefix + "binding.json");
            PackFiles.Fields(root, "format", "importer", "character", "sources", "options", "diagnostics",
                "sourceAirSelection", "sourceSffSelection", "paletteSelection", "localcoord", "sprites", "actions");
            PackFiles.Fields(map, "schemaVersion", "visualId", "scale", "offsetX", "offsetY", "fallback", "clips",
                "moves", "moveTimelines", "effects", "moveSounds", "hitReactions", "states");
            if ((root.TryGetProperty("format", out var format) && format.GetInt32() != 1) ||
                PackFiles.Identifier(map, "visualId") != visualId ||
                root.GetProperty("sprites").GetArrayLength() is < 1 or > 16384 ||
                root.GetProperty("actions").GetArrayLength() is < 1 or > 4096)
                throw new InvalidDataException("Invalid visual identity or manifest size");
            foreach (var action in root.GetProperty("actions").EnumerateArray())
                PackFiles.Fields(action, "action", "name", "frames", "loop_start", "collisions");
            foreach (var entry in map.GetProperty("clips").EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(entry.Name) || entry.Name.Length > 128 || entry.Name.Any(char.IsControl))
                    throw new InvalidDataException("Invalid clip name");
                if (entry.Value.ValueKind == JsonValueKind.Object)
                    PackFiles.Fields(entry.Value, "action", "clock", "startTick", "firstFrame", "lastFrame", "loop",
                        "frameSchedule", "offsetX", "offsetY", "silhouetteColor", "layer");
            }
            ValidateEvents(map, "effects", "tick", "clip", "offsetX", "offsetY", "scale", "alpha", "layer", "duration",
                "additive", "sound", "followOwner", "bindTicks");
            ValidateEvents(map, "moveSounds", "tick", "sound", "original", "volumeDb", "channel");
            var manifest = ParseManifest(root, strict: true);
            var binding = SpriteBinding.Parse(map.GetRawText(), visualId, name => assets.Audio(name, sample: true));
            if (binding.Clips.Count is < 1 or > 2048 || !binding.Clips.ContainsKey("idle"))
                throw new InvalidDataException("Expected idle clip and at most 2048 clips");

            var identities = new HashSet<(int Group, int Image)>();
            for (int i = 0; i < manifest.Sprites.Length; i++)
            {
                var sprite = manifest.Sprites[i];
                PackFiles.Fields(sprite, "index", "group", "image", "origin_x", "origin_y", "link", "same_palette",
                    "region", "opaqueBounds");
                int group = sprite.GetProperty("group").GetInt32(), image = sprite.GetProperty("image").GetInt32();
                if (group < 0 || image < 0 || !identities.Add((group, image)) ||
                    (sprite.TryGetProperty("index", out var declared) && declared.GetInt32() != i))
                    throw new InvalidDataException("Invalid or ambiguous sprite identity");
                Coord(sprite, "origin_x");
                Coord(sprite, "origin_y");
                JsonElement region = sprite.GetProperty("region");
                PackFiles.Fields(region, "page", "x", "y", "w", "h");
                int page = region.GetProperty("page").GetInt32();
                if (page is < 0 or > 255) throw new InvalidDataException("Invalid atlas index");
                var texture = _textures[assets.Texture($"{prefix}atlas-{page:000}.png")];
                Region(region, texture.GetWidth(), texture.GetHeight());
                if (sprite.TryGetProperty("opaqueBounds", out var bounds) && bounds.ValueKind != JsonValueKind.Null)
                    Region(bounds, region.GetProperty("w").GetInt32(), region.GetProperty("h").GetInt32());
            }
            foreach (var action in manifest.Actions.Values)
            {
                if (action.Ambiguous) throw new InvalidDataException("Duplicate AIR action");
                foreach (var frame in action.Frames)
                {
                    PackFiles.Fields(frame, "group", "image", "sprite_index", "x", "y", "time", "flip");
                    Coord(frame, "x");
                    Coord(frame, "y");
                    if (frame.GetProperty("time").GetInt32() is < -1 or > 36000 ||
                        frame.GetProperty("flip").GetString() is not ("" or "H" or "V" or "HV" or "VH"))
                        throw new InvalidDataException("Invalid AIR timing or flip");
                    int group = frame.GetProperty("group").GetInt32(), image = frame.GetProperty("image").GetInt32();
                    var index = frame.GetProperty("sprite_index");
                    if (index.ValueKind == JsonValueKind.Null && (group < 0 || image < 0)) continue;
                    if (!index.TryGetInt32(out int i) || i < 0 || i >= manifest.Sprites.Length ||
                        manifest.Sprites[i].GetProperty("group").GetInt32() != group ||
                        manifest.Sprites[i].GetProperty("image").GetInt32() != image)
                        throw new InvalidDataException("Missing or mismatched AIR sprite");
                }
            }
            int boundFrames = 0;
            foreach (var (key, clip) in binding.Clips)
            {
                if (!manifest.Actions.TryGetValue(clip.Action, out var action) ||
                    (boundFrames += action.Frames.Length) > 131072)
                    throw new InvalidDataException($"Missing or excessive bound frames: {key}");
                var timeline = CreateClipTimeline(clip, action);
                if (key == "idle" && action.Frames[clip.FrameAt(timeline, clip.StartTick, action.Frames.Length)]
                    .GetProperty("sprite_index").ValueKind == JsonValueKind.Null)
                    throw new InvalidDataException("Idle clip starts with a missing sprite");
                if (key == AirTechPose.AuthoredSpriteClip) AirTechFrames = clip.FirstPassFrames(timeline);
            }
            foreach (string table in new[] { "moves", "moveTimelines", "effects", "moveSounds" })
                if (map.TryGetProperty(table, out var entries))
                    foreach (var move in entries.EnumerateObject())
                        if (!fighter.Moves.Any(m => m.MoveId == move.Name))
                            throw new InvalidDataException($"Unknown move in {table}: {move.Name}");
            foreach (var move in fighter.Moves)
            {
                foreach (string phase in new[] { "Startup", "Active", "Recovery" })
                    if (binding.ResolveClip("", move.MoveId, phase) == "")
                        throw new InvalidDataException($"Missing {move.MoveId}/{phase} animation");
                foreach (var projectile in move.Projectiles)
                    if (!binding.Clips.ContainsKey("projectile_" + projectile.ProjectileTypeId))
                        throw new InvalidDataException($"Missing projectile clip: {projectile.ProjectileTypeId}");
            }
            _template = new SpriteTemplate(320f / manifest.Localcoord, binding, manifest.Actions, manifest.Sprites, manifest.Sources);
        }

        private static void ValidateEvents(JsonElement map, string name, params string[] allowed)
        {
            if (!map.TryGetProperty(name, out var table)) return;
            foreach (var row in table.EnumerateObject())
                foreach (var entry in row.Value.EnumerateArray())
                    PackFiles.Fields(entry, allowed);
        }

        private static void Coord(JsonElement item, string name)
        {
            if (item.GetProperty(name).GetInt32() is < -16384 or > 16384)
                throw new InvalidDataException($"Invalid sprite coordinate: {name}");
        }

        private static void Region(JsonElement region, int width, int height)
        {
            int x = region.GetProperty("x").GetInt32(), y = region.GetProperty("y").GetInt32();
            int w = region.GetProperty("w").GetInt32(), h = region.GetProperty("h").GetInt32();
            if (x < 0 || y < 0 || w <= 0 || h <= 0 || x > width - w || y > height - h)
                throw new InvalidDataException("Atlas region out of bounds");
        }

        internal MugenSpriteVisual Create(Node2D root) => new(root, _directory, _template.Scale, _template.Binding,
            _template.Actions, _template.Sprites, _template.Sources, path => _textures.GetValueOrDefault(path));
    }
}
