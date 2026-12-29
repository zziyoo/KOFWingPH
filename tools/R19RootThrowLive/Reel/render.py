"""Frame-exact diagnostic animation from a hidden root-pair BattleSimulation run.
No source artwork, ROM, game files, or state transitions are used by this renderer.
"""
import argparse
import hashlib
import html
import json
import math
import random
from functools import lru_cache
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont, GifImagePlugin

W, H, FLOOR = 960, 540, 352
INK, DARK, WHITE, SUB = "#0d1324", "#1b2339", "#fff9eb", "#aeb9cf"
YELLOW = "#ffdd78"
SIDES = ("#55e7d7", "#ffa465")
STEEL = ("#1f7589", "#a34843")
SCALE = 1.25


@lru_cache
def font(size, cjk):
    names = (["msyhbd.ttc", "msyh.ttc", "NotoSansCJK-Bold.ttc", "PingFang.ttc"] if cjk
             else ["consolab.ttf", "DejaVuSansMono-Bold.ttf", "Menlo.ttc"])
    for name in names:
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    raise OSError(f"Install one of {names} for the HUD")


# A single list of vector operations supplies both the SVG contacts and the raster reel.
class Art:
    def __init__(self):
        self.ops = []

    def rect(self, x, y, w, h, fill):
        if w > 0 and h > 0:
            self.ops.append(("rect", fill, (round(x), round(y), round(w), round(h))))

    def poly(self, fill, *points):
        self.ops.append(("polygon", fill, [(round(x), round(y)) for x, y in points]))

    def ellipse(self, x, y, rx, ry, fill):
        self.ops.append(("ellipse", fill, (round(x), round(y), round(rx), round(ry))))

    def text(self, x, y, value, size=18, fill=WHITE, align="middle"):
        s = str(value)
        self.ops.append(("text", fill, (round(x), round(y), s, size, align, not s.isascii())))

    def raster(self, base=None):
        im = base.copy() if base else Image.new("RGB", (W, H), INK)
        draw = ImageDraw.Draw(im)
        for kind, color, data in self.ops:
            if kind == "rect":
                x, y, w, h = data
                draw.rectangle((x, y, x+w-1, y+h-1), color)
            elif kind == "ellipse":
                x, y, rx, ry = data
                draw.ellipse((x-rx, y-ry, x+rx, y+ry), color)
            elif kind == "polygon":
                draw.polygon(data, color)
            else:
                x, y, s, size, align, cjk = data
                draw.text((x, y), s, color, font=font(size, cjk),
                          anchor={"start": "lm", "middle": "mm", "end": "rm"}[align])
        return im

    def svg(self):
        result = []
        for kind, color, data in self.ops:
            if kind == "rect":
                x, y, w, h = data
                body = f'rect x="{x}" y="{y}" width="{w}" height="{h}"'
            elif kind == "ellipse":
                x, y, rx, ry = data
                body = f'ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}"'
            elif kind == "polygon":
                points = " ".join(f"{x},{y}" for x, y in data)
                body = f'polygon points="{points}"'
            else:
                x, y, s, size, align, cjk = data
                family = "Microsoft YaHei,Noto Sans CJK SC,sans-serif" if cjk else "Consolas,monospace"
                result.append(f'<text fill="{color}" x="{x}" y="{y}" font-size="{size}" '
                              f'text-anchor="{align}" font-family="{family}">{html.escape(s)}</text>')
                continue
            result.append(f'<{body} fill="{color}"/>')
        return "\n".join(result)


