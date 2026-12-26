// dotnet build NewKOF.csproj -p:NewKofPaletteAcceptance=true
// godot --path . res://tests/GodotPaletteAcceptance/PaletteRenderProbe.tscn -- --gpu-pixels
// Also runs with --headless if --gpu-pixels is omitted. Requires the local character packs.
using System.Text.Json;
using Godot;
using NewKOF;
using File = Godot.FileAccess;

public partial class PaletteRenderProbe : Node
{
    public override async void _Ready()
    {
        try
        {
            bool gpu = OS.GetCmdlineUserArgs().Contains("--gpu-pixels");
            Require(!gpu || DisplayServer.GetName() != "headless", "GPU probe needs a display");
            CheckSharedIndices();
            foreach (string id in new[] { "terry98-mvp-d-default", "terry98-mvp-d-mode2" })
            {
                string directory = $"res://data/characters/{id}/";
                var asset = PaletteAsset.Read(id, File.GetFileAsBytes($"res://data/palettes/{id}.json"),
                    File.GetSha256(directory + "manifest.json"),
                    PaletteAsset.JsonDigest(File.GetFileAsBytes(directory + "binding.json")));
                Require(SpritePalette.VerifyAtlas(id, asset.AtlasSha256), "atlas digest");
                var invalid = new Dictionary<int, string>(asset.AtlasSha256) { [0] = new string('0', 64) };
                Require(!SpritePalette.VerifyAtlas(id, invalid), "reject stale atlas");
                CheckRegions(asset, directory);
                if (gpu) await CheckViewport(asset);
            }
            GD.Print($"PALETTE_RENDER_PASS gpu={gpu}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError("PALETTE_RENDER_FAIL " + ex);
            GetTree().Quit(1);
        }
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    // Original fixture: two domains reference the SAME cell and source colours.
    // Swapping to another source colour must not cascade. Preserve partial alpha.
    private static void CheckSharedIndices()
    {
        byte[] pixels = [16,32,48,255, 48,64,80,171, 16,32,48,0, 99,99,99,255];
        using var image = Image.CreateFromData(4, 1, false, Image.Format.Rgba8, pixels);
        using var texture = ImageTexture.CreateFromImage(image);
        var atlas = new Dictionary<int, string>
        {
            [0] = PaletteAsset.Digest([16,32,48,255, 48,64,80,171, 0,0,0,0, 99,99,99,255])
        };
        var colors = new Dictionary<int, int> { [1] = 0x102030, [2] = 0x304050 };
        var banks = new PaletteBank[] { new("a", false, colors, [0], [], ""), new("b", true, colors, [0], [], "") };
        var edits = new PalettePreset("fixture", new()
        {
            [new("a", 1)] = 0x304050, [new("a", 2)] = 0x102030, [new("b", 1)] = 0x203040
        });
        var palette = new SpritePalette("fixture", banks, edits.ByBank(), atlas);
        var body = ReadLookup(palette.Lookup(false, 0, 0, texture)!);
        var effect = ReadLookup(palette.Lookup(true, 0, 0, texture)!);
        Require(body[0x102030] == 0x304050 && body[0x304050] == 0x102030, "body LUT");
        Require(effect[0x102030] == 0x203040 && effect.Count == 1, "FX LUT");
        Require(palette.Lookup(false, 1, 0, texture) is null, "unknown sprite");
        using var original = texture.GetImage();
        Require(original.GetData().SequenceEqual(pixels), "source mutated");
    }

    private static Dictionary<int, int> ReadLookup(Texture2D texture)
    {
        using var image = texture.GetImage();
        var data = image.GetData();
        int Rgb(int i) => data[i] << 16 | data[i + 1] << 8 | data[i + 2];
        var table = new Dictionary<int, int>();
        for (int i = 0; i < data.Length / 2; i += 4)
        {
            Require(i == 0 || Rgb(i - 4) < Rgb(i), "LUT order");
            table.Add(Rgb(i), Rgb(i + data.Length / 2));
        }
        return table;
    }

    private static SpritePalette Replace(PaletteAsset asset, int mask, bool? fx = null)
    {
        var edits = new PalettePreset("probe", new());
        foreach (var bank in asset.Banks.Where(b => !fx.HasValue || b.Effect == fx.Value))
            foreach (int index in bank.Groups.SelectMany(g => g.Indices))
                edits.Changes.Add(new(bank.Id, index), bank.Colors[index] ^ mask);
        return new SpritePalette(asset.VisualId, asset.Banks, edits.ByBank(), asset.AtlasSha256);
    }

    private static void CheckRegions(PaletteAsset asset, string directory)
    {
        using var manifest = JsonDocument.Parse(File.GetFileAsString(directory + "manifest.json"));
        var sprites = manifest.RootElement.GetProperty("sprites").EnumerateArray().ToArray();
        const int mask = 0x73ab45;
        var palette = Replace(asset, mask);
        int total = 0, changed = 0, transparent = 0, cells = 0;
        foreach (int page in asset.AtlasSha256.Keys)
        {
            var atlas = ResourceLoader.Load<Texture2D>($"{directory}atlas-{page:000}.png");
            using var source = atlas.GetImage();
            foreach (var bank in asset.Banks)
            {
                var targets = bank.Groups.SelectMany(g => g.Indices).Select(i => bank.Colors[i]).ToHashSet();
                foreach (int index in bank.Sprites)
                {
                    var r = sprites[index].GetProperty("region");
                    if (r.GetProperty("page").GetInt32() != page) continue;
                    int w = r.GetProperty("w").GetInt32(), h = r.GetProperty("h").GetInt32();
                    var rect = new Rect2I(r.GetProperty("x").GetInt32(), r.GetProperty("y").GetInt32(), w, h);
                    using var region = source.GetRegion(rect);
                    var table = ReadLookup(palette.Lookup(bank.Effect, index, page, atlas)!);
                    var expected = region.GetData();
                    cells++;
                    for (int i = 0; i < expected.Length; i += 4)
                    {
                        total++;
                        int rgb = expected[i] << 16 | expected[i + 1] << 8 | expected[i + 2];
                        int actual = expected[i + 3] == 0 ? rgb : table.GetValueOrDefault(rgb, rgb);
                        if (expected[i + 3] == 0) transparent++;
                        else if (targets.Contains(rgb)) { rgb ^= mask; changed++; }
                        if (actual != rgb)
                            throw new InvalidOperationException($"Unexpected pixel {asset.VisualId} {bank.Id} sprite={index} byte={i}");
                    }
                }
            }
        }
        Require(cells == asset.Banks.Sum(b => b.Sprites.Length) && changed > 0 && transparent > 0, "coverage");
        GD.Print($"[PalettePixels] {asset.VisualId} cells={cells} pixels={total} recolored={changed} transparent={transparent}");
    }

    private async Task CheckViewport(PaletteAsset asset)
    {
        var view = new SubViewport
        {
            Size = new(640, 512), TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(view);
        var root = new Node2D { Position = new(320, 350), Scale = Vector2.One * 2.5f };
        view.AddChild(root);
        var first = MugenSpriteVisual.TryLoad(root, asset.VisualId)!;
        var second = MugenSpriteVisual.TryLoad(root, asset.VisualId)!;
        var effect = first.CreateCompanion(root);
        var additive = first.CreateCompanion(root, additive: true);
        var body = Replace(asset, 0x63c045, false);
        var spark = Replace(asset, 0x89caac, true);
        second.SetPalette(Replace(asset, 0x11abc1));
        async Task<byte[]> Read()
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var screenshot = view.GetTexture().GetImage();
            return screenshot.GetData();
        }
        async Task<byte[]> Capture(MugenSpriteVisual actor, string clip, int tick)
        {
            first.Hide(); second.Hide(); effect.Hide(); additive.Hide();
            Require(actor.HasClip(clip) && actor.Apply(clip, tick, 0, false, false), clip);
            return await Read();
        }
        foreach (var (clip, tick, fx) in new[] { ("idle", 0, false), ("state200", 4, false), ("hurt", 1, false),
            ("r18bBurnFlame", 2, true), (asset.Banks.First(b => b.Id == "wave").Clip, 3, true) })
        {
            var actor = fx ? effect : first;
            first.SetPalette(null);
            byte[] before = await Capture(actor, clip, tick);
            first.SetPalette(fx ? body : spark);
            Require(before.SequenceEqual(await Capture(actor, clip, tick)), "cross-domain leak " + clip);
            first.SetPalette(fx ? spark : body);
            byte[] after = await Capture(actor, clip, tick);
            Require(!before.SequenceEqual(after), "unchanged " + clip);
            var bank = asset.Banks.Single(b => fx ? b.Clip == clip : !b.Effect);
            var targets = bank.Groups.SelectMany(g => g.Indices).Select(i => bank.Colors[i]).ToHashSet();
            for (int i = 0; i < before.Length; i += 4)
            {
                if (before[i + 3] != after[i + 3]) throw new InvalidOperationException("alpha changed " + clip);
                if (before[i + 3] == 0) continue;
                int rgb = before[i] << 16 | before[i + 1] << 8 | before[i + 2];
                int expected = targets.Contains(rgb) ? rgb ^ (fx ? 0x89caac : 0x63c045) : rgb;
                int actual = after[i] << 16 | after[i + 1] << 8 | after[i + 2];
                if (expected != actual) throw new InvalidOperationException($"GPU {clip} pixel={i / 4} source={rgb:x6} expected={expected:x6} actual={actual:x6}");
            }
            if (clip == "idle")
            {
                first.SetFlash(true);
                byte[] flash = await Capture(first, clip, tick);
                for (int i = 0; i < flash.Length; i += 4)
                    if (flash[i + 3] != 0)
                        Require(flash[i] == 255 && flash[i + 1] == 255 && flash[i + 2] == 255, "white hit flash");
                var trail = new Node2D();
                root.AddChild(trail);
                Require(first.CaptureSnapshot(trail), "afterimage");
                trail.Hide();
                first.SetFlash(false);
                first.SetMaxBlink(true);
                Require(!after.SequenceEqual(await Capture(first, clip, tick)), "MAX blink");
                first.SetMaxBlink(false);
                first.SetPalette(Replace(asset, 0x87fa77));
                await Capture(first, clip, tick);
                first.Hide();
                trail.Show();
                Require(after.SequenceEqual(await Read()), "detached afterimage must keep its own palette");
                trail.Hide();
                trail.QueueFree();
            }
            if (!fx)
            {
                var other = await Capture(second, clip, tick);
                Require(!other.SequenceEqual(after) && !other.SequenceEqual(before), "seat leak " + clip);
            }
            first.SetPalette(null);
            Require(before.SequenceEqual(await Capture(actor, clip, tick)), "reset " + clip);
            GD.Print($"[PaletteGPU] {asset.VisualId} {clip} tick={tick} RGB, alpha and reset exact");
        }
        byte[] normal = await Capture(additive, "buster_shock", 4);
        first.SetPalette(body);
        Require(normal.SequenceEqual(await Capture(additive, "buster_shock", 4)), "additive isolation");
        first.SetPalette(spark);
        Require(!normal.SequenceEqual(await Capture(additive, "buster_shock", 4)), "additive palette");
        first.SetPalette(null);
        Require(normal.SequenceEqual(await Capture(additive, "buster_shock", 4)), "additive reset");
        GD.Print($"[PaletteGPU] {asset.VisualId} scale=2.5 seats, flash, blink, ghost, additive PASS");
        view.QueueFree();
    }
}
