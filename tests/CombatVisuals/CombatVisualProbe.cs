using Godot;
using NewKOF;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using File = Godot.FileAccess;

// Opt-in probe, excluded from the normal game build. See Probe.targets.
public partial class CombatVisualProbe : Node
{
    public override async void _Ready()
    {
        try
        {
            var plan = CombatVisualPlan.Parse(File.GetFileAsString("res://tests/CombatVisuals/ember.json"));
            var hit = new BattleEvent(0, 0, BattleEventType.Hit, 0, 1, "TerryBurnKnuckle1100", 1);
            var rule = plan.Find("TerryStrongRisingTackle", hit)!;
            CheckClock(plan, hit, rule);
            await Pixels(rule);
            await AccentPixels(rule);
            GD.Print("[CombatProbe] PASS");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }

    private static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    private static void CheckClock(CombatVisualPlan plan, BattleEvent hit, PaletteRule rule)
    {
        var body = new PaletteClock();
        body.Write(rule with { Time = 1 });
        body.Step(); Require(body.Shown?.Age == 0, "time=1");
        body.Step(); Require(body.Shown == null, "expired");
        body.Write(rule with { Time = -1 });
        for (int i = 0; i < 600; i++) body.Step();
        Require(body.Shown?.Age == 599, "infinite");
        body.Write(rule with { Time = 0 });
        body.Step(); Require(body.Shown == null, "cancel");
        var two = rule with { Add = [26, 5, 0], Sinadd = [100, 0, 0, -2] };
        Require(two.Offset(0, 0) == -44 && two.Offset(0, 1) == 96, "signed period 2");
        var clock = new CombatVisualClock(plan);
        var fighters = BattleState.CreateDefault().Fighters.ToArray();
        fighters[1] = fighters[1] with { HitstopRemainingFrames = 4 };
        int Step(int n, BattleEvent? e = null, SuperPauseState pause = default, int scope = 1,
            bool world = false, bool max = false)
        {
            var before = new BattleState(n, fighters, BattleState.CurrentStateVersion,
                scriptedPause: world ? new ScriptedPauseState(2, 0, true) : default, superPause: pause);
            var after = new BattleState(n + 1, fighters, BattleState.CurrentStateVersion);
            var frame = new PresentationFrame(scope, n, before, after,
                e is { } ev ? [ev with { Frame = n, EventId = n * 16 }] : []);
            Require(clock.Confirm(frame) && !clock.Confirm(frame), "duplicate frame");
            while (clock.Next(out var f)) clock.Project(f, "TerryStrongRisingTackle", "p2", max);
            return clock.Sample(1)?.Age ?? -1;
        }
        Require(Step(0, hit with { Type = BattleEventType.Blocked }) == -1 && Step(1) == -1, "guard");
        Require(Step(2, hit) == -1 && Step(3) == 0 && Step(4) == 1, "collision, hitpause");
        Require(Step(5, pause: new(0, 2, 1)) == 1 && Step(6, pause: new(1, 1, 1)) == 2, "super/movetime");
        Require(Step(7, world: true) == 2 && Step(8, max: true) == 2, "system/max pause");
        Require(Step(9, hit) == 3 && Step(10) == 0 && clock.Sample(0) == null, "replace/seat");
        clock.Preview(1, new PaletteSample(rule, 7));
        Require(clock.Sample(1)?.Age == 7, "preview");
        clock.Preview(1, null);
        Require(clock.Sample(1)?.Age == 0, "preview cancellation");
        for (int i = 1; i < 24; i++) Require(Step(10 + i) == i, "duration");
        Require(Step(34) == -1, "restored");
        Step(35, hit); Step(36);
        Require(Step(0, scope: 2) == -1, "round");
        clock.Clear();
        var old = new PresentationFrame(1, 0, new BattleState(0, fighters, BattleState.CurrentStateVersion),
            new BattleState(1, fighters, BattleState.CurrentStateVersion), [hit]);
        Require(!clock.Confirm(old), "do not replay a previous scope");
        Require(CombatVisualPlan.Parse("""{"version":1,"rules":[]}""", true).Direction.ReduceFlashes, "reduce");
        GD.Print("[CombatProbe] tick ages guard=-1 collision=-1 hitpause=0,1 super=1 exempt=2 system=2 max=2 repeat=3,0 end=23,-1 round=-1");
    }

    // Opaque neighboring atlas cells must not feed the flame, including on
    // reflected or rotated sprites. Keep the whole region to expose any leak.
    private async Task AccentPixels(PaletteRule rule)
    {
        const int w = 320, h = 180;
        var view = new SubViewport { Size = new(w, h), TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(view);
        var scene = new Node2D();
        view.AddChild(scene);
        using var image = Image.CreateEmpty(96, 112, false, Image.Format.Rgba8);
        image.Fill(Colors.White);
        image.FillRect(new(16, 16, 64, 80), Colors.Transparent);
        image.FillRect(new(26, 16, 12, 80), Colors.Teal);
        var sprite = new Sprite2D
        {
            Position = new(196, 90), RegionEnabled = true, RegionRect = new(16, 16, 64, 80),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Texture = ImageTexture.CreateFromImage(image)
        };
        scene.AddChild(sprite);
        var fx = new CombatAccent(scene, sprite);
        async Task<byte[]> Frame()
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var result = view.GetTexture().GetImage();
            return result.GetData();
        }
        for (int pose = 0; pose < 4; pose++)
        {
            sprite.FlipH = pose == 1;
            sprite.Transform = new Transform2D(new(pose == 2 ? -1.25f : 1.25f, 0), new(0, 1.5f), new(196, 90));
            if (pose == 3) sprite.RotationDegrees = 90f;
            var rect = sprite.GlobalTransform * sprite.GetRect();
            Rect2 stripe = sprite.GlobalTransform * new Rect2(sprite.FlipH ? 10 : -22, -40, 12, 80);
            var off = await Frame();
            fx.Draw(rect, new(rule, 3), new(), 0, sprite);
            var on = await Frame();
            int exterior = 0;
            for (int i = 0; i < off.Length; i += 4)
            {
                if (off.AsSpan(i, 4).SequenceEqual(on.AsSpan(i, 4))) continue;
                int x = (i / 4) % w, y = (i / 4) / w;
                Require(off[i + 3] == 0 && y >= 36 && y < 148, "flame covered body or HUD");
                Require(x >= stripe.Position.X - 7 && x < stripe.End.X + 7 &&
                    y >= stripe.Position.Y - 33 && y <= stripe.End.Y, "wrong coverage or atlas bleed");
                exterior++;
            }
            Require(exterior > 10, "missing flame");
            Require(on.SequenceEqual(await Frame()), "wall-clock drift");
            fx.Draw(rect, new(rule, 3), new(ReduceFlashes: true), 0, sprite);
            var steady = await Frame();
            fx.Draw(rect, new(rule, 9), new(ReduceFlashes: true), 0, sprite);
            Require(steady.SequenceEqual(await Frame()), "reduced flame drift");
            fx.Hide();
            Require(off.SequenceEqual(await Frame()), "lingering flame");
            GD.Print($"[CombatProbe] contour pose={pose} exterior={exterior} protected=body,hud,atlas held=steady reduced=steady restored=yes");
        }
        view.QueueFree();
    }

    private async Task Pixels(PaletteRule rule)
    {
        const string id = "terry98-mvp-d-default";
        const int width = 800;
        var view = new SubViewport { Size = new(width, 400), TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(view);
        MugenSpriteVisual Actor(int x)
        {
            var root = new Node2D { Position = new(x, 324), Scale = Vector2.One * 2.5f };
            view.AddChild(root);
            return MugenSpriteVisual.TryLoad(root, id, true)!;
        }
        var left = Actor(190);
        var right = Actor(610);
        async Task<byte[]> Capture(string name)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = view.GetTexture().GetImage();
            if (OS.GetEnvironment("COMBAT_OUTPUT") is { Length: > 0 } dir)
                Require(image.SavePng($"{dir}/{name}.png") == Error.Ok, "save");
            return image.GetData();
        }
        void Pose()
        {
            Require(left.Apply("hurt", 1, 0, false, false), "left");
            Require(right.Apply("hurt", 1, 0, false, true), "right");
        }
        Pose();
        var raw = await Capture("base");
#if COMBAT_J
        var asset = PaletteAsset.Read(id, File.GetFileAsBytes($"res://data/palettes/{id}.json"),
            File.GetSha256($"res://data/characters/{id}/manifest.json"),
            PaletteAsset.JsonDigest(File.GetFileAsBytes($"res://data/characters/{id}/binding.json")));
        SpritePalette Edit(int mask)
        {
            var edits = new PalettePreset("N", new());
            foreach (var bank in asset.Banks.Where(b => !b.Effect))
                foreach (int index in bank.Groups.SelectMany(g => g.Indices))
                    edits.Changes.Add(new(bank.Id, index), bank.Colors[index] ^ mask);
            return new SpritePalette(id, asset.Banks, edits.ByBank(), asset.AtlasSha256);
        }
        left.SetPalette(Edit(0x63c045));
        right.SetPalette(Edit(0x11abc1));
        Pose();
#endif
        var before = await Capture("paint");
        var surface = new CombatSurface();
        foreach (int age in new[] { 0, 3, 9, 18, 19, 21, 23 })
        {
            surface.Show(right.CanvasSprite, new(rule, age), false, right.ActiveLookup);
            var after = await Capture($"age-{age}");
            int total = 0, zero = 0, changed = 0, max = 0, example = -1;
            for (int i = 0; i < after.Length; i += 4)
            {
                bool target = (i / 4) % width >= width / 2;
                if (before[i + 3] == 0) zero++;
                Require(after[i + 3] == before[i + 3], "alpha");
                if (!target || before[i + 3] == 0)
                {
                    Require(after.AsSpan(i, 4).SequenceEqual(before.AsSpan(i, 4)), "seat leak/transparent block");
                    continue;
                }
                total++;
                double gray = (before[i] + before[i + 1] + before[i + 2]) / 3d;
                if (!before.AsSpan(i, 3).SequenceEqual(raw.AsSpan(i, 3))) changed++;
                if (example < 0 && gray is > 70 and < 190 && before[i] != before[i+1]) example = i;
                for (int c = 0; c < 3; c++)
                {
                    double color = gray + (before[i + c] - gray) * rule.Color / 256;
                    double value = Math.Clamp((color + rule.Offset(c, age)) * rule.Mul[c] / 256, 0, 255);
                    double weight = Math.Min(1d, (rule.Time - age) / (rule.PreviewFadeTicks + 1d));
                    int expectedRgb = (int)Math.Round(before[i + c] + weight * (value - before[i + c]));
                    max = Math.Max(max, Math.Abs(after[i + c] - expectedRgb));
                }
            }
            string Rgb(byte[] a) => Convert.ToHexString(a, example, 3);
            GD.Print($"[CombatProbe] age={age} visible={total} transparent={zero} painted={changed} maxError={max} " +
                $"xy={example/4%width},{example/4/width} raw={Rgb(raw)} original={Rgb(before)} transformed={Rgb(after)}");
            Require(max <= 1 && total > 1000 && zero > 10000, "RGB or silhouette");
#if COMBAT_J
            Require(changed > 500, "missing J lookup");
#endif
            surface.Restore();
        }
        Pose();
        Require(before.SequenceEqual(await Capture("restored")), "material restoration");

        await ReferencePixels(right, Capture, before);

        // Capture while live PalFX is installed. The snapshot reads the seat's
        // palette, never the transient shader or a later palette slot.
        var node = right.CanvasSprite.GetParent<Node2D>();
        var ghost = new Node2D();
        node.AddChild(ghost);
        surface.Show(right.CanvasSprite, new(rule, 3), false, right.ActiveLookup);
        Require(right.CaptureSnapshot(ghost), "ghost");
        surface.Restore();
        right.SetPalette(null);
        right.Hide();
        Require(before.SequenceEqual(await Capture("ghost")), "snapshot lost I2 or inherited PalFX");
        ghost.QueueFree();

        // A real flight sprite, sharing only this fighter's palette slot. Screen
        // over transparent black must return its own premultiplied source.
        const string clip = "projectile_TerryPowerWave1020";
        // The mirrored AIR 1020 offset extends 238 px left of its origin.
        // Keep the entire flight on the right side of the test split.
        node.Position += new Vector2(100, 0);
        var wave = right.CreateCompanion(node);
        wave.ConfigureBlend(CombatVisualPlan.Parse(File.GetFileAsString("res://tests/CombatVisuals/ember.json")), clip);
        Task<byte[]> Flight(string filename)
        {
            Require(wave.Apply(clip, 3, 0, false, true), "projectile");
            return Capture(filename);
        }
        var plain = await Flight("wave-raw");
        right.SetPalette(Edit(0x345123));
        Require(plain.SequenceEqual(await Flight("wave-body-only")), "body edits reached wave");
        var paint = new PalettePreset("Wave", new());
        foreach (var bank in asset.Banks.Where(b => b.Effect && b.Id == "wave"))
            foreach (int index in bank.Groups.SelectMany(g => g.Indices))
                paint.Changes.Add(new(bank.Id, index), bank.Colors[index] ^ 0xf183ad);
        right.SetPalette(new SpritePalette(id, asset.Banks, paint.ByBank(), asset.AtlasSha256));
        var edited = await Flight("wave-edited");
        int effectCount = 0;
        for (int i = 0; i < plain.Length; i += 4)
        {
            Require(plain[i+3] == edited[i+3], "wave alpha");
            if (plain.AsSpan(i, 3).SequenceEqual(edited.AsSpan(i, 3))) continue;
            Require(plain[i+3] != 0 && (i / 4) % width >= width / 2, "wave leaked");
            effectCount++;
        }
        Require(effectCount > 100, "missing effect table");
        surface.Show(right.CanvasSprite, new(rule, 4), false, right.ActiveLookup);
        Require(edited.SequenceEqual(await Flight("wave-burn")), "PalFX reached companion");
        surface.Restore();
        right.SetPalette(null);
        Require(plain.SequenceEqual(await Flight("wave-reset")), "stale effect table");
        GD.Print($"[CombatProbe] ghost=I2-only wavePixels={effectCount} cleared=yes");
        wave.Dispose();

        // Single-purpose RGBA8 fixture on a transparent target. Includes one
        // fully transparent texel with white hidden RGB and a half-opaque color.
        left.Hide();
        right.Hide();
        using var source = Image.CreateFromData(3, 1, false, Image.Format.Rgba8,
            [255, 255, 255, 0, 32, 96, 160, 128, 32, 96, 160, 255]);
        var sprite = new Sprite2D
        {
            Centered = false, Texture = ImageTexture.CreateFromImage(source),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest
        };
        view.AddChild(sprite);
        var invert = rule with { PreviewFadeTicks = 0, Invertall = true, Add = [0, 0, 0], Mul = [256, 256, 256],
            Color = 0, Sinadd = [0, 0, 0, 0] };
        surface.Show(sprite, new(invert, invert.Time - 1), false);
        var rgba = await Capture("fractional");
        // mean(255 - RGB) = 159, framebuffer is premultiplied.
        byte[] expected = [0, 0, 0, 0, 80, 80, 80, 128, 159, 159, 159, 255];
        Require(Enumerable.Range(0, expected.Length).All(i => Math.Abs(rgba[i] - expected[i]) <= 1),
            "invert/gray/partial coverage " + Convert.ToHexString(rgba, 0, 12));
        surface.Show(sprite, new(rule, 3), true);
        var dim = await Capture("reduced");
        surface.Show(sprite, new(rule, 9), true);
        Require(dim.SequenceEqual(await Capture("reduced-trough")), "reduced flashes must not oscillate");
        surface.Restore();
        GD.Print($"[CombatProbe] fractional={Convert.ToHexString(rgba, 0, 12)} reduced=steady");
    }

    private sealed record Reference(string Fighter, int State, int Time, int[] Add, int[] Mul,
        int[] Sinadd, float Color, bool Invertall);

    private static async Task ReferencePixels(MugenSpriteVisual right, Func<string, Task<byte[]>> capture, byte[] before)
    {
        using var json = System.Text.Json.JsonDocument.Parse(
            File.GetFileAsString("res://tests/CombatVisuals/source-previews.json"));
        var options = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        foreach (var entry in json.RootElement.GetProperty("previewOnly").EnumerateArray())
        {
            var data = System.Text.Json.JsonSerializer.Deserialize<Reference>(entry, options)!;
            // Direct render only. This synthetic sample has no event or move binding.
            var rule = new PaletteRule(data.Fighter, "", "", data.Time, data.Add, data.Mul,
                data.Sinadd, data.Color, data.Invertall);
            var palette = new CombatSurface();
            foreach (var age in new[] { 0, data.Sinadd[3] / 4, data.Sinadd[3] * 3 / 4, data.Time - 1 })
            {
                palette.Show(right.CanvasSprite, new(rule, age), false, right.ActiveLookup);
                var rendered = await capture($"ref-{data.State}-{age}");
                int max = 0;
                for (int i = 0; i < before.Length; i += 4)
                {
                    Require(before[i+3] == rendered[i+3], "reference alpha");
                    if (before[i+3] == 0 || i / 4 % 800 < 400)
                    {
                        Require(before.AsSpan(i, 4).SequenceEqual(rendered.AsSpan(i, 4)), "reference leak");
                        continue;
                    }
                    double mean = (before[i] + before[i+1] + before[i+2]) / 3d;
                    for (int c = 0; c < 3; c++)
                    {
                        double value = mean + (before[i+c] - mean) * rule.Color / 256d;
                        if (rule.Invertall) value = 255 - value;
                        int target = (int)Math.Round((value + rule.Offset(c, age)) * rule.Mul[c] / 256d);
                        max = Math.Max(max, Math.Abs(rendered[i+c] - Math.Clamp(target, 0, 255)));
                    }
                }
                Require(max <= 1, "reference parameters");
                GD.Print($"[CombatProbe] source={data.State} age={age} maxError={max} previewOnly=yes");
            }
            palette.Restore();
            Require(before.SequenceEqual(await capture($"ref-{data.State}-restored")), "source restore");
        }
    }
}
