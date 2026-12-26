"""Layout in glTF metres. The two fighters stand at Y=0, Z=0."""

import math

import numpy as np
from PIL import Image

from lighting import CAR_ORIGIN, CAR_YAW, LAMPS, street
from materials import unit

FACTORY = "modular_factory_facade"
FLATS = "modular_urban_apartments_facade"
ESCAPE = "modular_fire_escape"
UV = np.array([(0, 0), (1, 0), (1, 1), (0, 1)])
QUAD = [0, 1, 2, 0, 2, 3]


def panel(g, center, a, b, color, tex=None, uv=UV):
    v = (UV - 0.5) @ np.array([a, b]) + center
    g.add(v, unit(np.cross(a, b)), uv, QUAD, tex, emission=color)


def box(g, center, size, color, tex=None):
    for i in range(3):
        dims = np.diag(size)
        for sign in (-1, 1):
            face = center + sign * dims[i] * 0.5
            a, b = sign * dims[(i + 1) % 3], dims[(i + 2) % 3]
            gain = 1 if i == 2 else 0.66 if i == 0 else (1.42 if sign == 1 else 0.41)
            uv = UV * (max(np.linalg.norm(a), 0.33), max(np.linalg.norm(b), 0.33))
            panel(g, face, a, b, gain * np.array(color), tex, uv)


def wire(g, coords, width=0.018, color=(14, 18, 23)):
    """Tube fittings and sagging cables. Cross sections are tangent-aligned."""
    p = np.asarray(coords)
    direction = unit(np.gradient(p, axis=0))
    front = (0, 0, 1) if abs(direction[:, 2]).max() < 0.95 else (0, 1, 0)
    a = unit(np.cross(direction, front))
    b = np.cross(direction, a)
    count = 6
    angle = (np.arange(count) * math.tau / count)[None, :, None]
    n = a[:, None, :] * np.cos(angle) + b[:, None, :] * np.sin(angle)
    points = p[:, None, :] + n * width
    j = np.arange(count * (len(p) - 1))
    k = j - j % count + (j + 1) % count
    indices = np.column_stack((j, k, k + count, j, k + count, j + count))
    normals = n.reshape(-1, 3)
    shade = 0.84 + 0.4 * normals[:, 1:2] + 0.18 * normals[:, 2:3]
    g.add(points.reshape(-1, 3), normals, 0, indices, emission=shade * color)


def glow(g, pos, color, w, h):
    if "glow" not in g.textures:
        y, x = np.mgrid[-1:1:128j, -1:1:128j]
        r = np.sqrt(x * x + y * y)
        a = np.maximum(0, np.exp(-4 * r) - np.exp(-4))
        pixels = np.full((128, 128, 4), 255, np.uint8)
        pixels[:, :, 3] = np.round(193 * a)
        g.textures["glow"] = Image.fromarray(pixels)
    panel(g, pos, (w, 0, 0), (0, h, 0), color, "glow")


def contact(g, x, z, w, h, height=0.126):
    """Tight dark footprint with a soft, low-contrast penumbra."""
    if "contact" not in g.textures:
        v, u = np.mgrid[-1:1:64j, -1:1:64j]
        r2 = u * u + v * v
        pixels = np.full((64, 64, 4), 255, np.uint8)
        pixels[:, :, 3] = np.clip(232 * np.exp(-4 * r2) + 76 * np.exp(-17 * r2) - 4, 0, 255).astype("u1")
        g.textures["contact"] = Image.fromarray(pixels)
    panel(g, (x, height, z), (w, 0, 0), (0, 0, h), (4, 7, 10), "contact")


