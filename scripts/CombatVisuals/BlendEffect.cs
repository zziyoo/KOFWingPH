using Godot;

namespace NewKOF;

internal enum BlendMode { Legacy, Normal, Add, Subtract, Multiply, Screen, Lighten, Color }

/// <summary>Install once on an effect sprite. Never edit a shared or fighter material.</summary>
internal static class BlendEffect
{
    public static BlendMode Parse(string? mode) => mode?.ToLowerInvariant() switch
    {
        null or "legacy" => BlendMode.Legacy,
        "normal" => BlendMode.Normal,
        "add" => BlendMode.Add,
        "subtract" => BlendMode.Subtract,
        "multiply" => BlendMode.Multiply,
        "screen" => BlendMode.Screen,
        "lighten" => BlendMode.Lighten,
        "color" => BlendMode.Color,
        _ => throw new ArgumentException($"Unknown effect blend mode: {mode}", nameof(mode)),
    };

    private static readonly HashSet<BlendMode> Warned = new();

    // previousLayer is for transparent multi-pass previews. Its premultiplied
    // texture must already be drawn as the full background of this pass.
    public static void Install(Sprite2D sprite, BlendMode mode, bool premultiplied = false,
        SubViewport? previousLayer = null)
    {
        if (mode == BlendMode.Legacy) return;
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        // Forward+ copies force destination alpha to one. The game renders into
        // an opaque stage. On transparent offscreen targets, retain source-over
        // instead of baking a black box. Screen can use premultiplied RGB directly.
        if (previousLayer != null && (!previousLayer.IsInsideTree() ||
            sprite.GetViewport() is not SubViewport view || previousLayer == view || previousLayer.Size != view.Size))
            throw new ArgumentException("Expected a distinct, same-size source viewport", nameof(previousLayer));
        bool transparentForward = previousLayer == null && sprite.IsInsideTree() && sprite.GetViewport().TransparentBg &&
            RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
        if (mode == BlendMode.Normal || (transparentForward && mode != BlendMode.Screen))
        {
            if (mode != BlendMode.Normal && Warned.Add(mode))
                GD.PushWarning($"[BlendEffect] {mode} needs destination alpha. Forward+ transparent target " +
                    $"at {sprite.GetPath()} uses Normal. Supply the previous SubViewport for exact compositing.");
            var normal = new ShaderMaterial { Shader = SourceOver.Value };
            normal.SetShaderParameter("premultiplied", premultiplied);
            sprite.Material = normal;
            return;
        }

        // One fresh copy immediately before EACH sprite. Inheriting its transform, Z,
        // visibility and lifetime also covers flipped/rotated, animated atlas regions.
        var material = new ShaderMaterial();
        if (previousLayer == null)
        {
            sprite.AddChild(new BackBufferCopy
            {
                CopyMode = BackBufferCopy.CopyModeEnum.Viewport, ShowBehindParent = true,
            });
            material.Shader = transparentForward ? AlphaScreen.Value : Composite.Value;
        }
        else
        {
            material.Shader = LayerComposite.Value;
            material.SetShaderParameter("backdrop", previousLayer.GetTexture());
        }
        if (!transparentForward) material.SetShaderParameter("mode", (int)mode);
        material.SetShaderParameter("premultiplied", premultiplied);
        sprite.Material = material;
    }

    // J: row 0 contains sorted source keys, row 1 contains their replacements.
    // Convert sampled colors to RGB8 before comparing across texture formats.
    internal const string LookupCode = """
        uniform bool use_table = false;
        uniform sampler2D painted : source_color, filter_nearest, repeat_disable;
        int rgb_key(vec3 c) {
            ivec3 v = ivec3(round(clamp(c, vec3(0.0), vec3(1.0)) * 255.0));
            return v.r * 65536 + v.g * 256 + v.b;
        }
        vec3 lookup_rgb(vec3 source) {
            if (!use_table) return source;
            int lo = 0;
            int hi = textureSize(painted, 0).x;
            int target_key = rgb_key(source);
            for (int i = 0; i < 8 && lo < hi; i++) {
                int mid = (lo + hi) / 2;
                int key = rgb_key(texelFetch(painted, ivec2(mid, 0), 0).rgb);
                if (key == target_key) return texelFetch(painted, ivec2(mid, 1), 0).rgb;
                if (key < target_key) lo = mid + 1; else hi = mid;
            }
            return source;
        }
        """;

