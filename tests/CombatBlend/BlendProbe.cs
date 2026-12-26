using Godot;

namespace NewKOF;

// Synthetic pixel oracle. Samples are from real GPU render targets, not a shader mock.
public partial class BlendProbe : Node
{
    private static readonly Color Ink = Color.Color8(220, 35, 95, 153);
    private const float Tint = 0.65f;
    private static readonly BlendMode[] Modes = Enum.GetValues<BlendMode>().Skip(1).ToArray();
    private readonly List<string> _samples = new() { "stage,frame,x,y,mode,actual_RGBA,expected_RGBA,error_8bit" };
    private int _failures;

    public override async void _Ready()
    {
        try
        {
            string path = OS.GetCmdlineUserArgs().Single(a => a.StartsWith("--blend-report="))[15..];
            System.IO.Directory.CreateDirectory(path);
            foreach (var stage in new[] { "canvas", "mesh", "alpha" })
                await CheckStage(stage, path);
            await CheckLayers(path);
            System.IO.File.WriteAllLines(System.IO.Path.Combine(path, "samples.csv"), _samples);
            GD.Print($"[BlendProbe] samples={_samples.Count - 1} failures={_failures}");
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
        catch (Exception e)
        {
            GD.PushError(e.ToString());
            GetTree().Quit(1);
        }
    }

    private static Sprite2D Spawn(Node parent, int x, int y, BlendMode mode, bool pre,
        Color ink, bool mirror = false, SubViewport? previous = null)
    {
        var sprite = new Sprite2D
        {
            Centered = false, RegionEnabled = true, TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Position = new Vector2(mirror ? x + 72 : x, y), Scale = new Vector2(mirror ? -1 : 1, 1),
            SelfModulate = new Color(1, 1, 1, Tint),
        };
        parent.AddChild(sprite);
        BlendEffect.Install(sprite, mode, pre, previous);
        // Binding occurs after installation, like an animated atlas region.
        var image = Image.CreateEmpty(96, 64, false, Image.Format.Rgba8);
        image.Fill(pre ? new Color(ink.R * ink.A, ink.G * ink.A, ink.B * ink.A, ink.A) : ink);
        image.FillRect(new Rect2I(8, 0, 16, 64), new Color(1, 1, 1, 0));
        sprite.Texture = ImageTexture.CreateFromImage(image);
        sprite.RegionRect = new Rect2(8, 4, 72, 52);
        return sprite;
    }

    private async Task CheckStage(string stage, string path)
    {
        var view = new SubViewport
        {
            Size = new Vector2I(640, 360), TransparentBg = stage == "alpha",
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(view);
        var bg = new ColorRect { Size = view.Size };
        var surface = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        if (stage == "mesh")
        {
            view.AddChild(new Camera3D { Current = true });
            view.AddChild(new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(6, 6), Material = surface },
                Position = new Vector3(0, 0, -1),
            });
        }
        bg.Visible = stage != "mesh";
        view.AddChild(bg);
        var stripe = new ColorRect { Position = new Vector2(400, 49), Size = new Vector2(34, 18), Visible = stage != "alpha" };
        view.AddChild(stripe);

        var effects = new Node2D();
        view.AddChild(effects);
        for (var i = 0; i < Modes.Length; i++)
        {
            var mode = BlendEffect.Parse(Modes[i].ToString());
            Spawn(effects, 10 + 90 * i, 20, mode, false, Ink);
            Spawn(effects, 10 + 90 * i, 95, mode, true, Ink, true);
        }
        // Deliberately overlap three different blends in the same Z/insertion order.
        var cyan = Color.Color8(10, 183, 220, 210);
        var gold = Color.Color8(241, 175, 23, 178);
        Spawn(effects, 10, 180, BlendMode.Screen, false, Ink);
        Spawn(effects, 25, 180, BlendMode.Lighten, true, cyan);
        Spawn(effects, 40, 180, BlendMode.Color, false, gold);
        // 255-key table, last key, straight and premultiplied, per-sprite isolation.
        var palette = Image.CreateEmpty(255, 2, false, Image.Format.Rgba8);
        for (int i = 0; i < 254; i++) palette.SetPixel(i, 0, Color.Color8(0, 0, (byte)i));
        palette.SetPixel(254, 0, Ink);
        palette.SetPixel(254, 1, gold);
        var lookup = ImageTexture.CreateFromImage(palette);
        foreach (bool pre in new[] { false, true })
        {
            var actor = Spawn(effects, pre ? 110 : 10, 255, BlendMode.Screen, pre, Ink);
            var material = (ShaderMaterial)actor.Material;
            material.SetShaderParameter("painted", lookup);
            material.SetShaderParameter("use_table", true);
        }
        var paintedNormal = Spawn(effects, 210, 255, BlendMode.Normal, false, Ink);
        var normalMaterial = (ShaderMaterial)paintedNormal.Material;
        normalMaterial.SetShaderParameter("painted", lookup);
        normalMaterial.SetShaderParameter("use_table", true);
        paintedNormal.Modulate = new Color(.5f, 1, .5f, 1);
        var miss = Spawn(effects, 310, 255, BlendMode.Screen, false, Color.Color8(220, 35, 96, 153));
        ((ShaderMaterial)miss.Material).SetShaderParameter("painted", lookup);
        ((ShaderMaterial)miss.Material).SetShaderParameter("use_table", true);
        var hud = new CanvasLayer { Layer = 10 };
        view.AddChild(hud);
        hud.AddChild(new ColorRect { Position = new Vector2(50, 210), Size = new Vector2(120, 8), Color = Colors.White });

        var original = Spawn(effects, 190, 180, BlendMode.Normal, false, Ink);
        var legacy = Spawn(effects, 280, 180, BlendMode.Normal, false, Ink);
        var additive = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        original.Material = legacy.Material = additive;
        BlendEffect.Install(legacy, BlendEffect.Parse(null));
        if (legacy.Material != additive || legacy.GetChildCount() != 0) throw new Exception("Legacy path mutated");
        for (var frame = 0; frame < 2; frame++)
        {
            var backdrop = frame == 0 ? Color.Color8(45, 96, 181) : Color.Color8(226, 153, 15);
            surface.AlbedoColor = backdrop;
            stripe.Color = frame == 0 ? Color.Color8(129, 180, 63) : Color.Color8(91, 12, 195);
            bg.Color = stage == "alpha" ? new Color(backdrop, frame == 0 ? 0.5f : 0f) : backdrop;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = view.GetTexture().GetImage();
            if (image.SavePng(System.IO.Path.Combine(path, $"{stage}-{frame}.png")) != Godot.Error.Ok)
                throw new System.IO.IOException("PNG capture failed");
            var b = image.GetPixel(620, 340);
            if (stage != "alpha" && Error(b, backdrop) > 7)
                throw new Exception($"Unexpected {stage} baseline {b} vs {backdrop}");
            void Sample(int x, int y, string tag, Color expected, int tolerance = 2)
            {
                var actual = image.GetPixel(x, y);
                int error = Error(actual, expected);
                var line = $"{stage},{frame},{x},{y},{tag},{actual.ToHtml()},{expected.ToHtml()},{error}";
                _samples.Add(line);
                if (error > tolerance)
                {
                    _failures++;
                    if (_failures <= 15) GD.PushError(line);
                }
            }
            bool fallback = stage == "alpha" && RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
            BlendMode Effective(BlendMode m) => fallback && m != BlendMode.Screen ? BlendMode.Normal : m;
            for (var i = 0; i < Modes.Length; i++)
            {
                var mode = Modes[i];
                int x = 10 + i * 90;
                var expected = Composite(b, Ink, Effective(mode));
                string label = Effective(mode) == mode ? mode.ToString() : $"{mode}-sourceOverFallback";
                Sample(x + 38, 40, $"{label}-straight", expected);
                Sample(x + 38, 115, $"{label}-premul", expected);
                Sample(x + 4, 40, $"{mode}-empty", b, 0);
                Sample(x + 68, 115, $"{mode}-mirrored-empty", b, 0);
            }
            if (stage != "alpha")
                Sample(408, 56, "Screen-spatial", Composite(stripe.Color, Ink, BlendMode.Screen));
            var one = Composite(b, Ink, BlendMode.Screen);
            var two = Composite(one, cyan, Effective(BlendMode.Lighten));
            Sample(31, 200, "first", one);
            Sample(46, 200, "second", two);
            Sample(65, 200, "third", Composite(two, gold, Effective(BlendMode.Color)), 3);
            Sample(65, 212, "hud", Colors.White, 0);
            Sample(310, 200, "legacy", image.GetPixel(220, 200), 0);
            Sample(455, 200, "outside", b, 0);
            var painted = Composite(b, new Color(gold, Ink.A), BlendMode.Screen);
            Sample(50, 275, "J-straight", painted);
            Sample(150, 275, "J-premul", painted);
            var tinted = new Color(gold.R * .5f, gold.G, gold.B * .5f, Ink.A);
            Sample(250, 275, "J-normal-then-tint", Composite(b, tinted, BlendMode.Normal));
            Sample(350, 275, "J-near-miss", Composite(b, Color.Color8(220, 35, 96, 153), BlendMode.Screen));
        }
        view.QueueFree();
    }

