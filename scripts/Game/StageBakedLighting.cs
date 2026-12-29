using Godot;
using Alpha = Godot.BaseMaterial3D.TransparencyEnum;

namespace NewKOF.Game;

/// <summary>
/// These two sets bake linear light into COLOR_0. Forward+ multiplies in linear
/// space, but Compatibility's unshaded path multiplies the encoded texel by
/// the linear bake. Reconstruct the linear product before encoding for display.
/// </summary>
internal sealed class StageBakedLighting
{
    private readonly bool _low;
    private readonly Dictionary<Alpha, Shader> _shaders = new();

    private StageBakedLighting(bool low) => _low = low;

    public static StageBakedLighting? ForScene(string path, bool low) =>
        (path is "res://data/stage3d/alley/scene.glb" or "res://data/stage3d/forest/scene.glb")
        && RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility"
            ? new StageBakedLighting(low) : null;

    public ShaderMaterial? CreateMaterial(BaseMaterial3D source)
    {
        var alpha = source.Transparency;
        if (source.ShadingMode != BaseMaterial3D.ShadingModeEnum.Unshaded ||
            source.CullMode != BaseMaterial3D.CullModeEnum.Disabled ||
            alpha is not (Alpha.Disabled or Alpha.Alpha or Alpha.AlphaDepthPrePass or Alpha.AlphaScissor))
            return null;

        if (!_shaders.TryGetValue(alpha, out var shader))
            _shaders.Add(alpha, shader = new Shader { Code = ShaderCode(alpha) });
        var material = new ShaderMaterial { Shader = shader, RenderPriority = source.RenderPriority };
        // The two untextured surfaces use just the vertex bake and a white texel.
        if (source.AlbedoTexture is { } texture)
            material.SetShaderParameter("albedo_map", texture);
        if (alpha == Alpha.AlphaScissor)
            material.SetShaderParameter("cutoff", source.AlphaScissorThreshold);
        return material;
    }

    private string ShaderCode(Alpha alpha)
    {
        // Writing ALPHA on opaque surfaces would route them to the transparent pass.
        bool cutout = alpha == Alpha.AlphaScissor;
        bool coverage = cutout && !_low;
        string mode = coverage ? ", alpha_to_coverage" :
            alpha == Alpha.AlphaDepthPrePass ? ", depth_prepass_alpha" : "";
        string filter = _low ? "filter_linear_mipmap" : "filter_linear_mipmap_anisotropic";
        string opacity = alpha switch
        {
            Alpha.Disabled => "",
            Alpha.AlphaScissor => "ALPHA = texel.a * COLOR.a;",
            _ => AlleyOpacity
        };
        return $$"""
            shader_type spatial;
            render_mode unshaded, cull_disabled{{mode}};
            uniform sampler2D albedo_map : hint_default_white, repeat_enable, {{filter}};
            {{(cutout ? "uniform float cutoff;" : "")}}

            vec3 decode_texel(vec3 c) {
                return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), greaterThan(c, vec3(0.04045)));
            }

            vec3 encode_light(vec3 c) {
                return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, greaterThan(c, vec3(0.0031308)));
            }

            void fragment() {
                vec4 texel = texture(albedo_map, UV);
                ALBEDO = encode_light(decode_texel(texel.rgb) * COLOR.rgb);
                {{opacity}}
                {{(cutout ? "ALPHA_SCISSOR_THRESHOLD = cutoff;" : "")}}
                {{(coverage ? "ALPHA_ANTIALIASING_EDGE = cutoff * 0.7; ALPHA_TEXTURE_COORDINATE = UV * vec2(textureSize(albedo_map, 0));" : "")}}
            }
            """;
    }

    // Only the alley's white alpha masks (glows and contact shadows) blend in
    // the sRGB target. Approximate linear compositing at a representative dark
    // backdrop without a screen copy. For a square-root transfer, solve
    // mix(b, sqrt(L), a') = sqrt(mix(b*b, L, a)) for a'. Rationalizing keeps
    // it stable even when L == b*b. A single weight preserves the source hue.
    private const string AlleyOpacity = """
        float a = texel.a * COLOR.a;
        float peak = max(max(COLOR.r, COLOR.g), COLOR.b);
        const float backdrop = 0.16;
        ALPHA = a * (sqrt(peak) + backdrop) / (sqrt(mix(backdrop * backdrop, peak, a)) + backdrop);
        """;
}
