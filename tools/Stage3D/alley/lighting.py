"""Bake the static lighting to vertex colors plus one wet asphalt material."""

from functools import partial

import numpy as np
from embreex.mesh_construction import TriangleMesh
from embreex.rtcore_scene import EmbreeScene
from PIL import Image

from materials import field as random_field
from materials import prop_surface, read_map, unit, wall_surface

# Positions, linear RGB power, source radius. The street lamps use a small
# offset below the opaque glass casings so the casing cannot occlude the bulb.
CAR_ORIGIN = np.array([0.15, 0.0, -13.11])
CAR_YAW = -0.42
LAMPS = [(-4.25, 3.44, -2.72), (4.63, 3.44, -2.72)]
LIGHTS = [
    *((x, y - 0.35, z, (6.8, 3.82, 1.51), 0.32) for x, y, z in LAMPS),
    (-2.82, 2.56, -3.43, (0.12, 1.14, 2.14), 0.54),
    (-4.76, 2.56, -3.43, (0.12, 1.54, 2.18), 0.54),
    (-3.18, 4.84, -3.7, (0.16, 0.69, 1.48), 0.91),
    (2.16, 3.21, -3.25, (4.2, 0.061, 0.185), 0.67),
    (3.84, 2.41, -3.61, (2.56, 0.68, 0.19), 0.98),
    (-1.48, 2.71, -9, (0.26, 3.3, 3.9), 0.44),
    (1.5, 3.15, -12.2, (9.8, 3.16, 0.94), 0.44),
    (-1.35, 1.7, -10.51, (0.84, 3.46, 5.78), 0.85),
    (1.24, 2.09, -11.37, (8.91, 3.12, 1.33), 0.29),
    (0.4, 3.22, -18, (0.5, 3.5, 5.6), 1),
    (-1.01, 2.43, -18.81, (7.58, 2.41, 0.95), 0.66),
    (2.40, 4.64, -17.5, (0.54, 4.5, 9.0), 1.36),
]


def occlusion(scene, p, normal, samples):
    rng = np.random.default_rng(8119)
    seeds = unit(rng.standard_normal((samples, len(p), 3)))
    ambient = np.zeros((len(p), 1))
    for seed in seeds:
        direction = unit(normal + seed)
        distance = scene.run(p, direction.astype("f"), query="DISTANCE")
        ambient += 0.28 + 0.72 * np.clip(distance[:, None] / 1.2, 0, 1)
    return ambient / samples


def bake(groups, g):
    scene = EmbreeScene()
    # Keep the Embree mesh handles alive until all rays have been traced.
    _geometry = [
        TriangleMesh(scene, p.astype("f"), f.astype("i"))
        for key, p, n, uv, f, rgb, mask in groups
        if key not in ("glow", "street", "contact")
    ]
    wall_surface(g, scene, -1, LIGHTS)
    wall_surface(g, scene, 1, LIGHTS)
    for key, p, normal, uv, faces, tint, mask in groups:
        rgb = tint.copy().astype(float)
        i = ~mask
        if np.any(i):
            n = normal[i]
            o = (p[i] + n * 0.012).astype("f")
            ao = occlusion(scene, o, n, 16)
            bounce = (n[:, 1:2] * 0.52 + 0.82) * (0.7 + 0.3 * np.clip(p[i, 1:2] / 4, 0, 1))
            irradiance = bounce * ao * (0.041, 0.11, 0.204)
            for x, y, z, power, radius in LIGHTS:
                d = (x, y, z) - o
                r2 = (d * d).sum(axis=1, keepdims=True)
                incidence = np.maximum((n * unit(d)).sum(axis=1, keepdims=True), 0)
                hits = scene.run(o, d.astype("f"), query="DISTANCE")
                visible = np.where(hits[:, None] > 0.98, 1, 0.12)
                irradiance += visible * power * incidence / (r2 + radius**2)
            # Lift the darkest texture values in the distant alley. The back
            # buildings have cooler and softer silhouettes in suspended mist.
            mist = np.clip((-o[:, 2:3] - 4) / 14, 0, 1) * 0.77
            color = tint[i] * np.sqrt(irradiance) * 0.88
            color = color * (1 - mist) + (0.26, 0.52, 0.72) * mist
            if key and "covered_car" in key:
                # Hold some of the cool rim light through alley haze.
                color = np.sqrt(irradiance) * 1.31 + (0.11, 0.18, 0.25)
                color *= np.clip(o[:, 1:2] * 4.8 + 0.28, 0.28, 1)
            rgb[i] = color * 255
        yield key, p, normal, uv, faces, rgb


