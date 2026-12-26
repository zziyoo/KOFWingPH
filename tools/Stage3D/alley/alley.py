"""Layout in glTF metres. The two fighters stand at Y=0, Z=0."""

import math

import numpy as np
from PIL import Image

from geometry import unit
from lighting import LAMPS, street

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


def facades(g):
    # Pivot for each 3 m module is its lower right corner. The left factory
    # and the right tenement have different setbacks and opening rhythms.
    warm = (244, 162, 80)
    cool = (67, 135, 171)
    module = g.place
    for x in (-2, -5):
        module(FACTORY, "cornice01_standard_standard_01", (x, 3.12, -4.31))
        module(FACTORY, "wall_window_centered_double_02", (x, 3.12, -4.32))
        module(FACTORY, "window_centered_double_02", (x, 3.12, -4.32), glass=cool if x == -2 else warm)
        if x == -2:
            module(FACTORY, "wall_pier_standard_01", (x, 0.12, -4.31))
        module(FACTORY, "wall_pier_standard_01", (x, 3.12, -4.31))
    module(FACTORY, "wall_door_garage_centered_01", (-2, 0.12, -4.32))
    module(FACTORY, "door_garage_centered_01", (-2, 0.12, -4.32))
    module(FACTORY, "dado_garage_centered_01", (-2, 0.12, -4.31))
    module(
        "rollershutter_door",
        "rollershutter_door_graffiti",
        (-4.99, 0.12, -4.21),
        scale=(2.88, 1.06, 1),
        tint=0.84,
    )
    for x, kind in [(5, "door_window_small_02"), (8, "door_window_small_01")]:
        module(FLATS, "wall_" + kind, (x, 0.12, -4.08), target=1300)
        module(FLATS, kind, (x, 0.12, -4.08), glass=warm if x == 5 else cool)
        module(FLATS, "cornice_standard_standard_01", (x, 3.08, -4.05))
        module(FLATS, "wall_window_centered_large_02", (x, 3.12, -4.08), target=1400)
        module(FLATS, "window_centered_large_02", (x, 3.12, -4.08), glass=warm)
    # Set dressing continues in depth. The nearest side bays are complete
    # modules. Distant returns use window strips to bound the draw cost.
    for side, front in [(-1, -4.32), (1, -4.08)]:
        for bay in range(2):
            z = front - 3 * (bay + (1 if side < 0 else 0))
            yaw = -side * math.pi / 2
            for y in [0.12, 3.12]:
                kind = "window_centered_large_01" if y > 1 else "door_window_small_01"
                module(FACTORY, "wall_" + kind, (side * 2, y, z), yaw)
                module(FACTORY, kind, (side * 2, y, z), yaw, glass=warm if side * (bay - 0.5) > 0 else cool)
        wall = g.surface(f"{FACTORY}/textures/{FACTORY}_brick_diff_1k.jpg")
        # Backing volumes cover the camera envelope outside the hero modules.
        box(g, (side * 9.1, 5.2, -12), (13.8, 10.5, 14.58), (74, 109, 138), wall)
        box(g, (side * 10, 4, front - 0.42), (4.06, 8, 0.82), (75, 95, 138), wall)
        for i in range(3):
            box(g, (side * 4.99, 6.12 + 1.5 + 3 * i, front - 0.34), (6.06, 3.01, 0.68), (85, 111, 157), wall)
            for k in range(4):
                x = side * (2.8 + k * 1.4)
                box(g, (x, 7.62 + 3 * i, front + 0.025), (0.95, 1.6, 0.08), (31, 48, 65))
                if (k + i) % 3 == 1:
                    box(g, (x, 7.62 + 3 * i, front + 0.068), (0.77, 1.4, 0.02), (146, 108, 82))
        for j in range(10):
            for k in range(4):
                apt = (j + 17 * k + 5 * side) % 7
                glass = (190, 129, 77) if apt < 2 else (44, 78, 101) if apt < 6 else (95, 161, 178)
                y, z = 1.44 + k * 2.44, -11 - j * 1.62
                panel(g, (side * 2.17, y, z), (0, 0, side * 1.24), (0, 1.65, 0), glass)
                for dy in (-0.8, 0.11, 0.86):
                    panel(g, (side * 2.11, y + dy, z), (0, 0, side * 1.38), (0, 0.096, 0), (40, 64, 77))
        for x in (2.04, 7.13) if side < 0 else (2.04, 5.11, 7.82):
            xx, zz = side * x, front + 0.225
            wire(
                g,
                [(xx, 0.12, zz), (xx, 5.9, zz), (xx + 0.15 * side, 6.08, zz), (xx + 0.15 * side, 8.5, zz)],
                0.064,
                (39, 56, 65),
            )
            for y in (0.28, 1.6, 2.8, 3.1, 5.89):
                box(g, (xx, y, zz), (0.18, 0.08, 0.18), (55, 58, 66))
    # Ironwork is actually offset from the wall, including a ladder.
    module(ESCAPE, "modular_fire_escape_platform_bottom", (-4.42, 3.11, -3.34))
    module(ESCAPE, "modular_fire_escape_railing_bottom", (-4.33, 3.87, -3.14))
    module(ESCAPE, "modular_fire_escape_ladder_bottom", (-6.25, 4.97, -2.81))
    module(ESCAPE, "modular_fire_escape_stairs", (-4.84, 5.45, -3.18), target=2100)