def facades(g):
    # Pivot for each 3 m module is its lower right corner. The left factory
    # and the right tenement have different setbacks and opening rhythms.
    warm = (208, 139, 71)
    cool = (42, 92, 127)
    module = g.place
    for x in (-2, -5):
        module(FACTORY, "cornice01_standard_standard_01", (x, 3.12, -4.31))
        bay = "window_centered_double_02" if x == -2 else "window_centered_large_01"
        module(FACTORY, "wall_" + bay, (x, 3.12, -4.32), facade="brick")
        module(FACTORY, bay, (x, 3.12, -4.32), glass=cool if x == -2 else warm)
        if x == -2:
            module(FACTORY, "wall_pier_standard_01", (x, 0.12, -4.31))
        module(FACTORY, "wall_pier_standard_01", (x, 3.12, -4.31))
    module(FACTORY, "wall_door_garage_centered_01", (-2, 0.12, -4.32), facade="brick")
    module(FACTORY, "door_garage_centered_01", (-2, 0.12, -4.32))
    module(FACTORY, "dado_garage_centered_01", (-2, 0.12, -4.31))
    module(
        "rollershutter_door",
        "rollershutter_door_graffiti",
        (-4.99, 0.12, -4.21),
        scale=(2.88, 1.06, 1),
        tint=0.84,
    )
    for x, kind in [(5, "door_window_small_02"), (8, "window_centered_double_03")]:
        module(FLATS, "wall_" + kind, (x, 0.12, -4.08), target=1300, facade="plaster")
        module(
            FLATS,
            kind,
            (x, 0.28 if x == 5 else 0.12, -4.08),
            scale=(1, 0.93 if x == 5 else 1, 1),
            glass=(249, 172, 88) if x == 5 else cool,
        )
        module(FLATS, "cornice_standard_standard_01", (x, 3.08, -4.05))
        style = "window_centered_large_02" if x == 5 else "window_centered_small_03"
        module(FLATS, "wall_" + style, (x, 3.12, -4.08), target=1400, facade="plaster")
        module(FLATS, style, (x, 3.12, -4.08), glass=warm if x == 5 else (34, 58, 82))
    # Stone threshold and recessed approach. Keep the curb clear.
    for i in range(2):
        box(
            g,
            (3.09, 0.155 + i * 0.083, -3.84 - i * 0.105),
            (1.57 - 0.085 * i, 0.082, 0.72 - i * 0.205),
            (119, 91, 87),
            "road",
        )
    # Offset matching facade modules down the two sides. Only flat wall
    # fields accept heavy simplification, leaving the recessed frames intact.
    for side, front in [(-1, -4.32), (1, -4.08)]:
        for bay in range(2):
            z = front - 3 * (bay + (1 if side < 0 else 0))
            yaw = -side * math.pi / 2
            for y in [0.12, 3.12]:
                kind = "window_centered_large_01" if y > 1 else "door_window_small_01"
                module(FACTORY, "wall_" + kind, (side * 2, y, z), yaw, target=485)
                module(FACTORY, kind, (side * 2, y, z), yaw, glass=warm if side * (bay - 0.5) > 0 else cool)
        wall = g.surface(f"{FACTORY}/textures/{FACTORY}_brick_diff_1k.jpg")
        # Staggered upper storeys and angled side returns rather than flat
        # rows of window quads. Backing is recessed behind the original bays.
        box(g, (side * 9.1, 6.2, -12), (13.8, 12.5, 14.58), (47, 74, 103), wall)
        box(g, (side * 11, 5.9, front - 0.69), (6.04, 12, 0.69), (49, 74, 111), wall)
        for i in range(2):
            x = -2 - 3 * i if side < 0 else 5 + 3 * i
            high = "window_centered_medium_03" if i == 0 else "window_centered_double_01"
            module(FACTORY, "wall_" + high, (x, 6.12, front), target=550, tint=0.54)
            module(FACTORY, high, (x, 6.12, front), target=360, glass=(31, 58, 77))
            module(FACTORY, "cornice02_standard_standard_01", (x, 6.12, front))
            module(FACTORY, "wall_standard_standard_01", (x, 9.12, front), target=50, tint=0.46)
        edge = -8 if side < 0 else 11
        for j, kind in enumerate(("door_window_small_01", "window_centered_large_01")):
            y = 0.12 + j * 3
            module(FACTORY, "wall_" + kind, (edge, y, front + 0.17), target=490, tint=0.64)
            module(FACTORY, kind, (edge, y, front + 0.17), glass=(58, 91, 111))
        for j in range(3):
            yaw = -side * math.pi / 2
            for k in range(2):
                z = front - 6 - 3 * (j + (side < 0))
                kind = ["window_centered_small_03", "window_centered_double_02", "door_window_small_01"][
                    (j + k) % 3
                ]
                loc = (side * 2.063, 0.12 + 3 * k, z)
                module(FACTORY, "wall_" + kind, loc, yaw, target=360)
                module(
                    FACTORY, kind, loc, yaw, glass=(173, 115, 68) if (j + k + side) % 4 == 1 else (39, 72, 84)
                )
        xs = (2.07, 7.13) if side < 0 else (5.16, 7.85)
        for x in xs:
            drain(g, side * x, front)
    # Ironwork is actually offset from the wall, including a ladder.
    module(ESCAPE, "modular_fire_escape_platform_bottom", (-4.42, 3.11, -3.34))
    module(ESCAPE, "modular_fire_escape_railing_bottom", (-4.33, 3.87, -3.14))
    module(ESCAPE, "modular_fire_escape_ladder_bottom", (-6.25, 4.97, -2.81))
    module(ESCAPE, "modular_fire_escape_stairs", (-4.84, 5.45, -3.18), target=2100)


