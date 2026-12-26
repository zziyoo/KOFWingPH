using Godot;

namespace NewKOF;

/// A separate, bounded world-space light and pixel flame. Neither samples the
/// character atlas or HUD. Animation uses only the supplied presentation age.
internal sealed class CombatAccent
{
    private readonly ColorRect _light;
    private readonly ColorRect _fire;

    internal CombatAccent(Node2D scene, Node beforeHud)
    {
        _light = Add("ImpactLight", Light.Value, -1);
        _fire = Add("Embers", Fire.Value, 0);

        ColorRect Add(string name, Shader shader, int z)
        {
            var node = new ColorRect
            {
                Name = name, ZIndex = z, Material = new ShaderMaterial { Shader = shader },
                MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false,
            };
            scene.AddChild(node);
            scene.MoveChild(node, beforeHud.GetIndex());
            return node;
        }
    }

    internal void Hide() => _light.Visible = _fire.Visible = false;

    internal void Draw(Rect2 bounds, PaletteSample? sample, Direction style, int focusTicks)
    {
        Hide();
        bool violet = sample?.Rule.Flame == "violet";
        if (focusTicks > 0 && (style.Focus || style.Dim || style.Halo))
        {
            _light.Visible = true;
            _light.Size = Vector2.One * Math.Clamp(bounds.Size.Y * 2.45f, 146, 288);
            _light.Position = bounds.GetCenter() - _light.Size * .5f;
            var light = (ShaderMaterial)_light.Material;
            light.SetShaderParameter("weight", Math.Min(1f, focusTicks / 10f));
            light.SetShaderParameter("focus", style.Focus);
            light.SetShaderParameter("dim", style.Dim);
            light.SetShaderParameter("halo", style.Halo && !style.ReduceFlashes);
            light.SetShaderParameter("violet", violet);
        }
        if (sample is not { Rule.Flame: not null } s) return;
        int length = s.Rule.Time > 0 ? (int)(Math.Min(24, s.Rule.Time) * .75f) : 18;
        if (s.Age >= length) return;
        _fire.Visible = true;
        _fire.Size = bounds.Size.Clamp(new Vector2(32, 42), new Vector2(116, 130)) * new Vector2(1.24f, 1.36f);
        _fire.Position = (bounds.GetCenter() - _fire.Size * new Vector2(.5f, .62f)).Round();
        var mat = (ShaderMaterial)_fire.Material;
        mat.SetShaderParameter("tick", (float)s.Age);
        mat.SetShaderParameter("grid", _fire.Size);
        mat.SetShaderParameter("violet", violet);
        mat.SetShaderParameter("weight", Math.Min(1f, (length - s.Age) / 6f) * (style.ReduceFlashes ? .32f : .86f));
    }

    private static readonly Lazy<Shader> Light = new(() => new Shader
    {
        Code = """
            shader_type canvas_item;
            uniform bool focus; uniform bool dim; uniform bool halo; uniform bool violet;
            uniform float weight;
            void fragment() {
                float r = 2.0 * length(UV - vec2(0.5));
                float fade = 1.0 - smoothstep(0.58, 1.0, r);
                // Leave the translucent HUD bands and the edges of the stage untouched.
                fade *= smoothstep(0.20, 0.31, SCREEN_UV.y) * (1.0 - smoothstep(0.82, 0.93, SCREEN_UV.y));
                float dark = (dim ? 0.32 : 0.0) + (focus ? 0.24 * smoothstep(0.26, 0.53, r) : 0.0);
                float glow = halo ? 0.50 * (1.0 - smoothstep(0.08, 0.47, r)) : 0.0;
                vec3 hue = violet ? vec3(0.61, 0.31, 1.0) : vec3(1.0, 0.48, 0.11);
                COLOR = vec4(hue * glow / max(dark + glow, 0.001), max(glow, dark) * fade * weight);
            }
            """
    });

    private static readonly Lazy<Shader> Fire = new(() => new Shader
    {
        Code = """
            shader_type canvas_item;
            uniform float tick; uniform float weight;
            uniform vec2 grid;
            uniform bool violet;
            void fragment() {
                vec2 p = (floor(UV * grid) + 0.5) / grid;
                float heat = 0.0;
                float spark = 0.0;
                for (int i = 0; i < 13; i++) {
                    float n = float(i);
                    float life = fract(tick / 13.0 + 0.382 * n);
                    float base = 0.94 - 0.125 * mod(n, 4.0) - life * 0.32;
                    float y = (base - p.y) / (0.16 + 0.18 * sin(3.14159 * life));
                    float x = 0.14 + 0.72 * fract(n * 0.618);
                    x += 0.056 * sin(n * 2.8 + tick * 0.38 + p.y * 12.0);
                    x -= 0.036 * sin(p.y * 26.0 + tick * 0.57);
                    float width = (0.026 + 0.047 * sin(life * 3.14159)) * (1.0 - y);
                    if (y > -0.1 && y < 1.0) {
                        float d = abs(p.x - x) / max(0.001, width);
                        heat = max(heat, (1.0 - d) * (1.0 - y) * smoothstep(-0.1, 0.1, y));
                    }
                    vec2 delta = abs(p - vec2(x, 0.85 - 0.82 * life));
                    if (delta.x < 0.011 && delta.y < 0.023) spark = 1.0;
                }
                vec3 outer = violet ? vec3(0.48, 0.11, 0.98) : vec3(0.98, 0.19, 0.025);
                vec3 inner = violet ? vec3(0.79, 0.59, 1.0) : vec3(1.0, 0.72, 0.14);
                vec3 rgb = mix(outer, inner, step(0.24, heat));
                rgb = mix(rgb, vec3(1.0, 0.95, 0.78), max(step(0.51, heat), spark));
                float mask = smoothstep(0.18, 0.22, SCREEN_UV.y);
                COLOR = vec4(rgb, weight * mask * max(spark, step(0.04, heat) * (0.55 + 0.43 * heat)));
            }
            """
    });
}
