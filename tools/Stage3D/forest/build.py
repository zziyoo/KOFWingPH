"""Build the forest arena from pinned CC0 inputs. Python 3.11 + NumPy + Pillow."""
import argparse
import hashlib
import io
import json
import math
from pathlib import Path
import random
import struct
import urllib.request

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
MANIFEST = HERE / "assets.json"
args = argparse.ArgumentParser()
args.add_argument("cache", type=Path, help="directory with original files outside the repository")
args.add_argument("--download", action="store_true", help="download missing source files")
args.add_argument("--output", type=Path, default=HERE.parents[2] / "data/stage3d/forest/scene.glb")
mode = args.add_mutually_exclusive_group()
mode.add_argument("--verify", action="store_true", help="rebuild in memory and compare the GLB and manifest")
mode.add_argument("--record", action="store_true", help="write the new GLB and refresh derived hashes")
opts = args.parse_args()
cache = opts.cache
cache.mkdir(parents=True, exist_ok=True)
manifest = json.loads(MANIFEST.read_text(encoding="utf8"))
for asset in manifest["assets"]:
    for source in asset["sources"]:
        url = source["url"]
        filepath = cache / url.split("/")[-1]
        if not filepath.is_file() and opts.download:
            request = urllib.request.Request(url, headers={"User-Agent": "NewKOF/1.0 (Stage3D build)"})
            with urllib.request.urlopen(request, timeout=120) as response:
                body = response.read()
                if hashlib.sha256(body).hexdigest() != source["sha256"]:
                    raise ValueError(f"Unexpected download digest for {url}")
                filepath.write_bytes(body)
        if hashlib.sha256(filepath.read_bytes()).hexdigest() != source["sha256"]:
            raise ValueError(f"Unexpected input digest for {filepath}")

rng = random.Random(1953)
u = rng.uniform
pi, sin, cos, tau = math.pi, math.sin, math.cos, math.tau
V = np.array


def pixels(im):
    return np.asarray(im, dtype=np.float32)


def rgb(a):
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def noise(size, cells, seed):
    # Periodic noise for the moss and the pools of sunlight.
    data = np.random.default_rng(seed).integers(0, 256, (cells, cells), dtype=np.uint8)
    unit = size // cells
    canvas = Image.fromarray(np.pad(data, 2, mode="wrap")).resize((size + 4*unit,) * 2, Image.Resampling.BICUBIC)
    return pixels(canvas)[2*unit:-2*unit, 2*unit:-2*unit] / 255.


def paving():
    diffuse = pixels(Image.open(cache / "lichen_rock_diff_1k.jpg"))
    occlusion = pixels(Image.open(cache / "lichen_rock_ao_1k.jpg").convert("L")) / 255
    normal = pixels(Image.open(cache / "lichen_rock_nor_gl_1k.jpg").convert("RGB")) / 127.5 - 1
    stone = (110 + diffuse.mean(axis=2) * 1.09) * occlusion**.75
    stone *= 1 + normal[:, :, 0]*.53 + normal[:, :, 1]*.62
    moss = np.clip((noise(1024, 4, 6) + noise(1024, 32, 4)*.6 + noise(1024, 256, 9)*.32 - 1.18)*4, 0, 1)
    return rgb(stone[:, :, None] * (1 - moss[:, :, None]*[.24, .08, .54]))