def harbor():
    """Original dusk skyline and fixed world ruler. No camera interpolation."""
    a = Art()
    rng = random.Random(19)
    a.rect(0, 0, W, H, INK)
    for i, color in enumerate(("#413665", "#604376", "#8e527f", "#c66c80", "#ee8f80",
                               "#ffb183", "#ffca8e")):
        a.rect(0, 78 + 27*i, W, 27, color)
    for i in range(40):
        a.rect(rng.randrange(W), rng.randrange(80, 243), rng.randrange(14, 95), 2, "#dc8390")
    for y in range(-80, 80):
        if y < 0 or y % 9 < 6:
            x = round(math.sqrt(80**2 - y*y))
            a.rect(485-x, 232+y, x*2+1, 1, YELLOW if y > -30 else "#fff1ae")
    for layer, color in enumerate(("#9b5976", "#673f6a", "#392f56")):
        x = -5
        while x < W:
            h = rng.randrange(18, 95) + abs(x-480)//8 - layer*20
            y = 263 - max(h, 8)
            width = rng.randrange(18, 48)
            a.rect(x, y, width, 264-y, color)
            if rng.random() < .35:
                a.rect(x+5, y-8, 12, 8, color)
                a.rect(x+7, y-24, 2, 23, color)
                a.rect(x+7, y-24, 2, 2, YELLOW)
            if layer == 2:
                for j in range(3):
                    a.rect(x+6+j*6, y+6, 3, 6, "#ed977b")
            x += width+1
    a.rect(0, 264, W, 60, "#513960")
    for i in range(70):
        a.rect(rng.randrange(W), rng.randrange(264, 324), rng.randrange(4, 55), 2,
               rng.choice(("#b6607c", "#885276", "#342e51")))
    for x in range(0, W+1, 64):
        a.rect(x, 284, 4, 42, DARK)
        a.rect(x, 284, 4, 4, YELLOW)
    for y in (287, 301, 314):
        a.rect(0, y, W, 3, DARK)
    for side in (0, 1):
        def tr(x, y):
            return (W-x if side else x, y)
        for i in range(3):
            a.poly(DARK, tr(0, 255-i*80), tr(74, 175-i*80), tr(74, 188-i*80), tr(0, 268-i*80))
            a.poly(DARK, tr(0, 178+i*80), tr(74, 258+i*80), tr(74, 270+i*80), tr(0, 190+i*80))
        for x in (8, 65):
            a.rect(W-x-11 if side else x, 75, 11, 253, DARK)
        a.rect(W-69 if side else 52, 152, 17, 32, INK)
        for offset in range(3):
            a.rect(W-66 if side else 55, 155+offset*9, 11, 6, SIDES[side])
    a.rect(0, 324, W, 75, "#2c3350")
    a.rect(0, 324, W, 3, "#977187")
    for x in range(-48, W+1, 64):
        dx = (x-480)*.28
        a.poly("#191f37", (x, 328), (x+2, 328), (x+dx+4, 383), (x+dx, 383))
    a.rect(0, FLOOR, W, 2, "#596184")
    a.rect(0, 379, W, 20, DARK)
    for unit in range(-350, 351, 10):
        x = W/2+unit*SCALE
        a.rect(x, 380, 1, 9 if unit % 50 == 0 else 4, SUB)
        if unit % 100 == 0:
            a.text(x, 394, unit, 13, SUB)
    a.rect(0, 399, W, 2, "#3c4962")
    return a


def world(p):
    return W/2 + p["x"]*SCALE, FLOOR - p["y"]*SCALE


