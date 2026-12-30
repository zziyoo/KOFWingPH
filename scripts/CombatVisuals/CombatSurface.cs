using Godot;

namespace NewKOF;

/// Temporarily replace a single CanvasItem material. Always give it back before
/// the next AIR projection, so J can swap banks and snapshot its own ghosts.
internal sealed class CombatSurface
{
    private CanvasItem? _target;
    private Material? _previous;
    private ShaderMaterial? _body;

    internal void Restore()
    {
        if (_target == null) return;
        if (GodotObject.IsInstanceValid(_target)) _target.Material = _previous;
        _target = null;
        _previous = null;
    }

    internal static void BindTable(Texture2D? table, ShaderMaterial output)
    {
        output.SetShaderParameter("use_table", table != null);
        output.SetShaderParameter("painted", table == null ? default(Variant) : table);
    }

    internal void Show(CanvasItem target, PaletteSample sample, bool reduced, Texture2D? table = null)
    {
        Restore();
        _body ??= new ShaderMaterial { Shader = BodyShader.Value };
        _previous = target.Material;
        _target = target;
        BindTable(table, _body);
        _body.SetShaderParameter("geometry", target is ColorRect);
        var (rule, t) = sample;
        float Offset(int c) => (reduced ? rule.Add[c] : rule.Offset(c, t)) / 255f;
        _body.SetShaderParameter("offset_rgb", new Vector3(Offset(0), Offset(1), Offset(2)));
        _body.SetShaderParameter("gain", new Vector3(rule.Mul[0], rule.Mul[1], rule.Mul[2]) / 256f);
        _body.SetShaderParameter("saturation", rule.Color / 256f);
        _body.SetShaderParameter("invert_all", rule.Invertall && !reduced);
        // Only authored previews request a tail. A sourced PalFX retains full
        // strength through its last tick. Fade toward this seat's painted RGB.
        float fade = rule.PreviewFadeTicks == 0 ? 1f
            : Math.Min(1f, (rule.Time - t) / (rule.PreviewFadeTicks + 1f));
        _body.SetShaderParameter("strength", fade * (reduced ? .35f : 1f));
        target.Material = _body;
    }

    internal static readonly Lazy<Shader> BodyShader = new(() => new Shader
    {
        Code = $$"""
            shader_type canvas_item;
            {{BlendEffect.LookupCode}}
            uniform vec3 offset_rgb;
            uniform vec3 gain;
            uniform float saturation;
            uniform bool invert_all;
            uniform bool geometry;
            uniform float strength;
            varying vec3 tint;
            void vertex() { tint = COLOR.rgb; }
            void fragment() {
                if (COLOR.a > 0.0) {
                    vec3 raw = geometry ? COLOR.rgb : lookup_rgb(texture(TEXTURE, UV).rgb);
                    vec3 c = invert_all ? 1.0 - raw : raw;
                    float gray = dot(c, vec3(1.0 / 3.0));
                    c = mix(vec3(gray), c, saturation);
                    c = clamp((c + offset_rgb) * gain, vec3(0.0), vec3(1.0));
                    COLOR.rgb = mix(raw, c, strength) * (geometry ? vec3(1.0) : tint);
                }
            }
            """
    });
}

// Restore the source material for J's ApplyPaint before applying the next
// atlas frame. The blend and its back-buffer copy belong to this effect only.
internal sealed class CompanionBlend
{
    private readonly ShaderMaterial _blend;
    private Material? _source;
    private readonly Sprite2D _sprite;

    internal CompanionBlend(Sprite2D sprite, ClipBlend config)
    {
        _sprite = sprite;
        _source = sprite.Material;
        BlendEffect.Install(sprite, BlendEffect.Parse(config.Mode), config.Premultiplied);
        _blend = (ShaderMaterial)sprite.Material;
    }

    internal void Before() => _sprite.Material = _source;
    internal void After(Texture2D? table)
    {
        _source = _sprite.Material;
        CombatSurface.BindTable(table, _blend);
        _sprite.Material = _blend;
    }
}