def details(g):
    rust = g.surface("metal_trash_can/textures/metal_trash_can_rust_diff_1k.jpg")
    rng = np.random.default_rng(841)
    for side in (-1, 1):
        # Individual paving blocks with low raised curbs outside gameplay.
        for i in range(14):
            x = side * (2.4 + 0.8 * i)
            warm = math.exp(-0.4 * (x - side * 4.32) ** 2)
            c = np.array((74 + 87 * warm, 109 + 58 * warm, 179 + 8 * warm)) * rng.uniform(0.72, 1)
            box(g, (x, 0.047, -3.17), (0.795, 0.143, 1.91), c, "road")
            box(g, (x, 0.05, -2.29), (0.793, 0.156, 0.19), c * 1.18, "road")
        box(g, (side * 2.32, 0.04, -11.9), (0.68, 0.15, 15.9), (91, 132, 162), "road")
    for x, y, z in LAMPS:
        g.place("street_lamp_01", "street_lamp_01", (x, 0.12, z), target=6000)
        panel(g, (x, 0.124, z), (1.52, 0, 0), (0, 0, 1.32), (11, 16, 21), "glow")
        glow(g, (x, y, z + 0.22), (255, 167, 62), 2.72, 2.72)
        glow(g, (x, y, z + 0.23), (255, 205, 118), 1.04, 1.04)
    for i, (x, z) in enumerate([(-2.69, -3.62), (-3.32, -3.38), (6.19, -3.15)]):
        panel(g, (x, 0.124, z), (1.94, 0, 0), (0, 0, 1.85), (17, 10, 9), "glow")
        g.place("metal_trash_can", "metal_trash_can_rust", (x, 0.12, z), i * 1.72, target=1100)
        g.place("metal_trash_can", "metal_trash_can_rust_lid", (x, 1.02, z), target=540)
    panel(g, (3.24, 0.134, -2.54), (1.04, 0, 0), (0, 0, 0.98), (8, 13, 20), "glow")
    for part in ("fire_hydrant", "fire_hydrant_cap_01", "fire_hydrant_cap_02", "fire_hydrant_cap_03"):
        g.place(
            "fire_hydrant", part, (3.24, 0.12, -2.54), -0.26, target=3300 if part == "fire_hydrant" else 350
        )
    # Dressing further down the side street stays behind the fight lane.
    g.place("concrete_road_barrier", "concrete_road_barrier", (-1.07, 0.005, -7.17), yaw=-0.19, target=1400)
    car_pos = np.array([0.79, 0, -13])
    for node in g.model("covered_car")[0]["nodes"]:
        g.place(
            "covered_car",
            node["name"],
            car_pos + node["translation"],
            target=180 if "wheel" in node["name"] else 1900,
        )
    for x, z in ((1.88, -6.3), (1.84, -7.82), (1.84, -9.37), (-1.87, -10.26)):
        wire(g, [(x, 0.01, z), (x, 1.06, z)], 0.061, (22, 32, 39))
        for y in (0.77, 0.93):
            wire(g, [(x, y, z), (x, y + 0.058, z)], 0.068, (187, 127, 54))
    # A faded crosswalk visible past the bollards.
    for z in (-9.11, -9.44):
        for x in (-1.4, -0.88, -0.36, 0.16, 0.68, 1.2):
            panel(g, (x, 0.004, z), (0.34, 0, 0), (0, 0, 0.22), (89, 105, 103))
    # Utility conduits, hanging cables, coupling clips and junction boxes.
    for i in (0, 1, 3, 5, 7, 9):
        x0, x1 = -2.16, 2.16
        z = -4 - i * 1.36
        y0, y1 = rng.uniform(4.42, 6.5), rng.uniform(4.68, 6.46)
        drop = rng.uniform(0.25, 1.16)
        for j in range(2 if i % 3 else 1):
            t = np.linspace(0, 1, 13)
            points = np.column_stack(
                (
                    x0 + (x1 - x0) * t,
                    y0 + (y1 - y0) * t - 4 * (drop + j * 0.14) * t * (1 - t),
                    z - t * 0.85 - 0.18 * j,
                )
            )
            wire(g, points, 0.019 if i % 3 else 0.031)
    for side in (-1, 1):
        for y in (2.8, 2.89, 3.01):
            wire(g, [(side * 2, y, -3.83), (side * 4, y + 0.01, -3.83), (side * 6, y, -3.83)], 0.023)
        box(g, (side * 2.46, 1.89, -3.81), (0.42, 0.64, 0.21), (132, 132, 148), rust)
        for x in (2.32, 2.45, 2.53):
            wire(
                g,
                [
                    (side * x, 2.09, -3.8),
                    (side * x, 2.7, -3.8),
                    (side * (x + 0.18), 2.87, -3.8),
                    (side * (x + 1), 2.87, -3.8),
                ],
                0.022,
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
        y = 2.44 + 0.02 * (i % 2)
        z = -3.45
        wire(g, [(x, 2.83, z), (x, 2.63, z)])
        for j in range(11):
            t = (j - 5) / 6
            r = 0.148 * math.sqrt(1 - t * t)
            angles = np.linspace(0, math.tau, 13)
            wire(
                g,
                [(x + r * math.cos(a), y + t * 0.23, z + r * math.sin(a)) for a in angles],
                0.022,
                (246, 95 + 45 * (1 - abs(t)), 43),
            )
        glow(g, (x, y, z + 0.215), (254, 73, 21), 1.22, 1.52)
    # Secondary alley signs with independent bracket geometry.
    for side, y, z, tint in [(-1, 3.72, -8.11, (46, 212, 218)), (1, 4.14, -13.59, (237, 104, 43))]:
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
        box(g, (x, y, z), (0.56, 0.15, 0.18), c)
        glow(g, (x, y, z + 0.14), c, 1.8, 1.82)


def skyline(g):
    rng = np.random.default_rng(773)
    # Cross street with multiple towers, setbacks, lit windows and rooftop rails.
    for x, z, width, height, base in [
        (-3.2, -23, 5, 11, (37, 69, 88)),
        (3, -29, 4.7, 16, (50, 90, 114)),
        (0.1, -38, 8, 27, (72, 119, 147)),
    ]:
        box(g, (x, height / 2, z), (width, height, 2), base)
        for px in [x - width * 0.42, x + width * 0.42]:
            box(g, (px, height / 2, z + 1.19), (0.18, height, 0.14), np.array(base) * 0.73)
        for k in range(6):
            tx = x + rng.uniform(-0.34, 0.34) * width
            ty = rng.uniform(1, 4)
            wire(g, [(tx, height, z), (tx, height + ty, z)], 0.058, np.array(base) * 0.84)
        for k in range(int(height // 2.1)):
            for j in range(int(width // 0.91)):
                px = x - width / 2 + 0.56 + j * 0.91
                y = 1 + k * 2.03
                color = (231, 177, 109) if rng.random() < 0.25 else np.array(base) * rng.uniform(0.68, 1.3)
                panel(g, (px, y, z + 1.03), (0.56, 0, 0), (0, 0.9, 0), color)
                panel(g, (px, y, z + 1.045), (0.043, 0, 0), (0, 0.95, 0), base)
                panel(g, (px, y, z + 1.04), (0.59, 0, 0), (0, 0.055, 0), base)
        for y in np.arange(2, height, 2.03):
            box(g, (x, y, z + 1.03), (width + 0.1, 0.09, 0.32), np.array(base) * 0.83)
    # A sequence of narrow steel bridge spans reinforces the vanishing point.
    for y, z in [(5.32, -14), (7.6, -19)]:
        box(g, (0, y, z), (5.9, 0.21, 0.98), (22, 47, 63))
        for x in np.linspace(-2.2, 2.2, 14):
            wire(g, [(x, y, z + 0.49), (x, y + 0.85, z + 0.49)], 0.024, (22, 47, 63))
        wire(g, [(-2.4, y + 0.85, z + 0.49), (2.4, y + 0.85, z + 0.49)], 0.04, (22, 47, 63))


def assemble(g):
    street(g)
    skyline(g)
    facades(g)
    details(g)
    signs(g)