def android(a, p, side, moving, damage_age, frame):
    """Articulated training robots: poses illustrate the reported state, never drive it."""
    x, y = world(p)
    s, t, f = p["state"], p["time"], p["facing"]
    color, shade = SIDES[side], STEEL[side]
    ground = s in (5100, 5101, 5110, 5150)
    fall, wake = s == 1406, s == 5120
    held = s == 1502
    reach = s == 1501 and 0 < t < 152
    charge = s == 1500
    stride = 12*math.sin(frame*.48) if moving and s == 20 else 0
    recoil = max(0, (14-damage_age)/14)
    tilt = (1 if f == 1 else -1) * (0 if not held else -.15-recoil*.33)
    if ground or wake or fall:
        tilt = -f*(1.48 if ground else
                   max(0, 1.47-.056*t) if wake else min(1.38, .18 + .09*t))
    cs, sn = math.cos(tilt), math.sin(tilt)
    drop = (1-cs)*29
    breath = 1-math.cos(t*.17)
    lift = (-3*abs(stride)/12 if moving else 0)
    if not (ground or wake or fall):
        lift += 14 if s == 10 else 8 if charge else 2*breath
    def at(u, v):
        # Rotate about the trunk for airborne and prone poses.
        v += 51
        return (x + f*u*cs - v*sn, y - 51 + drop + f*u*sn + v*cs)
    def plate(c, *pts):
        a.poly(c, *(at(*pt) for pt in pts))
    def link(start, end, width, c):
        dx, dy = end[0]-start[0], end[1]-start[1]
        length = math.hypot(dx, dy) or 1
        ox, oy = -dy/length*width, dx/length*width
        plate(c, (start[0]-ox, start[1]-oy), (start[0]+ox, start[1]+oy),
              (end[0]+ox, end[1]+oy), (end[0]-ox, end[1]-oy))
    def joint(pt, size, c):
        a.ellipse(*at(*pt), size, size, c)
    for j in (1, -1):
        hip = (j*7, -42+lift)
        knee = (j*16+4+j*stride*.4, -23+lift)
        foot = (j*(23+stride), -5-max(0, j*stride)*.75)
        link(hip, knee, 9, INK)
        link(hip, knee, 6, "#3c4962")
        joint(knee, 9, INK)
        link(knee, foot, 9, INK)
        link(knee, foot, 6, shade if j == 1 else color)
        joint(knee, 6, color)
        u, v = foot
        plate(INK, (u-10, v-6), (u+4, v-6), (u+15, v), (u+15, v+5), (u-10, v+5))
        plate(DARK, (u-6, v-5), (u+3, v-5), (u+12, v+1), (u-6, v+1))
    # Far hand, torso, visor, near hand. Distinct helmets separate the seats.
    def arm(j, elbow, fist):
        root = (j*13, -69+lift)
        link(root, elbow, 9, INK)
        link(root, elbow, 6, "#525b79")
        joint(elbow, 9, INK)
        link(elbow, fist, 11, INK)
        link(elbow, fist, 7, shade if j == 1 else color)
        joint(root, 12, INK)
        joint(root, 9, color)
        joint(fist, 10, INK)
        joint(fist, 7, shade)
        joint((fist[0]+2, fist[1]-3), 4, color)
    if reach:
        arm(1, (36, -61+lift), (61, -63+lift))
    elif held or fall or ground:
        arm(1, (28, -53), (35, -37))
    else:
        arm(1, (28, -48+lift), (36, -67+lift))
    plate(INK, (-15, -81+lift), (18, -79+lift), (23, -63+lift), (12, -37+lift),
          (-11, -37+lift), (-21, -60+lift))
    plate(shade, (-13, -76+lift), (14, -74+lift), (17, -59+lift), (9, -45+lift),
          (-9, -45+lift), (-14, -59+lift))
    plate(color, (-13, -76+lift), (15, -76+lift), (17, -66+lift),
          (5, -57+lift), (-10, -65+lift))
    joint((6, -68+lift), 6, DARK)
    joint((6, -68+lift), 3, WHITE)
    plate(INK, (-17, -99+lift), (-10, -107+lift), (10, -107+lift), (19, -99+lift),
          (15, -81+lift), (4, -75+lift), (-12, -80+lift))
    if side:
        plate(color, (-12, -96+lift), (-20, -115+lift), (4, -104+lift))
    else:
        link((-12, -95+lift), (-17, -112+lift), 2, color)
        joint((-17, -112+lift), 3, WHITE)
    plate(color, (-13, -98+lift), (-7, -103+lift), (9, -103+lift),
          (15, -98+lift), (12, -83+lift), (-9, -83+lift))
    plate(INK, (-5, -96+lift), (17, -94+lift), (15, -86+lift), (-5, -87+lift))
    link((2, -92+lift), (14, -91+lift), 1.7, WHITE if p["life"] else shade)
    joint((-11, -91+lift), 6, INK)
    joint((-11, -91+lift), 3, shade)
    if held or fall or ground:
        arm(-1, (-24, -49), (-33, -30))
    elif charge:
        arm(-1, (-29, -47), (-9, -41))
    elif reach:
        # Wind up, punch, then pull the guard back in before the launch.
        u = max(0, 1-abs(t-102)/18)
        arm(-1, (-25+42*u, -48-9*u), (-4+48*u, -55-12*u))
    else:
        arm(-1, (-18, -48+lift), (2, -59+lift))