    // Transparent preview chain. Parents consume completed child textures that
    // include every earlier effect, including their real destination alpha.
    private async Task CheckLayers(string path)
    {
        var stack = new SubViewport[4];
        Node parent = this;
        for (int i = 3; i >= 0; i--)
        {
            stack[i] = new SubViewport
            {
                Size = new Vector2I(640, 228), TransparentBg = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            parent.AddChild(stack[i]);
            parent = stack[i];
        }
        var bg = new ColorRect { Size = new Vector2(640, 168) };
        stack[0].AddChild(bg);
        var inks = new[] { Ink, Color.Color8(10, 183, 220, 210), Color.Color8(241, 175, 23, 178) };
        for (int layer = 1; layer < stack.Length; layer++)
        {
            var prior = stack[layer - 1];
            var view = stack[layer];
            view.AddChild(new Sprite2D
            {
                Centered = false, Texture = prior.GetTexture(),
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha },
            });
            for (int i = 0; i < Modes.Length; i++)
            {
                var mode = Modes[(i + layer - 1) % Modes.Length];
                Spawn(view, 10 + i * 90, 10, mode, layer == 2, inks[layer - 1], previous: prior);
                Spawn(view, 10 + i * 90, 170, mode, layer == 2, inks[layer - 1], previous: prior);
            }
        }
        for (int frame = 0; frame < 2; frame++)
        {
            bg.Color = frame == 0 ? Color.Color8(45, 96, 181, 128) : Color.Color8(231, 213, 43, 81);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var root = stack[0].GetTexture().GetImage();
            var top = root.GetPixel(620, 25);
            if (Math.Abs(top.A - bg.Color.A) > .01f) throw new Exception("Stale transparent viewport");
            foreach (int y in new[] { 25, 190 })
            {
                var expected = Enumerable.Repeat(root.GetPixel(620, y), Modes.Length).ToArray();
                for (int layer = 1; layer < stack.Length; layer++)
                {
                    using var rendered = stack[layer].GetTexture().GetImage();
                    if (y == 25 && rendered.SavePng(System.IO.Path.Combine(path, $"layers-{frame}-{layer}.png")) != Godot.Error.Ok)
                        throw new System.IO.IOException("PNG capture failed");
                    for (int i = 0; i < Modes.Length; i++)
                    {
                        int x = 48 + i * 90;
                        var actual = rendered.GetPixel(x, y);
                        var mode = Modes[(i + layer - 1) % Modes.Length];
                        expected[i] = Composite(expected[i], inks[layer - 1], mode);
                        int error = Error(actual, expected[i]);
                        var line = $"layer{layer},{frame},{x},{y},{mode},{actual.ToHtml()},{expected[i].ToHtml()},{error}";
                        _samples.Add(line);
                        if (error > layer + 1 && ++_failures <= 15) GD.PushError(line);
                    }
                }
            }
        }
        stack[3].QueueFree();
    }
    private static int Error(Color a, Color b) => new[]
    {
        Math.Abs(a.R8 - b.R8), Math.Abs(a.G8 - b.G8), Math.Abs(a.B8 - b.B8), Math.Abs(a.A8 - b.A8),
    }.Max();