def canopy():
    """Bake only individual twigs into cutout clusters. The branches and trees remain 3D."""
    diffuse = pixels(Image.open(cache / "island_tree_01_leaves_diff_1k.jpg"))
    atlas = rgb((diffuse + [7, 4, 18])*[3.3, 2.8, 4.5])
    atlas.putalpha(Image.open(cache / "island_tree_01_leaves_alpha_1k.png").convert("L"))
    leaves = [atlas.crop(box) for box in [(184, 0, 354, 481), (354, 0, 523, 481),
                                          (706, 0, 850, 480), (0, 510, 168, 1024),
                                          (210, 570, 369, 1015)]]
    canvas = Image.new("RGBA", (1024, 1024))
    for radius, count in [(430, 20), (335, 22), (205, 16), (115, 10)]:
        for j in range(count):
            angle = j * tau / count + u(-.2, .2)
            for _ in range(13):
                d = radius * u(.68, 1.04)
                a = angle + u(-.21, .21)
                x, y = 512 + d*sin(a), 512 - d*cos(a)
                w = int(u(20, 67))
                leaf = rng.choice(leaves).resize((w, int(w * u(1.6, 2.8))))
                leaf = leaf.rotate(-math.degrees(a) + u(-60, 60), expand=True)
                val = u(.5, 1.22)
                leaf = rgb(pixels(leaf)*[val, val, val, 1])
                canvas.alpha_composite(leaf, (int(x-leaf.width/2), int(y-leaf.height/2)))
    return canvas.resize((512, 512), Image.Resampling.LANCZOS)


textures = {
    "Stone": paving(),
    "Bark": rgb(75 + pixels(Image.open(cache / "island_tree_01_branches_diff_1k.jpg"))*1.24),
    "Earth": rgb(66 + pixels(Image.open(cache / "forest_ground_04_diff_1k.jpg"))).resize((512, 512)),
    "Foliage": canopy(),
    "Solid": None,
}
distant = pixels(textures["Foliage"].resize((128, 128)))
distant[:, :, :3] = distant[:, :, :3]*.235 + 165.
textures["DistantFoliage"] = rgb(distant)

# Each primitive has one material. Batch by material to avoid hundreds of draw calls.
verts = {k: [] for k in textures}
indices = {k: [] for k in textures}


def face(mat, points, color, uv=None):
    if uv is None:
        uv = ((0, 1), (1, 1), (1, 0), (0, 0))
    cols = color if np.ndim(color) == 2 else [color]*len(points)
    base = len(verts[mat])
    for p, t, c in zip(points, uv, cols):
        verts[mat].append((*p, *t, *c))
    indices[mat].extend([base, base+1, base+2])
    if len(points) == 4:
        indices[mat].extend([base+2, base+3, base])


def unit(x):
    return x / max(1.e-8, np.linalg.norm(x))


def haze(p, c):
    x, y, z = p
    h = min(1, max(0, (-z - 7) / 23))**1.65
    # Pools of warm sunlight between cool, shaded trees.
    sky = V([123, 187, 176]) + V([120, 64, 50]) * math.exp(-((x+.15*y)/6)**2)
    return V(c)*(1-h) + h*sky


def branch(start, end, radius, tip, color, sides=7, mat="Bark", rough=.085, tex=2):
    axis = unit(end-start)
    a = unit(np.cross(axis, [0, 0, 1] if abs(axis[2]) < .8 else [1, 0, 0]))
    b = np.cross(axis, a)
    base = len(verts[mat])
    for i in range(sides+1):
        w = tau*i/sides
        normal = a*cos(w) + b*sin(w)
        offset = normal * (1 + rough*(sin(w*5) + cos(w*7)))
        light = max(0, normal @ [-.78, .46, -.53])
        c = V(color) * ([.6, .68, .73]+V([.88, .75, .5])*light)
        for point, r, v in ((start, radius, 1.), (end, tip, 0.)):
            p = point + offset*r
            shade = 1+.12*cos(2*p[0]+p[1]*3)
            if mat == "Solid" and -19 < p[2] < -17:
                shade = .92 + .29*sin(3*p[1]+p[0]) + .16*cos(p[0]-.38)
            verts[mat].append((*p, i/sides*tex, v, *haze(p, c * shade)))
        if i:
            j = base + (i-1)*2
            indices[mat].extend([j, j+2, j+1, j+1, j+2, j+3])