def street(g):
    """Use a dense local UV island around the fight line and a tiled distant strip."""
    source = "asphalt_03/textures/asphalt_03_diff_1k.jpg"
    src = np.asarray(read_map(g, source, "L"), dtype="f") / 74
    rng = np.random.default_rng(802)
    w, h = 2048, 1024
    x = np.linspace(-10, 10, w, dtype="f")[None, :]
    depths = [-32, -20, -11, -5, 5]
    rows = [0, 48, 144, 320, h]
    z = np.interp(np.arange(h) + 0.5, rows, depths).astype("f")[:, None]

    field = partial(random_field, rng, w, h)

    # Millimetre scale asphalt grain and sub-centimetre slopes above the
    # broader depressions that collect rain. Sampling is shared between the
    # optional view-dependent shader and this standalone offline GLB.
    ix = ((x / 2.85 + field(18, 25) * 0.015) * 1024).astype(int) % 1024
    iz = ((z / 2.85 + field(22, 23) * 0.025) * 1024).astype(int) % 1024
    arm = np.asarray(read_map(g, source.replace("_diff_", "_arm_")), dtype="f")[iz, ix] / 255
    normal = np.asarray(read_map(g, source.replace("_diff_", "_nor_gl_")), dtype="f")[iz, ix, :2] / 127.5 - 1
    normal[:, :, 1] *= -1
    grain = np.clip((src[iz, ix] * (arm[:, :, 0] + 0.24) - 0.96) * 1.28 + 1, 0.22, 1.85)
    urban = field(16, 11) * 0.36 + field(43, 36) * 0.17 + field(90, 126) * 0.124 + field(370, 410) * 0.067
    depression = -urban + (1 - grain) * 0.26
    depression += 0.39 * np.exp(-8 * (z + 1.64) ** 2) * (np.abs(x) > 1.94)
    puddle = np.clip((depression - 0.21) * 5.2, 0, 1)
    wet = np.clip(0.34 + 0.21 * depression + 0.48 * puddle + (0.8 - arm[:, :, 1]) * 0.69, 0.045, 1)
    rough = np.clip(arm[:, :, 1] - 0.644 * wet, 0.1, 0.97)
    slope = normal * (1.3 - 0.94 * puddle[:, :, None])
    slope[:, :, 0] += 0.019 * field(117, 162)
    slope[:, :, 1] += 0.012 * field(56, 315)
    mask = np.dstack((128 + 160 * slope, wet * 255))
    g.road_mask = Image.fromarray(np.clip(mask, 0, 255).astype("u1")).resize(
        (1024, 512), Image.Resampling.LANCZOS
    )
    # Deeper puddles have weaker diffuse return and sharper reflected strips.
    asphalt = grain * (1 - 0.44 * wet) * (1 + 0.24 * urban)
    color = asphalt[:, :, None] * np.array([39, 54, 66], "f")
    paint = (z > -2.03) & (z < -1.94) & (np.abs(x) > 2.34) & (urban + grain * 0.68 > 0.43)
    paint |= (z > -1.85) & (z < -1.806) & (np.abs(x) > 2.46) & (urban + grain * 0.48 > 0.51)
    color[paint] *= (3.64, 2.17, 0.88)
    color += np.exp(-((x * 0.63) ** 2))[:, :, None] * (0.35 + wet[:, :, None]) * (3, 9, 14)
    jitter = field(132, 697) * 0.037 + field(41, 420) * 0.084
    for lx, lz, c, spread in [
        (-4.25, -2.72, (187, 112, 42), 1.03),
        (4.63, -2.72, (186, 109, 34), 1.01),
        (-4.18, -3.53, (4, 108, 151), 2.2),
        (-2.82, -3.53, (3, 76, 116), 1.48),
        (2.16, -3.04, (176, 8, 27), 0.91),
        (3.71, -3.45, (147, 46, 2), 1.16),
        (-1.56, -8.11, (11, 110, 149), 1.11),
        (1.56, -13.59, (91, 41, 3), 0.87),
    ]:
        dx = x - lx * (10 - z) / (10 - lz) + jitter + 0.81 * slope[:, :, 0]
        width = (0.06 + rough * 0.58) * spread
        spec = 1 / (1 + (dx / width) ** 2) ** 1.42
        pool = 0.47 * np.exp(-0.37 * ((x - lx) ** 2 + (z - lz) ** 2))
        streak = spec * (0.12 + 0.79 * wet + 0.51 * puddle) * np.clip(0.86 - 0.22 * z, 0.07, 1)
        streak *= np.clip(1 + slope[:, :, 1] * 5.71 + field(140, 816) * 0.19, 0.05, 1.79)
        color += (pool * asphalt + streak * np.clip((z - lz) * 0.38 + 1, 0, 1))[:, :, None] * c
    # Silt and broken mineral edges where water meets dry asphalt.
    color += (np.exp(-(((depression - 0.24) * 20) ** 2)) * grain)[:, :, None] * (9, 14, 16)
    for lx, lz, c in [
        (-1.26, -9.2, (0, 115, 151)),
        (1.4, -12.6, (153, 55, 12)),
        (-0.6, -16, (10, 65, 97)),
        (0.5, -22, (48, 78, 94)),
    ]:
        pool = np.exp(-0.51 * ((x - lx) ** 2 + ((z - lz) * 0.4) ** 2))
        color += (pool * (0.47 * grain + 0.53 * wet))[:, :, None] * c
    # The wheelbase and shadow share the car's translation and yaw. A
    # dark contact patch under each tyre remains visible from the far wall.
    horizontal = (x - CAR_ORIGIN[0]) * np.cos(CAR_YAW) - (z - CAR_ORIGIN[2]) * np.sin(CAR_YAW)
    longitudinal = (x - CAR_ORIGIN[0]) * np.sin(CAR_YAW) + (z - CAR_ORIGIN[2]) * np.cos(CAR_YAW)
    footprint = np.maximum(np.abs(horizontal) / 0.98, np.abs(longitudinal) / 2.26)
    color *= 1 - 0.94 * np.exp(-(np.minimum(2.0, footprint * 0.76) ** 8))[:, :, None]
    contact = np.exp(-(((np.abs(horizontal) - 0.73) / 0.39) ** 2) - ((np.abs(longitudinal) - 1.29) / 0.52) ** 2)
    color *= 1 - 0.83 * contact[:, :, None]
    for xx, zz, width, depth in [(-1.07, -7.17, 0.82, 0.56)]:
        color *= 1 - 0.77 * np.exp(-(((x - xx) / width) ** 2) - ((z - zz) / depth) ** 2)[:, :, None]
    color *= 1 - 0.64 * (np.exp(-np.abs(np.abs(x) - 1.98) * 3) * (z < -4))[:, :, None]
    # Contact shadows at lamp feet and pavement edges.
    for lx, ly, lz in LAMPS:
        shadow = np.exp(-4.8 * ((x - lx) ** 2 + (z - lz) ** 2))
        color *= 1 - 0.86 * shadow[:, :, None]
    color *= 1 - 0.6 * (np.exp(-np.abs(z + 2.22) * 7) * (np.abs(x) > 2))[:, :, None]
    g.textures["street"] = Image.fromarray(np.clip(color, 0, 255).astype("u1"))
    uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
    for i, near in enumerate(depths[1:]):
        far = depths[i]
        a, b = rows[i] / h, rows[i + 1] / h
        g.add(
            [(-10, 0, far), (10, 0, far), (10, 0, near), (-10, 0, near)],
            (0, 1, 0),
            [(0, a), (1, a), (1, b), (0, b)],
            [0, 2, 1, 0, 3, 2],
            "street",
            emission=255,
        )
    # A single unobstructed extension, also under the hero patch. Avoid a
    # visible seam at the end of the central street by matching the far tint.
    concrete = "cracked_concrete_wall/textures/cracked_concrete_wall_diff_1k.jpg"
    g.textures["road"] = prop_surface(g, concrete)
    g.add(
        [(-18, -0.08, -32), (18, -0.08, -32), (18, -0.08, 8), (-18, -0.08, 8)],
        (0, 1, 0),
        np.array(uv) * (9, 10),
        [0, 2, 1, 0, 3, 2],
        "road",
        emission=[(160, 245, 255)] * 2 + [(116, 208, 255)] * 2,
    )
