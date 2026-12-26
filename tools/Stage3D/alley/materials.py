"""Offline surface baking. World coordinates +Y up, +Z toward the viewer."""

from io import BytesIO

import numpy as np
from PIL import Image, ImageFilter


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-8)


def read_map(g, path, mode="RGB"):
    return Image.open(BytesIO(g.read(path))).convert(mode)


def field(rng, w, h, cols, rows):
    density = rng.standard_normal((rows, cols)).astype("f")
    return np.asarray(Image.fromarray(density).resize((w, h), Image.Resampling.BICUBIC))


def bytes_rgb(a):
    return Image.fromarray(np.clip(a, 0, 255).astype("u1"))


def prop_surface(g, path):
    high = any(word in path for word in ("brick", "plaster", "graffiti", "concrete_wall"))
    size = 1024 if high else 512
    albedo = read_map(g, path)
    if "opacity" in path:
        # The condenser cover uses a monochrome grille mask.
        albedo = bytes_rgb(np.asarray(albedo, dtype="f") * 0.39 + 21)
    elif any(
        k in path
        for k in (
            "gutter",
            "asphalt",
            "fire_hydrant",
            "manhole",
            "trash_can",
            "aircon",
            "lamp_01",
            "utility_box",
            "rollershutter",
            "concrete_wall",
            "trashbag",
            "plastic_crate",
            "covered_car",
            "concrete_road_barrier",
        )
    ):
        normal_path = path.replace("_graffiti", "").replace("_diff_", "_nor_gl_")
        arm_path = normal_path.replace("_nor_gl_", "_arm_")
        normal = np.asarray(read_map(g, normal_path), dtype="f") / 127.5 - 1
        if "concrete_wall" in path:
            rough_path = arm_path.replace("_arm_", "_rough_")
            rough = np.asarray(read_map(g, rough_path, "L"), dtype="f") / 255
            ao = 1
        else:
            arm = np.asarray(read_map(g, arm_path), dtype="f") / 255
            rough, ao = arm[..., 1], arm[..., 0]
        # Broad sky key and tight glancing highlights in tangent space.
        # Localized light, occlusion and fog are added at mesh vertices.
        key = np.clip(0.79 * normal[..., 1] - 0.32 * normal[..., 0] + 0.56 * normal[..., 2], -0.34, 1)
        spec = np.maximum(key, 0) ** (8 + (1 - rough) * 36) * (1 - rough)
        lit = np.asarray(albedo, dtype="f") * ((0.67 + 0.63 * key) * (0.47 + 0.53 * ao))[..., None]
        if "covered_car" in path:
            lit += np.maximum(key[..., None], 0) ** 4 * (34, 41, 51) + (9, 14, 20)
        if "trashbag" in path:
            lit += np.array((9, 14, 22)) + np.maximum(key[..., None], 0) ** 5 * (65, 84, 111)
        albedo = bytes_rgb(lit + spec[..., None] * (84, 96, 121))
    if "graffiti" in path:
        # Original shutter is 1.08 m in X. Rebalance the UV texel density
        # of its sideways 2K decal when fitting a wide garage.
        return albedo.resize((768, 2048), Image.Resampling.LANCZOS).filter(
            ImageFilter.UnsharpMask(radius=1.6, percent=135, threshold=2)
        )
    return albedo.resize((size, size), Image.Resampling.LANCZOS)


def glazing(g, xyz, normal, faces, glass):
    # Weathered glazing with uneven backlight and silhouettes behind the panes.
    if "glass" not in g.textures:
        rng = np.random.default_rng(510)
        s = 512
        x, y = np.meshgrid(np.linspace(0, 1, s), np.linspace(0, 1, s))
        light = 0.55 + 0.065 * field(rng, s, s, 13, 3) + 0.041 * field(rng, s, s, 92, 4)
        light += 0.5 * np.exp(-8 * ((x - 0.63) ** 2 + (y - 0.37) ** 2))
        light *= 1 - 0.47 * np.clip((y - 0.68 + field(rng, s, s, 15, 4) * 0.034) * 8, 0, 1)
        light *= 0.75 + 0.25 * np.minimum(1, np.abs(np.sin(74 * y)) * 1.62)
        light += 0.18 * np.exp(-18 * (x - y - 0.26) ** 2)
        light += field(rng, s, s, 406, 367) * 0.041
        g.textures["glass"] = bytes_rgb(np.repeat((light * 252)[..., None], 3, axis=2))
    horizontal = xyz[:, 0] if np.ptp(xyz[:, 0]) > np.ptp(xyz[:, 2]) else xyz[:, 2]
    xy = np.column_stack((horizontal, -xyz[:, 1]))
    uv = 0.024 + 0.952 * (xy - xy.min(0)) / (np.ptp(xy, axis=0) + 1e-6)
    if xyz[:, 0].mean() < 0:
        uv[:, 0] = 1 - uv[:, 0]
    g.add(xyz, normal, uv, faces, "glass", emission=glass)