def bush(center, w, h, color, count=6):
    if center[2] < -18:
        color = V(color)*[.56, 1.28, 1.42]
    for i in range(count):
        a = u(-1.35, 1.35)
        dx = V([w*cos(a), u(-.6, .6)*h, w*sin(a)])*.5
        dy = V([u(-.22, .22)*w, h, u(-.6, .6)*h])*.5
        p = center + V([u(-.37, .37)*w, u(-.18, .18)*h, u(-.34, .34)*w])
        c = V(color)*u(.67, 1.18)
        face("DistantFoliage" if p[2] < -20 else "Foliage",
             (p-dx-dy, p+dx-dy, p+dx+dy, p-dx+dy),
             [haze(p, c*l) for l in (.53, .66, 1.12, 1.3)])


def box(center, dims, color, mat="Stone", pitch=0, top=1):
    # Truncated square sections for the stonework.
    x, y, z = center
    w, h, d = V(dims)*.5
    rings = []
    for j, scale in [(-1, 1), (1, top)]:
        rings.append([V([x + dx*w*scale, y + j*h + pitch*dx, z + dz*d*scale])
                      for dx, dz in [(-1, 1), (1, 1), (1, -1), (-1, -1)]])
    lo, hi = rings
    def lit(p, factor):
        if -15.2 < z < -6 and mat == "Stone":
            # Sample a continuous shadow field across adjacent stair blocks.
            f = .87 + .17*sin(2*p[0]+.37*p[2]) + .11*cos(2*p[2]+.21*p[0])
        else:
            f = 1
        return haze(p, V(color)*f*factor)
    face(mat, hi, [lit(p, 1.26) for p in hi])
    face(mat, lo[::-1], [lit(p, .45) for p in lo[::-1]])
    for i, l in enumerate([.9, .57, .76, 1.1]):
        j = (i+1)%4
        side = (lo[i], lo[j], hi[j], hi[i])
        face(mat, side, [lit(p, l) for p in side])


def rocks_mesh():
    # Quantize the scan in local coordinates, then reproject a moss granite
    # material for continuous detail across UV seams on the reduced mesh.
    source = json.loads((cache / "boulder_01_1k.gltf").read_text(encoding="utf8"))
    def access(i, typ, n):
        block = source["bufferViews"][source["accessors"][i]["bufferView"]]
        return np.fromfile(cache / "boulder_01.bin", typ, block["byteLength"]//4,
                           offset=block["byteOffset"]).reshape(-1, n)

    v = access(0, "<f4", 3)
    f = access(3, "<u4", 3)
    grid = np.rint((v-v.min(0))*5.4)
    _, remap = np.unique(grid, axis=0, return_inverse=True)
    xyz = np.stack([np.bincount(remap, weights=a)/np.bincount(remap) for a in v.T], axis=1)
    tris = remap[f]
    tris = tris[(np.diff(np.sort(tris), axis=1) > 0).all(1)]
    tris = tris[np.unique(np.sort(tris), axis=0, return_index=True)[1]]
    return xyz, tris


boulder, rock_indices = rocks_mesh()


def rock(center, size, tone):
    angle = u(-pi, pi)
    xyz = (boulder * size) @ [[cos(angle), 0, sin(angle)], [0, 1, 0], [-sin(angle), 0, cos(angle)]] + center
    for tri in rock_indices:
        v = xyz[tri]
        n = unit(np.cross(v[1]-v[0], v[2]-v[0]))
        uv = np.delete(v, np.argmax(abs(n)), axis=1)*.47
        light = max(0, n @ [-.58, .8, -.24])
        color = V([55, 77, 79]) + V([112, 105, 78])*light
        if n[1] > .6:
            color *= [.81, 1.06, .77]
        face("Stone", v, haze(center, color*tone), uv)