def drain(g, x, z):
    asset = "modular_metal_gutter"
    face = z + 0.173

    def module(k, y, offset, target, yaw=0, scale=1):
        g.place(asset, asset + "_" + k, (x, y, face + offset), yaw, scale, target=target)

    module("outlet", 0.409, 0.094, 340, math.pi)
    for y in (0.5, 2.5, 4.5):
        module("section", y, 0, 235, scale=(1, 2.01, 1))
        module("coupler", y - 0.04, 0, 143)
        module("bracing", y + 0.24, -0.176, 144)
    module("funnel", 6.49, 0, 312)
    for ix in (0, 1):
        g.place(asset, asset, (x - 1.51 * ix, 6.85, face), target=162)


def sidewalk(g):
    """Irregular concrete joints, water-darkened faces and broken arrises."""
    rng = np.random.default_rng(88271)
    for side in (-1, 1):
        box(g, (side * 7.5, 0.032, -3.36), (11, 0.14, 1.98), (27, 35, 46), "road")
        box(g, (side * 2.32, 0.04, -11.93), (0.68, 0.15, 15.84), (33, 49, 71), "road")
        # The top surface receives light pools while the riser falls into
        # shadow at the gutter. Use world UVs instead of resetting per slab.
        x0 = 2.0
        while x0 < 12.46:
            length = rng.uniform(0.48, 1.24)
            x1 = x0 + length
            x = (x0 + x1) * 0.5 * side
            top = rng.uniform(0.111, 0.12)
            warm = math.exp(-0.41 * (x - side * 4.32) ** 2)
            base = np.array([32 + 94 * warm, 48 + 58 * warm, 79 + 8 * warm]) * rng.uniform(0.81, 1)
            box(g, (x, top - 0.058, -3.34), (length - 0.008, 0.116, 1.88), base * 0.79, "road")
            xpos = np.linspace(side * (x0 + 0.005), side * (x1 - 0.006), 8)
            z = rng.uniform(-2.214, -2.192, len(xpos))
            y = rng.uniform(0.12, 0.145, len(xpos))
            chip = rng.integers(1, len(xpos) - 1)
            y[chip] -= rng.uniform(0.009, 0.055)
            z[chip] -= rng.uniform(0.006, 0.032)
            y[[0, -1]] -= 0.011
            profiles = [(-0.03, z - 0.018), (0.026, z), (y - 0.035, z), (y, z - 0.023), (y, -2.41)]
            for i in range(len(profiles) - 1):
                points = []
                for yy, zz in profiles[i : i + 2]:
                    points.extend(np.column_stack(np.broadcast_arrays(xpos, yy, zz)))
                pts = np.asarray(points)
                width = len(xpos)
                idx = [[k, k + 1, k + width, k + width, k + 1, k + 1 + width] for k in range(width - 1)]
                uv = np.column_stack((pts[:, 0], -pts[:, 1] + pts[:, 2])) * 0.52
                # Retain a continuous chipped highlight along the bevel.
                factor = [0.24, 0.83, 1.84, 1.18][i]
                normal = [(0, 0, 1), (0, 0, 1), (0, 0.707, 0.707), (0, 1, 0)][i]
                g.add(pts, normal, uv, idx, "road", emission=base * factor)
            x0 = x1
        # Creeping weeds, fragments of fallen leaves and crumbling aggregate
        # stay in the gutter clear of the entire gameplay plane.
        for x in (2.21, 2.77, 4.79, 6.12, 7.82):
            for _ in range(rng.integers(7, 17)):
                px = x * side + rng.normal(0, 0.08)
                z = rng.uniform(-2.188, -2.162)
                size = rng.uniform(0.036, 0.159)
                sway = rng.normal(0, 0.045)
                leaf = [
                    (px - 0.009, 0.002, z),
                    (px + 0.009, 0.002, z),
                    (px + sway * 0.4 - 0.008, size * 0.7, z + 0.01),
                    (px + sway * 0.4 + 0.008, size * 0.7, z + 0.01),
                    (px + sway, size, z + 0.035),
                ]
                color = np.array((62, 83, 51)) * rng.uniform(0.49, 1.31)
                g.add(leaf, (0, 0, 1), 0, [0, 1, 2, 2, 1, 3, 2, 3, 4], emission=color)
        for _ in range(130):
            x = side * rng.uniform(2.0, 7.88)
            z = -2.184 + rng.exponential(0.095)
            radius = rng.uniform(0.008, 0.05)
            pts = [
                (x - radius, 0.005, z + 0.017),
                (x + 0.014, 0.01, z - 0.024),
                (x + radius, 0.009, z + 0.023),
                (x, 0.035, z),
            ]
            shade = rng.choice([(42, 38, 35), (96, 78, 53), (59, 67, 72), (110, 96, 71)])
            color = np.array([shade * 0.41, shade * 0.63, shade * 0.5, shade])
            g.add(pts, (0, 1, 0), 0, [0, 1, 3, 1, 2, 3, 2, 0, 3], emission=color)


