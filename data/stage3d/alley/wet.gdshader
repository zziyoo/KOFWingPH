shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, fog_disabled;

// World-locked asphalt normals and water coverage, stored as DATA (not sRGB).
uniform sampler2D road_mask : repeat_disable, filter_linear_mipmap_anisotropic;
uniform float intensity : hint_range(0.0, 2.0) = 1.0;
varying vec3 surface;

void vertex() {
    surface = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// The moving crest is contained inside its own cell. No screen-space
// noise or time-dependent offset of the ground, camera or character canvas.
vec2 ripple(vec2 p, float t) {
    vec2 cell = floor(p);
    vec3 h = fract(cell.xyx * vec3(.1031, .1030, .0973));
    h += dot(h, h.yzx + 33.33);
    vec3 seed = fract((h.xxy + h.yzz) * h.zyx);
    vec2 d = fract(p) - (.37 + seed.xy * .26);
    float r = length(d);
    float age = fract(t * .65 + seed.z);
    float offset = (r - .46 * age) * 22.0;
    float fade = smoothstep(0.0, .06, age) * (1.0 - smoothstep(.23, .67, age));
    return d / max(.01, r) * (offset * exp(-offset * offset) * fade);
}

// Anisotropic microfacet lobe in world space. The longer axis follows
// the shallow viewing angle. Larger puddles give a narrower reflection.
float glint(vec3 lamp, vec3 p, vec3 eye, vec2 slope, float roughness) {
    vec3 l = lamp - p;
    vec3 half_dir = normalize(eye + normalize(l));
    vec2 v = (half_dir.xz - slope) / vec2(.044 + .099 * roughness, .30 + .23 * roughness);
    return exp(-dot(v, v)) * (38.0 / (dot(l, l) + 24.0));
}

void fragment() {
    // Match the near UV island of the street mesh (rows 320..1024).
    vec2 uv = vec2(surface.x * .05 + .5, .3125 + (surface.z + 5.0) * .06875);
    vec3 data = texture(road_mask, uv).rgb;
    float water = data.b;
    vec2 slope = (data.rg - vec2(128.0 / 255.0)) * 1.594;
    float pools = smoothstep(.48, .84, water);
    if (VIEWPORT_SIZE.x >= 960.0) {
        slope += ripple(surface.xz * 1.93, TIME) * (.115 * pools);
    }
    float rough = 1.0 - water;
    vec3 eye = normalize(CAMERA_POSITION_WORLD - surface);
    // The lamp coordinates come from the offline bake. Only the glancing
    // highlights are added here. Occlusion, bounce and broad spill live in the GLB.
    vec3 light = vec3(.43, .22, .067) * (
        glint(vec3(-4.25, 3.44, -2.72), surface, eye, slope, rough) +
        glint(vec3(4.63, 3.44, -2.72), surface, eye, slope, rough));
    light += vec3(.42, .021, .056) * glint(vec3(2.16, 3.21, -3.25), surface, eye, slope, rough);
    light += vec3(.21, .047, .012) * glint(vec3(3.84, 2.41, -3.61), surface, eye, slope, rough);
    light += vec3(.009, .22, .30) * glint(vec3(-3.18, 2.56, -3.43), surface, eye, slope, rough);
    light += vec3(.014, .33, .43) * glint(vec3(-1.48, 2.71, -9.0), surface, eye, slope, rough);
    light += vec3(.58, .16, .056) * glint(vec3(1.5, 3.15, -12.2), surface, eye, slope, rough);
    float fresnel = .04 + .96 * pow(1.0 - clamp(eye.y, .0, 1.0), 5.0);
    float edge = smoothstep(-4.9, -2.0, surface.z) * (1.0 - smoothstep(3.5, 4.9, surface.z));
    ALBEDO = light * intensity * (.38 + fresnel) * (.12 * water + .85 * pools);
    ALPHA = edge;
}