def torii(x, y, z):
    red = V([203, 54, 31])
    black = V([7, 16, 23])
    for sign in [-1, 1]:
        foot = V([x + sign*2.14, y, z])
        top = V([x + sign*1.91, y+3.48, z])
        for j in range(12):
            a, b = j/12, (j+1)/12
            branch(foot+(top-foot)*a, foot+(top-foot)*b, .26-.055*a, .26-.055*b,
                   red, 12, "Solid", 0)
        branch(foot, foot+[0, .72, 0], .32, .29, black, 12, "Solid", 0)
        box(foot, (.85, .38, .9), [140, 165, 145])
        box(top, (.64, .21, .65), black, "Solid")
        for i in range(2):
            x0 = x + sign*(.94+1.85*i)
            offset = i*.095
            box((x0, y+3.62+offset, z), (1.87, .33, .52), red, "Solid", offset*sign)
            box((x0, y+3.87+offset, z), (1.9, .19, .67), black, "Solid", offset*sign)
    box((x, y+2.72, z), (5.71, .29, .26), red, "Solid")
    box((x, y+3.17, z+.1), (.43, .95, .4), black, "Solid")


def lantern(x, y, z, s):
    body = V([123, 155, 138])
    light = V([255, 193, 76])
    def section(h, w, t, r, c, mat="Stone"):
        box((x, y+h*s, z), (w*s, t*s, w*s), c, mat, top=r)
    section(.05, .77, .25, .83, body*.86)
    section(.22, .56, .10, .74, body)
    section(.55, .39, .63, .63, body*.9)
    section(.90, .39, .19, 1.94, body*.74)
    section(1.05, .82, .12, .92, body)
    section(1.30, .46, .39, .96, light, "Solid")
    for dx in [-.23, .23]:
        for dz in [-.23, .23]:
            box((x+dx*s, y+1.3*s, z+dz*s), (.09*s, .42*s, .09*s), body*.64)
    box((x, y+1.3*s, z+.24*s), (.028*s, .41*s, .04*s), body*.76)
    section(1.54, .59, .1, 1.09, body*.71)
    section(1.63, 1.05, .10, .91, body*.85)
    section(1.79, .95, .24, .28, body*[.86, .98, .62])
    section(1.98, .23, .15, .74, body*.79)
    section(2.1, .18, .1, .06, body)


def tree(x, z, r, height, tilt, tint=1):
    p = V([x, -.12, z])
    c = V([78, 89, 85])*tint
    if z > -7:
        for _ in range(10):
            a = u(0, tau)
            direction = V([cos(a), 0, sin(a)])
            knee = p + direction*r*u(.96, 1.58) + [0, .23, 0]
            branch(p+[0, r*1.4, 0], knee, r*.63, r*.36, c)
            branch(knee, knee + direction*r*u(1.4, 2.72) - [0, .16, 0], r*.39, .04, c)
    sides = 12 if z > -9 else 7
    for i in range(4):
        q = p + V([u(-.17, .17) + tilt, height*.25, u(-.32, .32)])
        if i == 0 and z > -9:
            q[1] += 1.45
        branch(p, q, r*[1.38, .98, .82, .64][i], r*[1.04, .93, .74, .48][i], c, sides,
               mat="Solid" if z < -18 else "Bark")
        p = q
        if i > 1 or z < -34:
            continue
        t = (1 if x < 0 else -1)*(-1)**i
        arm = q + V([t*u(.6, 1.46), u(.35, 1.07), u(-1, 1)])
        if i == 0:
            arm[1] += 2.31 if z > -17 else .24
        end = arm + V([t*u(.67, 1.92), u(.2, .94), u(-1, 1)])
        branch(q, arm, r*.48, r*.25, c)
        branch(arm, end, r*.27, .035, c)
        bush(end, u(2.2, 3.6), u(1.2, 2.2), [92, 153, 84], 5)
        if z > -13:
            spur = arm + V([t*.45, 1.1, .8])
            branch(arm, spur, r*.2, .015, c)
            bush(spur, 2.5, 1.45, [136, 183, 68], 4)