    internal static readonly Lazy<Shader> SourceOver = new(() => CreateSourceOver(false));
    private static readonly Lazy<Shader> AlphaScreen = new(() => CreateSourceOver(true));

    private static Shader CreateSourceOver(bool screen) => new()
    {
        Code = $$"""
            shader_type canvas_item;
            render_mode unshaded, blend_premul_alpha;
            uniform bool premultiplied;
            {{(screen ? "uniform sampler2D backdrop : hint_screen_texture, repeat_disable, filter_nearest;" : "")}}
            {{LookupCode}}
            varying vec3 tint;
            void vertex() { tint = COLOR.rgb; }
            void fragment() {
                if (COLOR.a <= 0.0) discard;
                vec4 raw = texture(TEXTURE, UV);
                vec3 s = premultiplied ? raw.rgb / max(raw.a, 0.00001) : raw.rgb;
                s = lookup_rgb(s) * tint;
                {{(screen ? "s += (1.0 - s) * textureLod(backdrop, SCREEN_UV, 0.0).rgb;" : "")}}
                COLOR.rgb = s * COLOR.a;
            }
            """
    };

    internal static readonly Lazy<Shader> Composite = new(() => CreateComposite(false));
    private static readonly Lazy<Shader> LayerComposite = new(() => CreateComposite(true));

    private static Shader CreateComposite(bool layer) => new()
    {
        Code = $$"""
            shader_type canvas_item;
            render_mode unshaded, blend_disabled;
            uniform sampler2D backdrop : {{(layer ? "" : "hint_screen_texture, ")}}repeat_disable, filter_nearest;
            uniform int mode;
            uniform bool premultiplied;
            {{LookupCode}}
            varying vec3 tint;
            void vertex() { tint = COLOR.rgb; }

            // Non-separable Color: preserve the backdrop's luminosity while
            // bringing out-of-gamut colors back along the same hue line.
            vec3 set_lum(vec3 s, vec3 b) {
                vec3 weights = vec3(0.30, 0.59, 0.11);
                float l = dot(b, weights);
                vec3 c = s + (l - dot(s, weights));
                float lo = min(min(c.r, c.g), c.b);
                float hi = max(max(c.r, c.g), c.b);
                if (lo < 0.0) c = l + (c - l) * l / max(l - lo, 0.00001);
                if (hi > 1.0) c = l + (c - l) * (1.0 - l) / max(hi - l, 0.00001);
                return c;
            }

            vec3 blend_rgb(vec3 b, vec3 s) {
                if (mode == {{(int)BlendMode.Add}}) return b + s;
                if (mode == {{(int)BlendMode.Subtract}}) return b - s;
                if (mode == {{(int)BlendMode.Multiply}}) return b * s;
                if (mode == {{(int)BlendMode.Screen}}) return b + s - b * s;
                if (mode == {{(int)BlendMode.Lighten}}) return max(b, s);
                return set_lum(s, b);
            }

            void fragment() {
                float a = COLOR.a;
                if (a <= 0.0) discard;
                vec4 raw = texture(TEXTURE, UV);
                vec3 s = premultiplied ? raw.rgb / max(raw.a, 0.00001) : raw.rgb;
                s = lookup_rgb(s) * tint;
                vec4 dst = textureLod(backdrop, SCREEN_UV, 0.0);
                vec3 b = dst.rgb / max(dst.a, 0.00001);
                // Source-over, with a premultiplied framebuffer. Clamp ADD/SUB
                // after weighting so half-opacity highlights do not clip early.
                vec3 src = mix(s, blend_rgb(b, s), dst.a);
                float out_a = a + dst.a * (1.0 - a);
                COLOR = vec4(clamp(dst.rgb * (1.0 - a) + src * a, vec3(0.0), vec3(out_a)), out_a);
            }
            """
    };
}