def details(g):
    g.place("utility_box_01", "utility_box_01_box", (-2.54, 0.12, -3.88), -0.13, target=1930)
    for x, z in [(-2.96, -0.94), (5.26, 0.68)]:
        for k in ("water_manhole_cover_frame", "water_manhole_cover"):
            g.place("water_manhole_cover", k, (x, -0.007, z), 0.27, scale=(1, 0.65, 1), tint=1.74)
    for pos, yaw in [((5.75, 3.65, -3.79), 0.03), ((-2.87, 1.96, -4.01), -0.01), ((-1.78, 2.28, -11), 1.57)]:
        g.place("exterior_aircon_unit", "exterior_aircon_unit_rusted", pos, yaw, target=2150)
    rng = np.random.default_rng(841)
    sidewalk(g)
    for x, y, z in LAMPS:
        g.place("street_lamp_01", "street_lamp_01", (x, 0.12, z), target=4820)
        contact(g, x, z, 1.19, 0.93)
        glow(g, (x, y, z + 0.22), (255, 168, 71), 3.22, 3.42)
        glow(g, (x, y, z + 0.23), (255, 213, 135), 0.88, 0.95)
        glow(g, (x, y - 0.54, z + 0.09), (128, 83, 42), 1.36, 2.83)
    for i, (x, z) in enumerate([(-2.68, -3.14), (-3.33, -3.5), (6.42, -3.28)]):
        contact(g, x, z, 1.51, 1.29)
        g.place("metal_trash_can", "metal_trash_can_rust", (x, 0.12, z), i * 1.72, tint=1.75, target=1220)
        g.place("metal_trash_can", "metal_trash_can_rust_lid", (x, 1.02, z), tint=1.75, target=540)
    for i, (x, z, scale) in enumerate([(-3.68, -2.85, 0.98), (-3.27, -2.64, 0.68), (-2.24, -3.35, 0.64)]):
        contact(g, x, z, 0.98, 0.89)
        g.place("trashbag", "trashbag", (x, 0.12, z), i * 2.67, scale=scale, target=880, tint=1.81)
    for i, (x, z, y, yaw) in enumerate(
        [(5.49, -3.56, 0.12, 0.15), (5.47, -3.54, 0.391, -0.02), (5.77, -3.11, 0.12, -0.41)]
    ):
        g.place("plastic_crate_03", "plastic_crate_03", (x, y, z), yaw, target=1170, tint=0.91)
        if y < 0.2:
            contact(g, x, z, 1.13, 0.84)
    contact(g, 3.87, -2.54, 0.88, 0.77)
    for part in ("fire_hydrant", "fire_hydrant_cap_01", "fire_hydrant_cap_02", "fire_hydrant_cap_03"):
        g.place(
            "fire_hydrant",
            part,
            (3.87, 0.12, -2.54),
            -0.26,
            tint=1.69,
            target=3300 if part == "fire_hydrant" else 350,
        )
    # Dressing further down the side street stays behind the fight lane.
    g.place("concrete_road_barrier", "concrete_road_barrier", (-1.07, 0.005, -7.17), yaw=-0.19, target=1400)
    c, s = math.cos(CAR_YAW), math.sin(CAR_YAW)
    for node in g.model("covered_car")[0]["nodes"]:
        x, y, z = node["translation"]
        pos = CAR_ORIGIN + (x * c + z * s, y - 0.011, z * c - x * s)
        g.place("covered_car", node["name"], pos, CAR_YAW, target=620 if "wheel" in node["name"] else None)
        if "wheel" in node["name"]:
            contact(g, pos[0], pos[2], 1.06, 1.41, 0.016)
    for x, z in ((1.88, -6.3), (1.84, -7.82), (1.84, -9.37), (-1.87, -10.26)):
        wire(g, [(x, 0.01, z), (x, 1.06, z)], 0.061, (22, 32, 39))
        for y in (0.77, 0.93):
            wire(g, [(x, y, z), (x, y + 0.058, z)], 0.068, (187, 127, 54))
    # A faded crosswalk visible past the bollards.
    for z in (-9.11, -9.44):
        for x in (-1.4, -0.88, -0.36, 0.16, 0.68, 1.2):
            panel(g, (x, 0.004, z), (0.34, 0, 0), (0, 0, 0.22), (89, 105, 103))
    # Utility conduits, hanging cables, coupling clips and junction boxes.
    for i in (0, 1, 5, 9):
        x0, x1 = -2.16, 2.16
        z = -4 - i * 1.36
        y0, y1 = rng.uniform(4.42, 6.5), rng.uniform(4.68, 6.46)
        drop = rng.uniform(0.25, 1.16)
        if i >= 5:
            y0 += 0.69
            y1 += 0.77
        for j in range(2 if i % 3 else 1):
            t = np.linspace(0, 1, 13)
            points = np.column_stack(
                (
                    x0 + (x1 - x0) * t,
                    y0 + (y1 - y0) * t - 4 * (drop + j * 0.14) * t * (1 - t),
                    z - t * 0.85 - 0.18 * j,
                )
            )
            wire(g, points, 0.013 if i % 3 else 0.023)
    for y in (2.78, 2.84):
        wire(
            g,
            [(-2.18, y, -4.36), (-2.18, y, -3.94), (-4, y + 0.01, -3.94), (-5.97, y, -3.94), (-5.97, y, -4.4)],
            0.021,
        )
    for x, y, z in [(-2.85, 1.96, -3.98), (5.75, 3.65, -3.82)]:
        for i in range(2):
            dx = 0.078 * i
            wire(
                g,
                [
                    (x + dx, y - 0.21, z),
                    (x + dx, y - 0.39, z),
                    (x + dx + 0.19, y - 0.55, z),
                    (x + dx + 0.19, y - 0.65, z - 0.06),
                    (x + dx + 0.19, y - 0.65, z - 0.4),
                ],
                0.017,
                (48, 51, 56),
            )