def ground():
    mask = sum(noise(1024, cells, cells)*w for cells, w in [(8, .31), (16, .4), (64, .17), (256, .12)])
    mask = np.clip((mask-.42)*5.2, 0, 1)
    # The stripe where fighters stand is exactly Y=0. Mortar and moss are painted in.
    for i in range(-19, 19):
        for j in range(-4, 10):
            x = (i + .5*(j%2))*1.24
            z = (j-.5)*.78
            n = 12 if abs(x) < 8 and abs(z) < 4 else 2
            a, b = u(0, 1), u(0, 1)
            base = len(verts["Stone"])
            strength = u(.85, 1.08)
            for k in range(n+1):
                for l in range(n+1):
                    px = x+1.24*k/n
                    pz = z+.78*l/n
                    dapple = mask[int((pz+4)*117)%1024, int((px+14)*96)%1024]
                    strength_here = strength * (.56 if k in (0, n) or l in (0, n) else 1)
                    color = (V([104, 132, 142]) + V([132, 111, 73])*dapple) * strength_here
                    verts["Stone"].append((px, 0, pz, a+k/n*.66, b+l/n*.43, *color))
                    if k*l:
                        last = base + k*(n+1)+l
                        indices["Stone"].extend([last-n-2, last-n-1, last, last-n-2, last, last-1])
    for i in range(-20, 20):
        for j in range(20):
            p0 = V([3*i, -.023, -2.7-3*j])
            quad = [p0, p0+[3, 0, 0], p0+[3, 0, -3], p0+[0, 0, -3]]
            if j < 6:
                face("Earth", quad, [haze(p, [84, 109, 78]) for p in quad])
            else:
                face("Solid", quad, [haze(p, [84, 109, 78]) for p in quad])
    # Scattered leaves stay below the fighters.
    for _ in range(920):
        x, z = u(-10, 10), u(-3, 2.3)
        if z > -1.8 and rng.random() > .22:
            continue
        a = u(0, tau)
        p = V([x, .004, z])
        dx = V([cos(a), 0, sin(a)]) * u(.016, .047)
        dy = V([-sin(a), 0, cos(a)]) * u(.008, .017)
        c = V(rng.choice([[123, 67, 22], [201, 148, 57], [101, 117, 31]]))*u(.67, 1.16)
        face("Solid", [p-dx, p-dy, p+dx, p+dy], c)


