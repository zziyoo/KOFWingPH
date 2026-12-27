using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.State;
using System.Security.Cryptography;
using System.Text.Json;
using File = System.IO.File;

namespace NewKOF;

/// <summary>Opt-in GPU readback. No packaged roster, imported texture cache or native engine.</summary>
public partial class BirthRender : Node
{
    static string Work => System.Environment.GetEnvironmentVariable("Q7_EVIDENCE")!.Replace('\\', '/');
    static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }

    public override async void _Ready()
    {
        try { await Run(); GetTree().Quit(); }
        catch (Exception error) { GD.PushError("Q7_BIRTH_FAIL " + error); GetTree().Quit(1); }
    }

    static string Digest(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
    readonly Dictionary<string, Texture2D> _pages = new();
    Texture2D Texture(string path)
    {
        if (!_pages.TryGetValue(path, out var texture))
        {
            using var img = Image.LoadFromFile(path);
            Require(img is not null && !img.IsEmpty(), "no actual PNG");
            texture = ImageTexture.CreateFromImage(img);
            _pages.Add(path, texture);
        }
        return texture;
    }

    MugenSpriteVisual Source(int slot)
    {
        var root = new Node2D { Visible = false };
        AddChild(root);
        return MugenSpriteVisual.TryLoad(root, "terry98", true, $"{Work}/{slot}/art/", Texture)
            ?? throw new InvalidOperationException("missing original atlas/binding");
    }

    static SourceObjectPlan Plan(int slot, int seat)
    {
        string Input(string name) => File.ReadAllText($"{Work}/{slot}/{name}");
        var fighter = FighterDataLoader.Load(Input("fighter.json"));
        var doc = new SourceObjectPlanDocument(fighter, Input("unlinked.json"), "real object programs");
        return SourceObjectPlanLoader.Load(seat == 0 ? doc : null, seat == 1 ? doc : null)!
            .ForRoster(new FightRoster(fighter, fighter));
    }

    async Task Run()
    {
        var view = new SubViewport { Size = new Vector2I(128, 128), TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(view);
        var layer = new SourceObjectVisualLayer();
        view.AddChild(layer);
        var art = new[] { 1, 2, 4, 12 }.ToDictionary(s => s, Source);
        var visible = new Dictionary<(int Slot, int Group, int Image, int Face), string>();
        int frames = 0, mismatches = 0, gpuReads = 0, passes = 0;
        using var cases = JsonDocument.Parse(File.ReadAllBytes($"{Work}/streams.json"));
        foreach (var row in cases.RootElement.EnumerateArray())
        {
            string name = row.GetProperty("case").GetString()!;
            int slot = row.GetProperty("slot").GetInt32(), seat = row.GetProperty("seat").GetInt32();
            var plan = Plan(slot, seat);
            var expected = JsonSerializer.Deserialize<uint[][]>(File.ReadAllBytes($"{Work}/{name}.expected.json"))!;
            using var visual = JsonDocument.Parse(File.ReadAllBytes($"{Work}/{slot}/visual-check.json"));
            var cells = visual.RootElement.EnumerateArray().ToDictionary(r =>
                ((uint)r.GetProperty("group").GetInt32(), (uint)r.GetProperty("image").GetInt32()));
            using var input = new BinaryReader(File.OpenRead($"{Work}/{name}.checkpoints"));
            var source = art[slot];
            var sampled = new HashSet<(uint, uint)>();
            var states = new List<BattleState>();
            foreach (var e in expected)
            {
                var state = BattleCheckpoint.Read(input.ReadBytes(input.ReadInt32()));
                var pose = plan.VisualPoses(state).Single();
                var origin = new Vector2(64 - (float)pose.X.ToDouble(), 64 + (float)pose.Y.ToDouble());
                if (states.Count == 0)
                {
                    var wrong = art[slot == 4 ? 1 : 4];
                    try { layer.ApplySprites(plan, state, wrong, wrong, origin, false); }
                    catch (InvalidOperationException error) when (error.Message.Contains("palette", StringComparison.OrdinalIgnoreCase))
                    { mismatches++; }
                    Require(mismatches == passes + 1, "wrong slot or ACT was displayed");
                }
                layer.ApplySprites(plan, state, source, source, origin, false);
                var node = layer.GetChildren().OfType<Node2D>().Single(n => n.Visible);
                var sprite = node.GetChildren().OfType<Sprite2D>().Single();
                var key = (e[3], e[4]);
                var claim = cells[key];
                var r = claim.GetProperty("region");
                int N(string k) => r.GetProperty(k).GetInt32();
                var rect = new Rect2I(N("x"), N("y"), N("w"), N("h"));
                Require(sprite.Visible && sprite.RegionRect == (Rect2)rect &&
                    sprite.Texture == Texture($"{Work}/{slot}/art/terry98/atlas-{N("page"):000}.png"),
                    $"atlas selection error at {name} frame {state.Frame}");
                if (sampled.Add(key))
                {
                    using var page = sprite.Texture.GetImage();
                    using var crop = page.GetRegion(rect);
                    Require(Digest(crop.GetData()) == claim.GetProperty("rgba").GetString(), "texture data drift");
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var screen = view.GetTexture().GetImage();
                    Require(screen.GetUsedRect().HasArea(), "empty rendered image");
                    var id = (slot, (int)e[3], (int)e[4], (int)pose.Facing);
                    var hash = Digest(screen.GetData());
                    Require(!visible.TryGetValue(id, out var before) || before == hash, "non-deterministic draw");
                    visible[id] = hash;
                    gpuReads++;
                }
                frames++;
                states.Add(state);
            }
            Require(input.BaseStream.Position == input.BaseStream.Length && sampled.Count == 9, "partial visual trace");
            // Rewind a live grounded projection to the first aerial image.
            var first = states[0];
            var start = plan.VisualPoses(first).Single();
            layer.ApplySprites(plan, first, source, source,
                new Vector2(64 - (float)start.X.ToDouble(), 64 + (float)start.Y.ToDouble()), false);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var rewind = view.GetTexture().GetImage();
            Require(Digest(rewind.GetData()) == visible[(slot, 185, 0, (int)start.Facing)], "GPU rollback drift");
            gpuReads++;
            passes++;
        }
        Require(visible.Count == 72 && passes == 11 && frames == 4072 && mismatches == 11, "coverage drift");
        foreach (int face in new[] { -1, 1 })
        {
            string Sheet(int slot) => string.Join("/", visible.Where(p => p.Key.Slot == slot && p.Key.Face == face)
                .OrderBy(p => p.Key.Group).ThenBy(p => p.Key.Image).Select(p => p.Value));
            Require(Sheet(1) == Sheet(4) && new[] { Sheet(1), Sheet(2), Sheet(12) }.Distinct().Count() == 3,
                "wrong independent color rendering");
        }
        layer.Clear();
        Require(!layer.GetChildren().OfType<Node2D>().Any(n => n.Visible), "stale round object");
        File.WriteAllText($"{Work}/render.json", JsonSerializer.Serialize(new {
            frames, passes, mismatches, gpuReads, combinations = visible.Count,
            digest = Digest(System.Text.Encoding.ASCII.GetBytes(string.Join("", visible.Values)))
        }));
        GD.Print($"Q7_BIRTH_PASS frames={frames} rejected={mismatches} gpuReads={gpuReads}");
    }
}
