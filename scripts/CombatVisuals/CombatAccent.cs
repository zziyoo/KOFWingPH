using Godot;

namespace NewKOF;

/// A separate, bounded light and pixel flame behind both fighters. Fire follows
/// only the current frame's coverage. No RGB, screen or HUD reads, no wall clock.
internal sealed class CombatAccent
{
    private readonly ColorRect _light;
    private readonly ColorRect _fire;

    internal CombatAccent(Node2D scene, Node beforeHud)
    {
        _light = Add("ImpactLight", Light.Value, -2);
        _fire = Add("Embers", Fire.Value, -1);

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

    private void HideFire()
    {
        if (!_fire.Visible) return;
        _fire.Visible = false;
        ((ShaderMaterial)_fire.Material).SetShaderParameter("body_atlas", default(Variant));
    }

    internal void Hide()
    {
        _light.Visible = false;
        HideFire();
    }

    internal void Draw(Rect2 bounds, PaletteSample? sample, Direction style, int focusTicks, Sprite2D? body)
    {
        _light.Visible = false;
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
        if (sample is not { Rule.Flame: not null } s)
        {
            HideFire();
            return;
        }
        int remaining = (s.Rule.Time > 0 ? Math.Min(s.Rule.Time, 24) : 24) - s.Age;
        if (remaining <= 0)
        {
            HideFire();
            return;
        }
        _fire.Visible = true;
        // Allow the tip of each plume to rise above the source, even when the
        // underlying sprite is mirrored or spins around its local center.
        if (body is { Visible: true, Texture: not null } && body.GlobalTransform.X.Y != 0f)
            bounds = body.GlobalTransform * body.GetRect();
        float rise = Math.Clamp(bounds.Size.Y * .32f, 13, 32);
        _fire.Size = (bounds.Size + new Vector2(16, rise + 4)).Ceil();
        _fire.GlobalPosition = (bounds.Position - new Vector2(8, rise + 2)).Round();
        var mat = (ShaderMaterial)_fire.Material;
        BindCoverage(mat, body, bounds);
        mat.SetShaderParameter("tick", style.ReduceFlashes ? 0f : (float)s.Age);
        mat.SetShaderParameter("grid", _fire.Size);
        mat.SetShaderParameter("rise", rise);
        mat.SetShaderParameter("violet", violet);
        mat.SetShaderParameter("weight", Math.Min(1f, remaining / 7f) * (style.ReduceFlashes ? .25f : .95f));
    }

    private void BindCoverage(ShaderMaterial mat, Sprite2D? body, Rect2 bounds)
    {
        // The ColorRect fallback needs only a geometric mask. For AIR, undo the
        // sprite's transformation (including negative scale) in mask pixel space.
        var region = new Rect2(Vector2.Zero, bounds.Size);
        var local = new Transform2D(Vector2.Right, Vector2.Down, _fire.GlobalPosition - bounds.Position);
        Texture2D? texture = null;
        if (body is { Visible: true, Texture: not null } && body.GlobalTransform.Determinant() != 0f)
        {
            texture = body.Texture;
            region = body.RegionEnabled ? body.RegionRect : new Rect2(Vector2.Zero, texture.GetSize());
            local = body.GlobalTransform.AffineInverse() * _fire.GetGlobalTransform();
            local.Origin -= body.GetRect().Position;
            var flip = new Vector2(body.FlipH ? -1 : 1, body.FlipV ? -1 : 1);
            local.X *= flip;
            local.Y *= flip;
            local.Origin = local.Origin * flip + region.Size * (Vector2.One - flip) * .5f;
        }
        mat.SetShaderParameter("body_atlas", texture == null ? default(Variant) : texture);
        mat.SetShaderParameter("sample_body", texture != null);
        mat.SetShaderParameter("region", new Vector4(region.Position.X, region.Position.Y, region.Size.X, region.Size.Y));
        mat.SetShaderParameter("local_x", local.X);
        mat.SetShaderParameter("local_y", local.Y);
        mat.SetShaderParameter("local_origin", local.Origin);
    }

    internal static readonly Lazy<Shader> Light = new(() => new Shader
    {
        Code = """
            shader_type canvas_item;
            uniform bool focus; uniform bool dim; uniform bool halo; uniform bool violet;
            uniform float weight;
            void fragment() {
                float r = 2.0 * length(UV - vec2(0.5));
                float fade = 1.0 - smoothstep(0.58, 1.0, r);
                // Leave the translucent HUD bands and the edges of the stage untouched.
                fade *= smoothstep(0.20, 0.31, SCREEN_UV.y) * (1.0 - smoothstep(0.75, 0.82, SCREEN_UV.y));
                float dark = (dim ? 0.32 : 0.0) + (focus ? 0.24 * smoothstep(0.26, 0.53, r) : 0.0);
                float glow = halo ? 0.50 * (1.0 - smoothstep(0.08, 0.47, r)) : 0.0;
                vec3 hue = violet ? vec3(0.61, 0.31, 1.0) : vec3(1.0, 0.48, 0.11);
                COLOR = vec4(hue * glow / max(dark + glow, 0.001), max(glow, dark) * fade * weight);
            }
            """
    });

    internal static readonly Lazy<Shader> Fire = new(() => new Shader
    {
        Code = """
            shader_type canvas_item;
            uniform float tick; uniform float weight; uniform float rise;
            uniform vec2 grid;
            uniform bool violet;
            uniform bool sample_body;
            uniform sampler2D body_atlas : filter_nearest, repeat_disable;
            uniform vec4 region;
            uniform vec2 local_x; uniform vec2 local_y; uniform vec2 local_origin;

            float coverage(vec2 p) {
                vec2 q = floor(local_origin + local_x * p.x + local_y * p.y);
                if (any(lessThan(q, vec2(0.0))) || any(greaterThanEqual(q, region.zw))) return 0.0;
                if (!sample_body) return 1.0;
                return texelFetch(body_atlas, ivec2(region.xy + q), 0).a;
            }

            void fragment() {
                // Work in the same low-resolution grid as the figure. Backtrace
                // each flame along an upward curl to its own sprite, never the
                // neighboring atlas cell or the other fighter.
                vec2 p = floor(UV * grid) + 0.5;
                float flow = p.y + tick * 2.15;
                float curl = 1.9 * sin(flow * 0.27 + p.x * 0.09)
                    + 1.1 * sin(flow * 0.42 - p.x * 0.12);
                float lane = p.x + curl + 1.9 * sin(p.x * 0.19 + tick * 0.32);
                float ridge = 0.5 + 0.5 * cos(lane * 0.51);
                float fuel = 0.60 + 0.25 * sin(lane * 0.25 - tick * 0.54)
                    + 0.15 * sin(flow * 0.18 + lane * 0.44);
                float tongue = ridge * ridge * ridge * fuel;
                float rim = max(coverage(p + vec2(-1.0, 0.0)), coverage(p + vec2(1.0, 0.0)));
                rim = max(rim, coverage(p + vec2(0.0, 1.0)));
                float heat = rim * (0.10 + 0.28 * ridge);
                for (int i = 1; i <= 12; i++) {
                    float h = float(i) / 12.0;
                    if (h > tongue + 0.09) break;
                    vec2 source = p + vec2(curl * sqrt(h) * 1.8, h * rise);
                    heat = max(heat, coverage(source) * (tongue + 0.10 - h));
                }
                // Compact, stepped values at the fringe, then amber and ivory.
                // Occasional cool gaps split a tongue into rising flecks.
                float gust = sin(flow * 0.61 + lane * 0.84);
                heat *= 0.85 + 0.15 * gust;
                vec3 edge = violet ? vec3(0.50, 0.22, 0.98) : vec3(0.98, 0.31, 0.06);
                vec3 mid = violet ? vec3(0.77, 0.59, 1.0) : vec3(1.0, 0.74, 0.27);
                vec3 core = violet ? vec3(0.95, 0.89, 1.0) : vec3(1.0, 0.97, 0.91);
                vec3 rgb = mix(edge, mid, step(0.12, heat));
                rgb = mix(rgb, core, step(0.29, heat));
                float opacity = step(0.035, heat) * (0.32 + 0.32 * step(0.12, heat) + 0.35 * step(0.29, heat));
                float safe = smoothstep(0.20, 0.25, SCREEN_UV.y) * (1.0 - smoothstep(0.76, 0.82, SCREEN_UV.y));
                COLOR = vec4(rgb, weight * safe * opacity);
            }
            """
    });
}