def signs(g):
    # Hand-routed neon tube paths. The small shop lanterns are modeled too.
    for x, y, z in [(2.16, 3.31, -3.04)]:
        for yy in (y - 0.54, y + 0.54):
            box(g, (x, yy, z - 0.55), (0.18, 0.09, 1.1), (39, 45, 61))
        box(g, (x, y, z), (0.48, 1.45, 0.19), (55, 17, 29))
        tube = (255, 143, 121)
        outline = [(-0.303, -0.995), (-0.303, 0.995), (0.303, 0.995), (0.303, -0.995), (-0.303, -0.995)]
        letters = [
            [
                (-0.153, 0.4),
                (-0.153, 0.85),
                (0.074, 0.85),
                (0.16, 0.8),
                (0.16, 0.693),
                (0.091, 0.636),
                (-0.11, 0.636),
                (0.095, 0.636),
                (0.17, 0.578),
                (0.17, 0.455),
                (0.092, 0.4),
                (-0.153, 0.4),
            ],
            [(-0.167, -0.231), (-0.027, 0.213), (0.022, 0.213), (0.166, -0.231)],
            [(-0.1, -0.075), (0.1, -0.075)],
            [
                (-0.155, -0.85),
                (-0.155, -0.396),
                (0.085, -0.396),
                (0.16, -0.455),
                (0.16, -0.576),
                (0.088, -0.644),
                (-0.12, -0.644),
            ],
            [(-0.008, -0.644), (0.18, -0.85)],
        ]
        for path in letters + [outline]:
            wire(
                g,
                [(x + dx * 0.68, y + dy * 0.68, z + 0.126) for dx, dy in path],
                0.022,
                tube if path != outline else (249, 33, 49),
            )
        glow(g, (x, y, z + 0.19), (254, 37, 45), 1.36, 2.41)
    for i in range(4):
        x = 3.06 + 0.41 * i
        y = (2.43, 2.46, 2.405, 2.45)[i]
        z = -3.45
        wire(g, [(x, 2.78, z), (x, 2.63, z)], 0.008)
        # Backlit red paper, seams and dark top/bottom rings.
        p, n, rgb, indices = [], [], [], []
        for j in range(25):
            t = (j - 12) / 13
            radius = (0.153 - 0.007 * (j % 2)) * math.sqrt(1 - t * t)
            for k in range(12):
                a = math.tau * k / 12
                p.append((x + radius * math.cos(a), y + 0.226 * t, z + radius * math.sin(a)))
                n.append(unit(np.array((math.cos(a), t, math.sin(a)))))
                emission = np.array([255, 116 - 16 * i, 46]) * (0.81 + 0.19 * math.sin(a)) * (1 - 0.39 * t * t)
                rgb.append(emission * (0.87 if j % 2 else 1))
                if j < 24:
                    b = j * 12 + k
                    d = j * 12 + (k + 1) % 12
                    indices.extend((b, b + 12, d, d, b + 12, d + 12))
        g.add(p, n, 0, indices, emission=rgb)
        for step in (-1, 1):
            box(g, (x, y + 0.211 * step, z), (0.149, 0.046, 0.149), (32, 19, 14))
        glow(g, (x, y, z + 0.215), [(238, 79, 22), (255, 162, 53), (179, 27, 14), (214, 54, 29)][i], 0.94, 1.14)
    # Worn shop awning with individual panels, lap seams and a loose edge.
    for i in range(11):
        x = 2.66 + i * 0.212
        tone = (74, 20, 23) if i % 2 else (111, 36, 32)
        center = (x, 2.88, -3.74)
        panel(g, center, (0.216, 0, 0), (0, -0.24, 0.72), tone, "road", UV * 0.28)
        wire(g, [(x - 0.105, 3, -4.1), (x - 0.105, 2.76, -3.38)], 0.011, (42, 32, 29))
        strip = []
        for t in np.linspace(-1, 1, 8):
            strip.extend([(x + t * 0.106, 2.768, -3.377), (x + t * 0.106, 2.626 + t * t * 0.059, -3.363)])
        faces = [[k, k + 1, k + 2, k + 2, k + 1, k + 3] for k in range(0, 14, 2)]
        uv = [(i // 2 / 19, (i % 2) * 0.18) for i in range(16)]
        g.add(strip, (0, 0, 1), uv, faces, "road", emission=np.array(tone) * 1.19)
    # Secondary alley signs with independent bracket geometry.
    for side, y, z, tint in [(-1, 3.72, -8.11, (55, 188, 191)), (1, 4.14, -13.59, (224, 114, 54))]:
        x = side * 1.56
        box(g, (x, y, z), (0.95, 1.12, 0.15), (19, 45, 62))
        box(g, (x, y, z + 0.08), (0.84, 1.01, 0.02), tint)
        box(g, (x, y, z + 0.1), (0.77, 0.94, 0.03), (14, 37, 55))
        if side < 0:
            # A tiny hot spring emblem.
            angles = np.linspace(0, math.tau, 29)
            wire(
                g,
                [(x + 0.29 * math.cos(a), y - 0.216 + 0.102 * math.sin(a), z + 0.16) for a in angles],
                0.024,
                tint,
            )
            for dx in (-0.148, 0, 0.148):
                wire(
                    g,
                    [
                        (x + dx + 0.025 * math.sin(t * math.tau), y - 0.087 + 0.39 * t, z + 0.16)
                        for t in np.linspace(0, 1, 10)
                    ],
                    0.024,
                    tint,
                )
        else:
            for dy in (-0.18, 0.18):
                wire(
                    g,
                    [
                        (x - 0.26, y + dy + 0.09, z + 0.145),
                        (x, y + dy - 0.11, z + 0.145),
                        (x + 0.26, y + dy + 0.09, z + 0.145),
                    ],
                    0.038,
                    tint,
                )
        glow(g, (x, y, z + 0.18), tint, 1.86, 2.4)
        for sign in (-1, 1):
            wire(g, [(x, y + 0.41 * sign, z - 0.13), (side * 2.17, y + 0.41 * sign, z - 0.13)], 0.034)
    # A turquoise light strip above the service door.
    box(g, (-4.04, 2.58, -3.65), (3.52, 0.14, 0.16), (33, 55, 70))
    for y in (2.554, 2.604):
        wire(g, [(-5.72, y, -3.536), (-2.36, y, -3.536)], 0.018, (98, 246, 253))
    glow(g, (-4, 2.57, -3.43), (21, 219, 244), 5.72, 1.44)
    for x, y, z, c in [
        (-1.64, 2.79, -9, (80, 224, 243)),
        (1.62, 3.2, -12, (246, 111, 42)),
        (-1.45, 2.15, -17.8, (101, 180, 225)),
    ]:
        box(g, (x, y, z), (0.59, 0.184, 0.22), (27, 45, 53))
        box(g, (x, y - 0.019, z + 0.118), (0.49, 0.074, 0.036), c)
        wire(g, [(x, y + 0.027, z), (math.copysign(2.22, x), y + 0.027, z)], 0.038)
        glow(g, (x, y, z + 0.16), c, 2.37, 1.92)


def skyline(g):
    # Side lane bends at the stairwell. Different bay widths, floor heights
    # and setbacks break up the silhouette and form the far parallax layer.
    brick = g.surface(f"{FACTORY}/textures/{FACTORY}_brick_diff_1k.jpg")
    box(g, (0, 6, -30), (20, 16, 3), (47, 98, 137), brick)
    for column, (x, z, yaw) in enumerate([(-0.34, -20.88, 0.16), (2.60, -24.62, -0.04), (5.45, -20.16, -0.12)]):
        for k in range(4):
            y = 3 * k
            kind = ["window_centered_large_01", "window_centered_double_02", "window_centered_small_03"][
                (column + k) % 3
            ]
            if k == 0:
                kind = "door_recessed_small_02" if column != 1 else "door_window_small_01"
            location = x, y, z
            warm = (186, 128, 76) if (k + column) % 3 == 1 else (42, 80, 106)
            g.place(FACTORY, "wall_" + kind, location, yaw, target=515)
            g.place(FACTORY, kind, location, yaw, glass=warm)
            g.place(FACTORY, "cornice01_standard_standard_01", location, yaw)
            g.place(FACTORY, "wall_pier_standard_01", location, yaw, target=100)
    for y in (3.08, 6.28):
        g.place(ESCAPE, "modular_fire_escape_platform_bottom", (-0.42, y, -16.43), target=445)
        g.place(ESCAPE, "modular_fire_escape_railing_bottom", (-0.33, y + 0.76, -16.23), target=533)
    g.place(ESCAPE, "modular_fire_escape_stairs", (-0.15, 5, -16.35), scale=(0.95, 0.82, 0.79), target=1510)

    # Patches of cool moisture between the recesses. Atmospheric planes
    # are confined to the alley well beyond the cross street.
    glow(g, (0.24, 3.11, -15.47), (59, 129, 171), 12, 14)
    glow(g, (-0.57, 2.84, -15.61), (72, 139, 146), 5, 9)
    glow(g, (0.49, 1.12, -15.54), (139, 172, 177), 6.4, 3.6)

    glow(g, (-0.56, 2.08, -15.68), (76, 145, 159), 6, 7)


def assemble(g):
    street(g)
    skyline(g)
    facades(g)
    details(g)
    signs(g)