def grove():
    ground()
    torii(.86, .69, -18)
    box((.86, .64, -20.), (6.2, .1, 11), [107, 125, 126])
    for i in range(13):
        for j in range(4):
            x = (j-1.5)*1.16
            shade = .94 + .047*sin(1.37*x+i*.42)
            box((.86+x, i*.059-.031, -6.6-i*.625), (1.151, .127, .638),
                V([139, 147, 133])*shade)
        for sign in (-1, 1):
            box((.86+2.39*sign, i*.059, -6.6-i*.625), (.22, .24, .65), [95, 114, 90])
    for i in range(5):
        for j in range(3):
            box((.86+1.21*(j-1)+.14*cos(i*1.28), -.018, -3.83-i*.58), (1.18, .055, .53),
                V([114, 139, 124])*(.79+.22*sin(14*i+j)))
    for x, z in [(-1.69, -7), (3.42, -7), (-1.69, -11), (3.42, -11)]:
        lantern(x, (-z-7)*.096, z, .65)
    for x, z, s in [(-3.51, -2.91, .82), (4.53, -3.12, 1.04), (8.2, -3.36, .78), (-8.33, -3.54, 1.)]:
        lantern(x, 0, z, s)
    # Layered ridges close off the distant horizon without a panorama.
    for layer in range(3):
        z = -36-layer*9
        for i in range(-26, 26):
            x = i*2.5
            def summit(a):
                return 3+layer*2 + 1.61*sin(a*.33+layer) + .58*sin(a*1.51) + .37*cos(a*.68)
            low = V([160, 195, 158]) + V([21, 13, 15])*layer
            high = low + [16, 11, 14]
            face("Solid", [(x,-.15,z+4), (x+2.5,-.15,z+4),
                           (x+2.5,summit(x+2.5),z), (x,summit(x),z)], [low, low, high, high])
    # Distant forest disappears into sunlit mist. A narrow gap leads to the gate.
    for layer in range(6):
        for i in range(-10, 11):
            z, x = -11-layer*5.1+u(-1.5, 1.5), (i+u(-.37, .37))*(1.7+layer*.36)
            if abs(x-.8) < 4.3 and layer < 2:
                continue
            if 1 < layer < 4 and abs(x-.8)<4:
                x += 5 if x>.8 else -5
            tree(x, z, u(.18, .63), u(10, 18), u(-.5, .5), u(.68, 1.3))
            bush(V([x, .4, z]), u(3, 6), u(2, 5), [62, 107, 66], 3)
    for x, z, r, h, lean in [
        (-10.1, -5.1, .59, 14, -.18), (-7.2, -8.3, .48, 11, .22),
        (-5.38, -3.76, .91, 11.4, .58), (-3.42, -6.3, .28, 12, -.49),
        (5.2, -6.2, .38, 11, .26), (6.7, -4.43, .74, 11, -.52),
        (8.1, -6.5, .41, 14, -.29), (10.18, -4.3, .95, 12, .12),
    ]:
        tree(x, z, r, h, lean, .93)
    for _ in range(104):
        x, z = u(-9, 10), u(-10, -3.8)
        if abs(x-.8) > 2.8:
            bush(V([x, .51, z]), u(.8, 2.8), u(.64, 1.76), [72, 129, 73], 4)
    for x, z, s in [(-4.74, -3.1, .9), (-2.79, -3.96, .85), (-1.7, -4, .46),
                     (3.44, -4.09, 1.26), (5.42, -3.1, .84), (7.55, -3.5, .64),
                     (-7.44, -3.52, .95), (-6.65, -5.16, 1.53), (7.7, -7.81, 1.67)]:
        rock((x, -.1, z), s, u(.7, 1.17))
        rock((x+.7, -.04, z+.4), s*.48, u(.7, 1.17))
    for _ in range(142):
        x, z = u(-11, 11), u(-4, -2.47)
        if abs(x-.79) < 1.57:
            continue
        h = u(.26, .68)
        bush(V([x, h*.4, z]), u(.49, .98), h, V([138, 194, 81])*u(.58, 1.43), 3)
    for _ in range(850):
        x, z = u(-10, 10), u(-3.8, -2.17)
        if abs(x-.8) < 1.45:
            continue
        p = V([x, .003, z])
        h = u(.074, .31)
        tone = V([105, 170, 63])*u(.61, 1.25)
        for _ in range(4):
            d = V([u(-.12, .12), h*u(.42, 1.23), u(-.04, .04)])
            t = V([.012, 0, 0])
            face("Solid", [p-t, p+t, p+d], [tone*.27, tone*.34, tone*1.29])
        if rng.random() < .2:
            q = p + d
            face("Solid", [q-t, q-[0, .02, 0], q+t, q+[0, .02, 0]], [247, 198, 95])


