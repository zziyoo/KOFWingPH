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
        var two = rule with { Sinadd = [100, 0, 0, -2] };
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
        foreach (int age in new[] { 0, 3, 9, 23 })
        {
            surface.Show(right.CanvasSprite, new(rule, age), false);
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
                    int value = (int)Math.Round((color + rule.Offset(c, age)) * rule.Mul[c] / 256);
                    max = Math.Max(max, Math.Abs(after[i + c] - Math.Clamp(value, 0, 255)));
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
        var invert = rule with { Invertall = true, Add = [0, 0, 0], Mul = [256, 256, 256],
            Color = 0, Sinadd = [0, 0, 0, 0] };
        surface.Show(sprite, new(invert, 0), false);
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
}
