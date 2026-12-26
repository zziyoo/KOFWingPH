"""Bake the static lighting to vertex colors plus one wet asphalt material."""

from io import BytesIO

import numpy as np
from embreex.mesh_construction import TriangleMesh
from embreex.rtcore_scene import EmbreeScene
from PIL import Image

from geometry import unit

# Positions, linear RGB power, source radius. The street lamps use a small
# offset below the opaque glass casings so the casing cannot occlude the bulb.
LAMPS = [(-4.25, 3.44, -2.72), (4.63, 3.44, -2.72)]
LIGHTS = [
    *((x, y - 0.35, z, (8.4, 4.3, 1.6), 0.32) for x, y, z in LAMPS),
    (-2.38, 3.9, -3.55, (0.15, 3.9, 6.8), 0.75),
    (2.57, 3.54, -3.16, (8.4, 0.26, 0.48), 0.85),
    (4.38, 2.36, -3.68, (3.9, 1.05, 0.27), 0.85),
    (-1.48, 2.71, -9, (0.26, 3.3, 3.9), 0.44),
    (1.5, 3.15, -12.2, (9.8, 3.16, 0.94), 0.44),
    (-0.81, 1.9, -10.01, (0.26, 2.04, 3.18), 0.64),
    (0.4, 3.22, -18, (0.5, 3.5, 5.6), 1),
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


def bake(groups):
    scene = EmbreeScene()
    # Keep the Embree mesh handles alive until all rays have been traced.
    _geometry = [
        TriangleMesh(scene, p.astype("f"), f.astype("i"))
        for key, p, n, uv, f, rgb, mask in groups
        if key not in ("glow", "street")
    ]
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
            rgb[i] = color * 255
        yield key, p, normal, uv, faces, rgb


def street(g):
    """Use a dense local UV island around the fight line and a tiled distant strip."""
    source = "asphalt_03/textures/asphalt_03_diff_1k.jpg"
    raw = g.read(source)
    src = np.asarray(Image.open(BytesIO(raw)).convert("L"), dtype="f") / 74
    rng = np.random.default_rng(802)
    w, h = 2048, 1024
    x = np.linspace(-10, 10, w, dtype="f")[None, :]
    depths = [-32, -20, -11, -5, 5]
    rows = [0, 48, 144, 320, h]
    z = np.interp(np.arange(h) + 0.5, rows, depths).astype("f")[:, None]

    def field(cols, rows):
        noise = rng.standard_normal((rows, cols)).astype("f")
        return np.asarray(Image.fromarray(noise).resize((w, h), Image.Resampling.BICUBIC))

    grain = src[(z / 3 * 1024).astype(int) % 1024, (x / 3 * 1024).astype(int) % 1024]
    grit = field(747, 714) * 0.085 + field(1920, 982) * 0.113
    grain = np.clip(1.0 + (grain - 1) * 1.24 + grit, 0.02, 1.94)
    stains = field(23, 12) * 0.55 + field(64, 64) * 0.23 + field(250, 230) * 0.1
    wet = np.clip((stains - 0.05) * 3.0 + 0.24 + (1 - grain), 0, 1)
    asphalt = np.clip(0.9 * grain + 0.14 * stains, 0.33, 1.47)
    # Broken yellow lane marking and a thin edge of water along the kerb.
    paint = (z > -2.06) & (z < -1.99) & (np.abs(x) > 2) & (stains + 0.63 * grain > 0.4)
    color = asphalt[:, :, None] * np.array([45, 60, 78], "f")
    color[paint] *= (2.95, 1.73, 0.79)
    color *= 1 - 0.17 * wet[:, :, None]
    color += np.exp(-((x * 0.51) ** 2))[:, :, None] * (1 + wet[:, :, None]) * (1, 5, 9)
    # Pools, mirrored streaks and grain breakup stay anchored on the geometry
    # while the gameplay camera follows both players.
    jitter = field(32, 400) * 0.105 + field(170, 700) * 0.09
    for lx, lz, c in [
        (-4.25, -2.72, (120, 68, 19)),
        (4.63, -2.72, (120, 68, 19)),
        (-2.38, -3.55, (2, 69, 93)),
        (2.57, -3.16, (139, 9, 21)),
        (-0.7, -5, (13, 49, 58)),
        (0.94, -5, (86, 19, 3)),
    ]:
        dx = x - lx * (10 - z) / (10 - lz) + jitter
        pool = 0.59 * np.exp(-0.31 * ((x - lx) ** 2 + (z - lz) ** 2))
        streak = np.exp(-5 * dx**2) * 0.49 + np.exp(-35 * dx**2) * 0.46
        amount = pool * asphalt + (0.1 + 0.9 * wet) * streak * np.clip(0.95 - z * 0.15, 0.1, 1)
        amount *= np.clip((z - lz) * 0.37 + 1, 0, 1)
        color += amount[:, :, None] * c
    for lx, lz, c in [
        (-1.26, -9.2, (0, 115, 151)),
        (1.4, -12.6, (153, 55, 12)),
        (-0.6, -16, (10, 65, 97)),
        (0.5, -22, (48, 78, 94)),
    ]:
        pool = np.exp(-0.51 * ((x - lx) ** 2 + ((z - lz) * 0.4) ** 2))
        color += (pool * (0.47 * grain + 0.53 * wet))[:, :, None] * c
    for xx, zz, width, depth in [(-1.07, -7.17, 0.8, 0.53), (0.79, -13, 0.95, 2.5)]:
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
    g.textures["road"] = Image.open(BytesIO(raw)).convert("RGB").resize((512, 512))
    g.add(
        [(-18, -0.08, -32), (18, -0.08, -32), (18, -0.08, 8), (-18, -0.08, 8)],
        (0, 1, 0),
        np.array(uv) * (9, 10),
        [0, 2, 1, 0, 3, 2],
        "road",
        emission=[(160, 245, 255)] * 2 + [(116, 208, 255)] * 2,
    )