def save():
    doc = dict(asset={"version": "2.0", "generator": "NewKOF Verdant Trail"},
               scene=0, scenes=[{"nodes": [0]}], nodes=[{"name": "Grove", "mesh": 0}],
               extensionsUsed=["KHR_materials_unlit"], meshes=[{"primitives": []}],
               bufferViews=[], accessors=[], materials=[], textures=[], images=[])
    data = bytearray()

    def block(b):
        data.extend(b"\0"*(-len(data)%4))
        doc["bufferViews"].append(dict(buffer=0, byteOffset=len(data), byteLength=len(b)))
        data.extend(b)
        return len(doc["bufferViews"])-1

    def access(a, kind, component=5126, **kw):
        acc = dict(bufferView=block(a.tobytes()), componentType=component, count=len(a), type=kind, **kw)
        doc["accessors"].append(acc)
        return len(doc["accessors"])-1

    batches = []
    for name, im in textures.items():
        batch = {"material": name}
        batches.append(batch)
        mat = dict(name=name, doubleSided=True, extensions={"KHR_materials_unlit": {}})
        if im is not None:
            buf = io.BytesIO()
            fmt = "png" if im.mode == "RGBA" else "jpeg"
            im.save(buf, format=fmt, quality=91)
            batch["textureSha256"] = hashlib.sha256(buf.getvalue()).hexdigest()
            i = len(doc["images"])
            doc["images"].append(dict(mimeType="image/"+fmt, name=name, bufferView=block(buf.getvalue())))
            doc["textures"].append(dict(source=i))
            mat["pbrMetallicRoughness"] = dict(baseColorTexture=dict(index=i), metallicFactor=0)
            if fmt == "png":
                mat.update(alphaMode="MASK", alphaCutoff=.46)
        doc["materials"].append(mat)
        geometry_start = len(data)
        v = np.asarray(verts[name], dtype="<f4")
        pos = v[:, :3]
        srgb = np.clip(v[:, 5:8]/255., 0, 1)
        linear = np.where(srgb <= .04045, srgb/12.92, ((srgb+.055)/1.055)**2.4)
        color = np.column_stack([np.rint(linear*65535), np.full(len(v), 65535)]).astype("<u2")
        # Keep authored topology on import. Normals do not affect baked lighting.
        ix = np.array(indices[name], dtype="<u4" if len(v)>65535 else "<u2")
        tri = ix.reshape(-1, 3)
        a, b, c = pos[tri[:, 0]], pos[tri[:, 1]], pos[tri[:, 2]]
        face_normals = np.cross(b-a, c-a)
        normals = np.zeros_like(pos)
        for column in tri.T:
            np.add.at(normals, column, face_normals)
        normals[np.linalg.norm(normals, axis=1) == 0] = [0, 1, 0]
        normals /= np.linalg.norm(normals, axis=1)[:, None]
        attributes = dict(POSITION=access(pos, "VEC3", min=pos.min(0).tolist(), max=pos.max(0).tolist()),
                          NORMAL=access(normals, "VEC3"),
                          COLOR_0=access(color, "VEC4", 5123, normalized=True))
        if im is not None:
            attributes["TEXCOORD_0"] = access(v[:, 3:5], "VEC2")
        i = access(ix, "SCALAR", 5125 if len(v)>65535 else 5123)
        doc["meshes"][0]["primitives"].append(dict(material=len(doc["materials"])-1, attributes=attributes, indices=i))
        batch.update(geometrySha256=hashlib.sha256(data[geometry_start:]).hexdigest(),
                     vertices=len(v), triangles=len(ix)//3)
        print(name, len(v), "vertices", len(ix)//3, "triangles")
    data.extend(b"\0"*(-len(data)%4))
    doc["buffers"] = [dict(byteLength=len(data))]
    desc = json.dumps(doc, separators=(",", ":")).encode()
    desc += b" "*(-len(desc)%4)
    glb = struct.pack("<4sIII4s", b"glTF", 2, 28+len(desc)+len(data), len(desc), b"JSON")
    glb += desc + struct.pack("<I4s", len(data), b"BIN\0") + data
    metadata = {"sha256": hashlib.sha256(glb).hexdigest(), "bytes": len(glb), "batches": batches}
    print(opts.output, len(glb), metadata["sha256"])
    if opts.verify:
        if metadata != manifest["converted"] or glb != opts.output.read_bytes():
            raise ValueError("Generated geometry, textures, GLB or manifest do not match.")
        print("Source files, derived hashes and checked-in GLB verified.")
        return
    opts.output.parent.mkdir(parents=True, exist_ok=True)
    temporary = opts.output.with_suffix(".glb.tmp")
    temporary.write_bytes(glb)
    temporary.replace(opts.output)
    if opts.record:
        manifest["converted"] = metadata
        MANIFEST.write_text(json.dumps(manifest, indent=2)+"\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    grove()
    save()