    private static Color Composite(Color destination, Color source, BlendMode mode)
    {
        // Independent CPU reference in premultiplied coordinates.
        float a = source.A * Tint, d = destination.A;
        var background = new Vector3(destination.R, destination.G, destination.B);
        var b = d == 0 ? Vector3.Zero : background / d;
        var s = new Vector3(source.R, source.G, source.B);
        var w = new Vector3(.30f, .59f, .11f);
        var both = mode switch
        {
            BlendMode.Normal => s,
            BlendMode.Add => b + s,
            BlendMode.Subtract => b - s,
            BlendMode.Multiply => b * s,
            BlendMode.Screen => Vector3.One - (Vector3.One - b) * (Vector3.One - s),
            BlendMode.Lighten => b.Max(s),
            BlendMode.Color => Clip(s - Vector3.One * s.Dot(w), b.Dot(w)),
            _ => throw new ArgumentException(),
        };
        float opacity = a + (1 - a) * d;
        var rgb = (background * (1 - a) + (1 - d) * a * s + a * d * both)
            .Clamp(Vector3.Zero, Vector3.One * opacity);
        return new Color(rgb.X, rgb.Y, rgb.Z, opacity);

        static Vector3 Clip(Vector3 chroma, float value)
        {
            float scale = 1;
            foreach (var c in new[] { chroma.X, chroma.Y, chroma.Z })
                if (c != 0) scale = Math.Min(scale, c > 0 ? (1 - value) / c : -value / c);
            return Vector3.One * value + chroma * scale;
        }
    }
}