def effects(a, row, paid, moving):
    players = row["fighters"]
    for i, p in enumerate(players):
        x, y = world(p)
        a.ellipse(x, FLOOR+3, 39, 6, DARK)
        a.rect(x-2, FLOOR+8, 4, 12, SIDES[i])
        other = players[1-i]
        xx, yy = world(other)
        if p["boundTo"] == 1-i:
            a.rect(min(x, xx), FLOOR+15, abs(x-xx), 3, YELLOW)
            for endpoint in (x, xx):
                a.rect(endpoint-2, FLOOR+8, 5, 14, YELLOW)
        elif p["state"] == 1501 and other["state"] == 1502 and not p["pending"]:
            # Visualisation of the retained relation, distinct from the one-frame bind.
            for step in range(10):
                a.ellipse(x+(xx-x)*step/10, y-62, 3, 3, SIDES[i])
            # Small animated arc over the receiver hand, locked to the runtime clock.
            grip = x+(xx-x)*.69
            for angle in (0, math.pi, math.pi/2, 3*math.pi/2):
                theta = angle + p["time"]*.21
                a.ellipse(grip+8*math.cos(theta), y-61+14*math.sin(theta), 3, 3, WHITE)
    for i, p in enumerate(players):
        x, y = world(p)
        age, delta = paid[i]
        android(a, p, i, moving[i], age, row["frame"])
        if age < 16:
            for j in range(11):
                z = j*math.tau/11
                size = 24+age*2
                def ray(r, angle):
                    return x+r*math.cos(angle), y-67+r*math.sin(angle)
                a.poly(YELLOW if j%2 else WHITE, ray(size, z-.1), ray(size, z+.1),
                       ray(size + (17-age)*1.7, z))
            a.text(x, y-138-age, f"-{delta}", 31, INK)
            a.text(x-1, y-140-age, f"-{delta}", 31, WHITE)


def fmt(v):
    return str(round(v, 1)).removesuffix(".0")


def phase(row):
    fighters = row["fighters"]
    live = [p["state"] for p in fighters]
    if any(p["boundTo"] >= 0 for p in fighters):
        p = next(v for v in fighters if v["boundTo"] >= 0)
        dx = p["x"] - fighters[p["boundTo"]]["x"]
        return "绑定 " + ("+" if dx > 0 else "") + fmt(dx), YELLOW
    if any(p["pending"] for p in fighters):
        return "待初始化", YELLOW
    if row.get("payment"):
        return "生命结算", YELLOW
    if row["pause"] > 0:
        return "暂停 " + str(row["pause"]), YELLOW
    if 5150 in live:
        return "KO", SIDES[1]
    if 5120 in live:
        return "起身", WHITE
    if any(s in live for s in (5100, 5101, 5110)):
        return "归还自身库", WHITE
    if 1406 in live:
        return "转入受击", WHITE
    if 1502 in live:
        return "借库执行", WHITE
    if 1500 in live:
        return "投技起手", WHITE
    return "自由行动", SUB