def wall_surface(g, scene, side, lights):
    """Reproject the hero brick and plaster faces onto world-space UV islands.

    Small occluders cast soft penumbrae on a 224^2 light mask. Normal, ambient
    occlusion, water streaks and roughness are resolved at the final resolution.
    """
    prefix = "modular_factory_facade" if side < 0 else "modular_urban_apartments_facade"
    suffix = "brick" if side < 0 else "plaster"
    z = -4.32 if side < 0 else -4.08
    name = f"{prefix}/textures/{prefix}_{suffix}"

    def tiled(kind):
        image = read_map(g, f"{name}_{kind}_1k.jpg")
        return np.tile(np.asarray(image.resize((512, 512), Image.Resampling.LANCZOS), dtype="f"), (2, 2, 1))

    rng = np.random.default_rng(317 + side)
    s = 1024
    albedo = tiled("diff")
    normals = unit(tiled("nor_gl") / 127.5 - 1)
    arm = tiled("arm") / 255
    stains = field(rng, s, s, 31, 18) * 0.15 + field(rng, s, s, 177, 6) * 0.18 + field(rng, s, s, 81, 62) * 0.1
    grime = np.clip(stains * 1.4 + 0.18, 0, 1)
    x0 = -8 if side < 0 else 2
    x = x0 + (np.arange(s, dtype="f")[None, :] + 0.5) * 6 / s
    y = 6.12 - (np.arange(s, dtype="f")[:, None] + 0.5) * 6 / s
    grime = np.clip(grime + np.exp(-np.maximum(0, y - 0.14) * 1.6) * 1.4, 0, 1)
    albedo *= 1 - grime[..., None] * (0.39, 0.37, 0.29)
    albedo *= 0.77 + 0.23 * arm[:, :, 0:1]
    wet = np.clip(0.23 + stains - 0.12 * arm[:, :, 1], 0, 0.9)
    rough = np.clip(arm[:, :, 1] * (1 - 0.47 * wet), 0.21, 0.95)
    # Shadow rays originate on the actual facade, in front of the flat wall.
    res = 224
    u, v = np.meshgrid((np.arange(res) + 0.5) / res, (np.arange(res) + 0.5) / res)
    origin = np.stack((x0 + 6 * u, 6.12 - 6 * v, np.full_like(u, z + 0.015)), axis=2).reshape(-1, 3).astype("f")
    total = np.zeros((s, s, 3), dtype="f")

    def soft(a):
        img = Image.fromarray(np.clip(a.reshape(res, res) * 255, 0, 255).astype("u1"))
        return (
            np.asarray(
                img.filter(ImageFilter.GaussianBlur(1)).resize((s, s), Image.Resampling.BICUBIC), dtype="f"
            )
            / 255
        )

    ao = np.zeros(len(origin))
    for _ in range(10):
        d = unit(rng.normal(size=origin.shape))
        d[:, 2] = np.abs(d[:, 2])
        ao += np.clip(scene.run(origin, d.astype("f"), query="DISTANCE") / 0.66, 0, 1)
    total += (0.04, 0.114, 0.19) * (0.20 + 0.8 * soft(ao / 10)[..., None])
    spec = np.zeros_like(total)
    view = unit(np.stack(np.broadcast_arrays(-x, 1.99 - y, 10 - z), axis=2).astype("f"))
    for lx, ly, lz, power, radius in lights:
        if lz <= z or lx * side < 0.2:
            continue
        visible = np.zeros(len(origin))
        for _ in range(7):
            direction = np.array((lx, ly, lz)) + rng.normal(0, 0.073, origin.shape) - origin
            visible += scene.run(origin, direction.astype("f"), query="DISTANCE") > 0.98
        visibility = 0.075 + 0.925 * soft(visible / 7)
        d = np.stack(np.broadcast_arrays(lx - x, ly - y, lz - z), axis=2).astype("f")
        distance2 = np.sum(d * d, axis=2)
        direction = unit(d)
        attenuation = visibility / (distance2 + radius**2)
        nl = np.maximum(np.sum(normals * direction, axis=2), 0)
        nh = np.maximum(np.sum(normals * unit(direction + view), axis=2), 0)
        shine = nh ** (6 + (1 - rough) ** 2 * 100) * (0.015 + 0.18 * wet)
        total += (nl * attenuation)[..., None] * power
        spec += (shine * attenuation)[..., None] * power
    linear = (albedo / 255) ** 2.2 * total * 0.78 + spec
    g.textures[suffix] = bytes_rgb(255 * (linear / (1 + linear)) ** 0.46)
