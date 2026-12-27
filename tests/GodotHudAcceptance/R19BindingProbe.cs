using System.Text.Json;
using Godot;
using NewKOF;
using NewKOF.BattleCore.Presentation;

// Run with tools/R17/recheck_bindings.py. Exercise the production sprite loader
// on freshly imported PNGs without registering private assets in the project.
public partial class R19BindingProbe : Node
{
    public override void _Ready()
    {
        try
        {
            string directory = OS.GetCmdlineUserArgs().Single();
            foreach (string id in new[] { "rugal-2002", "kyo-orochi", "krizalid", "clone-zero-2000" })
                Verify(directory, id);
            GD.Print("R19_BINDINGS_PASS");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private static int Int(JsonElement e, string key) => e.GetProperty(key).GetInt32();

    private void Verify(string directory, string id)
    {
        string Read(string file) => Godot.FileAccess.GetFileAsString($"{directory}{id}/{file}.json");
        using var manifest = JsonDocument.Parse(Read("manifest"));
        var sprites = manifest.RootElement.GetProperty("sprites");
        var actions = manifest.RootElement.GetProperty("actions").EnumerateArray().ToLookup(a => Int(a, "action"));
        var binding = SpriteBinding.Parse(Read("binding"), id);
        var root = new Node2D();
        AddChild(root);
        var pages = new Dictionary<string, Texture2D>();
        var visual = MugenSpriteVisual.TryLoad(root, id, true, directory, path =>
        {
            using var image = Image.LoadFromFile(path);
            return pages[path] = ImageTexture.CreateFromImage(image);
        }) ?? throw new Exception(id);
        var sprite = root.GetChild<Sprite2D>(0);
        int samples = 0;
        foreach (var (name, clip) in binding.Clips)
        {
            if (!visual.HasClip(name)) throw new Exception($"{id} missing {name}");
            var action = actions[clip.Action].Single();
            var frames = action.GetProperty("frames");
            var ticks = new List<int>();
            var loopStart = action.GetProperty("loop_start");
            int repeatFrom = 0;
            for (int i = 0; i < frames.GetArrayLength(); i++)
            {
                if (loopStart.ValueKind == JsonValueKind.Number && loopStart.GetInt32() == i)
                    repeatFrom = ticks.Count;
                int duration = Int(frames[i], "time");
                ticks.AddRange(Enumerable.Repeat(i, duration == -1 ? 1 : duration));
                if (duration == -1) break;
            }
            bool inMove = name.StartsWith("move_", StringComparison.Ordinal);
            if (inMove && (!clip.MoveClock || clip.FrameSchedule == null || !ticks.SequenceEqual(clip.FrameSchedule)))
                throw new Exception($"{id} {name} move clock differs from AIR");
            // Observe wraparound or terminal hold after the entire first pass.
            ticks.Add(clip.Loop && Int(frames[ticks[^1]], "time") != -1 ? ticks[repeatFrom] : ticks[^1]);
            for (int t = 0; t < ticks.Count; t++)
            {
                var frame = frames[ticks[t]];
                var source = sprites[Int(frame, "sprite_index")];
                var r = source.GetProperty("region");
                var rect = new Rect2(Int(r, "x"), Int(r, "y"), Int(r, "w"), Int(r, "h"));
                string path = $"{directory}{id}/atlas-{Int(r, "page"):000}.png";
                string flip = frame.GetProperty("flip").GetString()!;
                Vector2 axis = new(Int(source, "origin_x"), Int(source, "origin_y"));
                foreach (int face in new[] { 1, -1 })
                {
                    var origin = new Vector2(face * Int(frame, "x"), Int(frame, "y"));
                    var transform = new Transform2D(new Vector2(flip.Contains('H') ? -face : face, 0),
                        new Vector2(0, flip.Contains('V') ? -1 : 1), Vector2.Zero);
                    transform.Origin = origin - transform * axis;
                    if (!visual.Apply(name, inMove ? 0 : t, inMove ? t : 0, inMove, face < 0)
                        || !sprite.Visible || sprite.Centered || !sprite.RegionEnabled || sprite.Offset != Vector2.Zero
                        || sprite.Texture != pages[path] || !new Rect2(Vector2.Zero, pages[path].GetSize()).Encloses(rect)
                        || sprite.RegionRect != rect || sprite.Transform != transform)
                        throw new Exception($"{id} {name} tick={t} face={face} expected {rect} {transform}, got {visual.DescribeBounds()}");
                    samples++;
                }
            }
        }
        GD.Print($"{id} clips={binding.Clips.Count} samples={samples}");
        visual.Dispose();
        root.QueueFree();
    }
}