def hud(a, row, progress):
    players = row["fighters"]
    a.rect(0, 0, W, 78, INK)
    a.rect(0, 76, W, 2, DARK)
    a.rect(0, 402, W, 138, INK)
    for i, p in enumerate(players):
        c = SIDES[i]
        x = 30 + i*526
        a.rect(x, 23, 11, 12, c)
        a.text(x+20, 28, ("P1   COBALT", "P2   EMBER")[i], 20, c, "start")
        a.text(x+372, 28, f'{p["life"]} / {p["maxLife"]}', 19, WHITE, "end")
        a.rect(x, 48, 373, 14, DARK)
        hp = max(int(p["life"] > 0), round(p["life"]/p["maxLife"]*373))
        a.rect(x+(373-hp)*i, 48, hp, 14, c)
        for j in range(1, 10):
            a.rect(x+37.3*j, 48, 2, 14, INK)
        a.text(x, 439, f'P{i+1}', 20, c, "start")
        a.text(x+46, 439, f'{p["state"]}', 31, WHITE, "start")
        a.text(x+159, 439, f'T {p["time"]:03d}', 18, SUB, "start")
        owner = p["library"]
        a.text(x+373, 439, f'P{owner+1} 库', 17, SIDES[owner], "end")
        a.rect(x, 465, 373, 1, DARK)
        a.text(x, 493, f'X {fmt(p["x"]):>6}   Y {fmt(p["y"]):>5}', 16, SUB, "start")
        keys = p["input"] if p["input"] not in ("", "None") else "–"
        a.text(x+373, 493, keys, min(16, max(10, 244//len(keys))), WHITE, "end")
    a.text(480, 21, "FRAME", 14, SUB)
    a.text(480, 49, f'{row["frame"]:04d}', 32)
    if row["pause"]:
        a.rect(0, 78, W, 3, YELLOW)
    label, color = phase(row)
    a.poly(DARK, (400, 76), (560, 76), (548, 116), (412, 116))
    a.text(480, 94, label, 17, color)
    if payment := row.get("payment"):
        # Only the actual settlement frame has the engine receipt.
        request = payment["Request"]
        applied = -payment["Damage"]
        a.rect(307, 121, 346, 35, INK)
        a.text(480, 138, f'请求 {request}     防御 {payment["Defense"]:.3f}     实扣 {applied}', 16, WHITE)
    a.text(480, 437, "目标", 15, SUB)
    a.text(480, 466, next((f'P{i+1} > P{p["target"]+1}' for i, p in enumerate(players)
                           if p["target"] >= 0), "—"), 16)
    a.rect(30, 521, W-60, 4, DARK)
    a.rect(30, 521, (W-60)*progress, 4, WHITE)


def read_rows(source):
    rows = [json.loads(line) for line in source.read_text(encoding="utf-8-sig").splitlines()]
    if not rows:
        raise ValueError("empty replay")
    for index, row in enumerate(rows):
        if row["frame"] != rows[0]["frame"]+index or len(row["fighters"]) != 2:
            raise ValueError("require consecutive logical frames with exactly two roots")
        for i, p in enumerate(row["fighters"]):
            if not (p["library"] in (0, 1) and p["facing"] in (-1, 1)
                    and p["target"] in (-1, 1-i) and p["boundTo"] in (-1, 1-i)
                    and 0 <= p["life"] <= p["maxLife"] and p["maxLife"] > 0
                    and 0 < world(p)[0] < W and 128 < world(p)[1] <= 380):
                raise ValueError(f'unsupported frame {row["frame"]}, seat {i}')
    return rows


def artwork(rows):
    previous = rows[0]["fighters"]
    paid = [(1000, 0)]*2
    for index, row in enumerate(rows):
        moving = [False, False]
        for i, p in enumerate(row["fighters"]):
            delta = previous[i]["life"] - p["life"]
            paid[i] = (0, delta) if delta > 0 else (paid[i][0]+1, paid[i][1])
            moving[i] = p["x"] != previous[i]["x"]
        if payment := row.get("payment"):
            if payment["Frame"] != row["frame"] or sum(delta for age, delta in paid if age == 0) != payment["Damage"]:
                raise ValueError("receipt does not match fighter life change")
        previous = row["fighters"]
        a = Art()
        effects(a, row, paid, moving)
        hud(a, row, (index+1)/len(rows))
        yield a


def palette(stage, rows):
    colors = {c for _, c, _ in stage.ops}
    for a in artwork(rows):
        colors.update(c for _, c, _ in a.ops)
    table = sorted(tuple(bytes.fromhex(c[1:])) for c in colors)
    for c in (WHITE, SUB, *SIDES, YELLOW):
        rgb = tuple(bytes.fromhex(c[1:]))
        for step in range(1, 17):
            table.append(tuple(round((1-step/17)*v + step/17*u)
                               for v, u in zip(bytes.fromhex(INK[1:]), rgb)))
    if len(table) > 256:
        raise ValueError("exceeded GIF palette")
    image = Image.new("P", (1, 1))
    image.putpalette(bytes(v for rgb in table for v in rgb).ljust(768, b"\0"))
    return image


def gif_tick(file, previous, im):
    # GIF has centisecond resolution. Each frame is present, including identical
    # battle snapshots during a Pause. Two centiseconds avoids 10 ms browser clamps.
    if previous is None:
        parts, _ = GifImagePlugin.getheader(im, info={"loop": 0, "optimize": False})
        file.writelines(parts)
        box = (0, 0, W, H)
    else:
        box = ImageChops.difference(im, previous).getbbox() or (0, 0, 1, 1)
    file.writelines(GifImagePlugin.getdata(im.crop(box), box[:2], duration=20, disposal=1))


def snapshots(rows):
    """Select key frames solely from observed transitions, no absolute frame indices."""
    found = {}
    previous = rows[0]["fighters"]
    for j, row in enumerate(rows):
        p = row["fighters"]
        def record(label):
            found.setdefault(label, j)
        for i, v in enumerate(p):
            old = previous[i]
            if old["target"] < 0 <= v["target"]:
                record("首次取得" if "首次取得" not in found else "再次取得")
            if old["target"] >= 0 > v["target"]:
                record("释放目标")
            if v["boundTo"] >= 0:
                record("再次绑定" if "再次取得" in found else "绑定")
            if v["life"] < old["life"]:
                record("再次扣血" if "再次取得" in found else "扣血")
            if v["state"] == 1406:
                record("转态")
            if old["library"] != i and v["library"] == i:
                record("归还")
            if v["state"] == 5150:
                record("KO")
        if row["pause"]:
            record("暂停")
        previous = p
    if len(set(found.values())) % 2 and 0 not in found.values():
        found["开局"] = 0
    return dict(sorted(found.items(), key=lambda item: item[1]))


def contact_sheet(path, stage, picked):
    height = (len(picked)+1)//2 * H
    content = [f'<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" '
               f'width="{2*W}" height="{height}" viewBox="0 0 {2*W} {height}" '
               f'dominant-baseline="central" font-weight="bold">',
               '<defs><g id="stage">', stage.svg(), '</g></defs>',
               f'<rect width="{W*2}" height="{height}" fill="{INK}"/>']
    for i, (frame, art) in enumerate(picked.items()):
        # Nested viewports clip the skyline and any partial stage markings.
        content += [f'<svg x="{i%2*W}" y="{i//2*H}" width="{W}" height="{H}">',
                    f'<title>Frame {frame}</title><use xlink:href="#stage"/>', art.svg(),
                    f'<rect width="{W}" height="{H}" stroke="#3c4962" fill="none" stroke-width="4"/>',
                    '</svg>']
    path.write_text("\n".join(content+["</svg>"])+"\n", encoding="utf-8", newline="\n")


def render(source, directory, sheet=None, receipt=None):
    rows = read_rows(source)
    key = snapshots(rows)
    if not key:
        raise ValueError("no observed transitions")
    stage = harbor()
    background, table = stage.raster(), palette(stage, rows)
    directory.mkdir(parents=True, exist_ok=True)
    frames = directory / source.stem
    frames.mkdir(exist_ok=True)
    expected = {f'{row["frame"]:05}.png' for row in rows}
    if {file.name for file in frames.glob("*.png")} - expected:
        raise ValueError("stale images from a different trace, choose a new directory")
    out = directory / (source.stem + ".gif")
    previous = None
    picked = {}
    with out.open("wb") as file:
        for j, a in enumerate(artwork(rows)):
            number = rows[j]["frame"]
            frame = a.raster(background)
            frame.save(frames / f"{number:05}.png", compress_level=1)
            im = frame.quantize(palette=table, dither=Image.Dither.NONE)
            gif_tick(file, previous, im)
            previous = im
            if j in key.values():
                picked[number] = a
        file.write(b";")
    # Decode every frame and compare against the quantized PNG, not just the key sheets.
    verified = hashlib.sha256()
    with Image.open(out) as gif:
        for index, row in enumerate(rows):
            gif.seek(index)
            with Image.open(frames / f'{row["frame"]:05}.png') as png:
                expected = png.quantize(palette=table, dither=Image.Dither.NONE).convert("RGB")
            if gif.info.get("duration") != 20 or ImageChops.difference(gif.convert("RGB"), expected).getbbox():
                raise ValueError(f"GIF round trip differs at {index}")
            verified.update(expected.tobytes())
        if gif.n_frames != len(rows):
            raise ValueError("GIF frame count mismatch")
    if sheet:
        sheet.parent.mkdir(parents=True, exist_ok=True)
        contact_sheet(sheet, stage, picked)
    report = dict(source=source.name, frames=len(rows), first=rows[0]["frame"], last=rows[-1]["frame"],
                  sourceSHA256=hashlib.sha256(source.read_bytes()).hexdigest(),
                  framesVerified=len(rows), width=W, height=H, durationMsPerFrame=20,
                  decodedRGBSHA256=verified.hexdigest(),
                  gifSHA256=hashlib.sha256(out.read_bytes()).hexdigest(),
                  keyframes={k: rows[v]["frame"] for k, v in key.items()})
    payload = json.dumps(dict(name=source.stem, rows=rows, keyframes=report["keyframes"]),
                         ensure_ascii=False).replace("<", r"\u003c")
    template = Path(__file__).with_name("inspect.html").read_text(encoding="utf-8")
    (directory / (source.stem+".html")).write_text(template.replace("/*__DATA__*/", payload), encoding="utf-8")
    if receipt:
        receipt.parent.mkdir(parents=True, exist_ok=True)
        receipt.write_bytes((json.dumps(report, indent=2, ensure_ascii=False)+"\n").encode("utf-8"))
    print(json.dumps(report, ensure_ascii=False))
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("directory", type=Path)
    parser.add_argument("--sheet", type=Path)
    parser.add_argument("--receipt", type=Path)
    args = parser.parse_args()
    render(args.source, args.directory, args.sheet, args.receipt)
