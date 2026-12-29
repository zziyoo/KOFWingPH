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


def bake(name, scale, lift, tex="1k"):
    """Approximate a fixed, broad skylight and oblique sun in tangent space."""
    def plane(kind, mode):
        return pixels(Image.open(cache / f"{name}_{kind}_{tex}.jpg").convert(mode)) / 255.
    color = plane("diff", "RGB")
    ao = plane("ao", "L")
    normal = plane("nor_gl", "RGB")*2-1
    rough = plane("rough", "L")
    light = np.clip(normal @ np.array([-.67, .51, .54], dtype="f4"), 0, 1)
    n_dot_h = np.clip(normal @ np.array([-.38, .34, .86], dtype="f4"), 0, 1)
    highlight = (1-rough)*n_dot_h**(8 + 36*(1-rough))
    shade = (.49+.89*light)*ao**.64
    return rgb((color*scale+lift)*shade[:, :, None] + 48*highlight[:, :, None])


def canopy():
    """Distribute individually scanned leaves along branching stems."""
    r = random.Random(17)
    diffuse = pixels(Image.open(cache / "island_tree_01_leaves_diff_1k.jpg"))
    atlas = rgb((diffuse + [7, 4, 18])*[2.98, 2.9, 3.6])
    atlas.putalpha(Image.open(cache / "island_tree_01_leaves_alpha_1k.png").convert("L"))
    leaves = [atlas.crop(box) for box in [(184, 0, 354, 481), (354, 0, 523, 481),
                                          (706, 0, 850, 480), (0, 510, 168, 1024),
                                          (210, 570, 369, 1015)]]
    canvas = Image.new("RGBA", (1024, 1024))
    for j in range(19):
        angle = j*tau/19 + r.uniform(-.11, .11)
        length = r.uniform(.45, 1.)
        for s in range(8):
            for sign in [-1, 1]:
                a = angle + sign*(.44-.034*s)
                d = (84+44*s)*length
                x, y = 512+d*sin(a), 512-d*cos(a)
                for _ in range(4):
                    w = r.randint(14, 34)
                    leaf = r.choice(leaves).resize((w, int(w*r.uniform(1.7, 2.8))))
                    leaf = leaf.rotate(-math.degrees(a) + r.uniform(-60, 60), expand=True)
                    val = r.uniform(.57, 1.24)
                    leaf = rgb(pixels(leaf)*[val, val, val, 1])
                    canvas.alpha_composite(leaf, (int(x-leaf.width/2+r.uniform(-45,45)),
                                                  int(y-leaf.height/2+r.uniform(-45,45))))
    return canvas


def fern_leaves():
    texture = rgb(38+pixels(Image.open(cache/"fern_02_diff_1k.jpg"))*[1.6, 1.52, 1.68])
    alpha = pixels(Image.open(cache/"fern_02_alpha_1k.png"))
    texture.putalpha(rgb(alpha/257.))
    return texture


textures = {
    "Stone": paving(),
    "Cedar": bake("japanese_cedar_bark", 350, 53),
    "Pavers": bake("grey_stone_path", 352, 48, "2k"),
    "Moss": bake("mossy_rock", 250, 37),
    "Vermilion": bake("wood_peeling_paint_weathered", 255, 120).resize((512, 512)),
    "Earth": rgb(66 + pixels(Image.open(cache / "forest_ground_04_diff_1k.jpg"))).resize((512, 512)),
    "Foliage": canopy(),
    "Fern": fern_leaves(),
    "Solid": None,
}
distant = pixels(textures["Foliage"].resize((256, 256)))
distant[:, :, :3] = distant[:, :, :3]*.22 + 187.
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
    h = min(1, max(0, (-z - 4) / 27))**1.52
    sky = V([123, 156, 156]) + V([91, 61, 42]) * math.exp(-((x+.21*y)/8.5)**2)
    return V(c)*(1-h) + h*sky


def branch(start, end, radius, tip, color, sides=7, mat="Cedar", rough=.085, tex=2):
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
            verts[mat].append((*p, i/sides*tex, v, *haze(p, c * shade)))
        if i:
            j = base + (i-1)*2
            indices[mat].extend([j, j+2, j+1, j+1, j+2, j+3])


def bush(center, w, h, color, count=6):
    tone = V(color)*[1.06, .93, .89] + [14, 15, 16]
    for i in range(count):
        a = u(-.97,.97) if center[2] < -15 else u(-1.26,1.26)
        dx = V([w*cos(a), u(-.34, .34)*h, w*sin(a)])*.5
        dy = V([u(-.32, .32)*w, h, u(-.65, .65)*h])*.5
        p = center + V([u(-.33, .33)*w, u(-.23, .23)*h, u(-.34, .34)*w])
        c = tone*u(.66, 1.07)
        face("DistantFoliage" if p[2] < -15 else "Foliage",
             (p-dx-dy, p+dx-dy, p+dx+dy, p-dx+dy),
             [haze(p, c*l) for l in (.59, .64, 1.12, 1.24)])


def fern(x, y, z, height):
    for k in range(8):
        a = k*tau/8+u(-.3, .3)
        span = V([cos(a), 0, sin(a)])*height*u(.46, .82)
        g = V([-sin(a), .4, cos(a)])*height*.1
        p = V([x,y,z])
        up = V([0,height*u(.8, 1.2),0])
        c = V([137, 174, 117])*u(.72, 1.09)
        left, right, top, bottom = rng.choice([(.076,.244,.105,.96), (.311,.458,.02,.775), (.696,.861,.102,.92)])
        for j in range(4):
            t, v = j/4, (j+1)/4
            u0, u1 = bottom+(top-bottom)*t, bottom+(top-bottom)*v
            p0 = p + span*t + up*(1.68*t-1.15*t*t)
            p1 = p + span*v + up*(1.68*v-1.15*v*v)
            face("Fern", (p0-g, p0+g, p1+g, p1-g), [c*(.38+.74*s) for s in (t,t,v,v)],
                 [(left,u0),(right,u0),(right,u1),(left,u1)])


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
        color = V([55., 77., 79.]) + V([112, 105, 78])*light
        if n[1] > .6:
            color *= [.81, 1.06, .77]
        face("Moss", v, haze(center, color*tone), uv)


def lathe(at, levels, color, mat="Stone", sides=16, tilt=0., crown=0., worn=.009):
    """Turn a profile around Y. Profile entries are height, radius, baked AO."""
    x, y, z = at
    base = len(verts[mat])
    for i, (h, r, ao) in enumerate(levels):
        for j in range(sides+1):
            angle = tau*(j/sides+.5/sides)
            dx, dz = sin(angle), cos(angle)
            wear = cos(angle*7+x*.46+h*27) + sin(angle*5+y*.63+h*52)
            d = r*(1+wear*worn)
            p = V([x+dx*d+h*tilt, y+h+crown*r*cos(angle*6)+r*worn*wear, z+dz*d])
            light = .83-.46*dx-.16*dz+.12*sin(angle*3)
            c = V(color)*ao*light
            if mat == "Vermilion":
                c *= .91+.28*cos(p[1]*4+dx*2)
            verts[mat].append((*p, j/sides*3, .82-h*1.19, *haze(p, c)))
            if i*j:
                k = base + i*(sides+1)+j
                indices[mat].extend([k-sides-2,k-sides-1,k,k-sides-2,k,k-1])


def torii(x, y, z):
    red, soot, brass = V([247, 82, 38]), V([40, 49, 51]), V([220, 163, 76])
    # Tapered lacquer columns, bronze shoes, iron bands and stone plinths.
    for sign in [-1, 1]:
        foot = V([x + sign*1.85, y, z])
        tilt = -.067*sign
        lathe(foot, [(-.18,.45,.48),(.03,.45,.76),(.14,.38,1.17),(.16,.24,.92)],
              [177,174,155], "Moss")
        profile = [(h, .213-h*.0127, .63 if h < .8 or h > 3.18 else 1.32)
                   for h in np.linspace(.17,3.58,16)]
        lathe(foot, profile, red, "Vermilion", 24, tilt, worn=0)
        lathe(foot, [(.11,.257,.53),(.21,.255,.76),(.24,.229,1),(.79,.222,.95),
                     (.816,.239,1.08),(.855,.236,1.45),(.87,.20,1.61)], soot, "Solid", 24, tilt, worn=0)
        for h in [.29,.73]:
            lathe(foot, [(h,.227,.71),(h+.022,.228,1.15)],brass,"Solid",24,tilt,worn=0)
        for h in np.linspace(.37, .64, 3):
            for a in [-.8,0,.8]:
                q = foot+V([.23*sin(a)+h*tilt,h,.23*cos(a)])
                lathe(q, [(-.018,.011,.74),(.004,.022,1),(.02,.01,1.1)], brass,"Solid",6)
        top = foot+[tilt*3.41,3.41,0]
        lathe(top, [(-.12,.169,.97),(-.06,.248,.88),(.009,.263,.98),(.064,.263,1.24)],
              soot, "Solid", 24)
        box((top[0],y+3.48,z), (.63,.081,.58), red, "Vermilion")
        box((x+sign*1.87,y+2.85,z), (.65,.078,.34), red, "Vermilion", .048*sign)
    # Curved kasagi and shimaki. Sample both along a sweep instead of segmented boxes.
    for width, thickness, depth, lift, color, mat in [
        (2.97,.17,.38,3.59,red,"Vermilion"), (3.06,.056,.46,3.7,brass*.65,"Solid"),
        (3.13,.145,.6,3.79,soot,"Solid"), (3.21,.069,.66,3.89,[78,89,81],"Moss")]:
        for i in range(24):
            a, b = i/12-1, (i+1)/12-1
            pts = []
            for t in [a,b]:
                h = y+lift+.246*t**4
                pts.append([V([x+t*width,h+thickness*sy,z+depth*sz]) for sy,sz in
                            [(-.5,.5),(.5,.5),(.5,-.5),(-.5,-.5)]])
            for k, light in enumerate((1.04,1.5,.63,.43)):
                quad = (pts[0][k-1],pts[1][k-1],pts[1][k],pts[0][k])
                tint = 1+.16*cos(6*a+.9)
                face(mat,quad,[haze(p,V(color)*light*tint) for p in quad],
                     [(a*4,1),(b*4,1),(b*4,.65),(a*4,.65)])
            if i in (0,23):
                face(mat,pts[int(i==23)],haze((x,y,z),V(color)*.77))
    box((x,y+2.73,z-.023), (4.98,.177,.17), red, "Vermilion")
    for dx in [-2.43,2.43]:
        box((x+dx,y+2.73,z-.013), (.091,.191,.2), soot, "Solid")
    box((x,y+3.091,z+.095), (.37,.87,.16), red, "Vermilion")
    for w,h,d,col in [(.47,.796,.184,soot),(.41,.73,.205,brass),(.355,.687,.225,soot)]:
        box((x,y+3.135,z+d), (w,h,.04), col, "Solid")
    for j in range(3):
        q = V([x,y+3.34-.203*j,z+.27])
        lathe(q, [(-.058,.04,.82),(.008,.072,1),(.056,.024,1.32)],brass,"Solid",6)
    # Braided rope and folded paper streamers.
    def rope(t):
        return V([x+1.74*t, y+2.14+.32*t*t,z+.23])
    for i in range(44):
        a,b = i/22-1,(i+1)/22-1
        branch(rope(a),rope(b),.056,.056,[201,161,92] if i%2 else [156,122,77],7,"Solid",.035)
    for t in [-.76,-.51,-.26,0,.26,.51,.76]:
        q = rope(t)
        for j in range(4):
            offset = V([.069*(-1)**j,-.104,.018*j])
            side = V([.043, .015, .01])
            face("Solid",[q-side,q+side,q+offset+side,q+offset-side],
                 V([254,244,229])*(.84 if j%2 else 1.))
            q += offset


def lantern(x, y, z, s):
    # Kasuga stone lantern with a weathered lotus pedestal and flared hexagonal roof.
    origin = V([x,y,z])
    granite = V([166,172,160])
    def spin(profile, c=granite, material="Stone", sides=16, curvature=0):
        lathe(origin,[(h*s,r*s,ao) for h,r,ao in profile],c,material,sides,crown=curvature)
    spin([(-.09,.32,.44),(.11,.31,.68),(.13,.27,1.26),(.16,.235,.79),(.2,.176,1.17),
          (.225,.183,.74),(.273,.125,1.07),(.29,.112,.94),(.65,.093,1.09),
          (.68,.112,.64),(.717,.109,.72),(.741,.145,.63),(.772,.145,.62),
          (.79,.185,.59),(.852,.262,.57),(.88,.264,.93),(.898,.24,1.24)],sides=18)
    spin([(.886,.25,.74),(.908,.269,.82),(.96,.268,.87),(.972,.18,1.35)],sides=6)
    for h in [.32,.56,.615]:
        spin([(h,.11,.63),(h+.013,.122,1.02),(h+.03,.115,1.22)],sides=12)
    # Paper windows lit from within. Bake warm bounce onto braces and stone lip.
    for j in range(6):
        a = j*tau/6
        normal, right = V([sin(a),0,cos(a)]),V([cos(a),0,-sin(a)])
        p = origin + s*normal*.147
        def pane(u,h):
            return p+s*(right*u + V([0,h,0]))
        for k in range(4):
            h0, h1 = .967+.063*k, .967+.063*(k+1)
            bands = [[193,102,48],[255,182,78],[255,229,154],[247,179,69],[160,92,49]]
            face("Solid",[pane(-.09,h0),pane(.09,h0),pane(.09,h1),pane(-.09,h1)],
                 [bands[k],bands[k],bands[k+1],bands[k+1]])
        brace = pane(.089,.959)
        branch(brace,brace+[0,.285*s,0],.032*s,.033*s,[151,136,111],7,"Stone")
        for u0 in [-.029,.029]:
            p1 = pane(u0,.956)+normal*.004*s
            branch(p1,p1+[0,.28*s,0],.006*s,.006*s,[79,59,37],4,"Solid")
        for h in [.996,1.184]:
            branch(pane(-.09,h)+normal*.007*s,pane(.09,h)+normal*.007*s,.007*s,.007*s,
                   [89,67,42],4,"Solid")
    spin([(1.202,.17,.69),(1.231,.216,.81),(1.25,.244,.77),(1.269,.317,.68),
          (1.277,.386,.71),(1.295,.415,.76)], [171,151,127],sides=12)
    spin([(1.282,.431,.56),(1.335,.405,1.24),(1.337,.315,1.15),(1.37,.245,1.36),
          (1.446,.134,1.19),(1.491,.082,1.27)], [169,190,139],"Moss",24,.05)
    spin([(1.463,.092,.81),(1.486,.111,1.16),(1.501,.088,1.22),(1.515,.052,.75),
          (1.551,.076,.74),(1.604,.065,1.12),(1.66,.018,1.22),(1.67,.004,1.01)],
         granite,"Moss",12)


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
               mat="Solid" if z < -18 else "Cedar")
        p = q
        if i > 1 or z < -18:
            continue
        t = (1 if x < 0 else -1)*(-1)**i
        arm = q + V([t*u(.6, 1.46), u(.35, 1.07), u(-1, 1)])
        if i == 0:
            arm[1] += 2.31 if z > -17 else .24
        end = arm + V([t*u(.67, 1.92), u(.2, .94), u(-1, 1)])
        branch(q, arm, r*.48, r*.22, c)
        branch(arm, end, r*.245, .013, c)
        bush(end, u(2.2, 3.6), u(1.2, 2.2), [92, 153, 84], 5)
        if z > -13:
            spur = arm + V([t*.45, 1.1, .8])
            branch(arm, spur, r*.2, .015, c)
            bush(spur, 2.5, 1.45, [136, 183, 68], 4)


def limb(start, end, width, tip, color, bend):
    # Continuous swept section. Narrow organic fluting softens the exposed ends.
    base = len(verts["Cedar"])
    direction = unit(end-start)
    across = unit(np.cross(direction,[0,0,1]))
    up = np.cross(direction,across)
    for i in range(7):
        t = i/6
        p = start*(1-t) + end*t + bend*math.sin(pi*t)
        for j in range(10):
            a = tau*j/9
            normal = across*sin(a)+up*cos(a)
            rad = (width*(1-t) + tip*t)*(1+.063*cos(5*a+t*3))
            shade = .73+.43*max(0,normal @ [-.62,.67,-.4])+.064*sin(a*4+t*5)
            v = p+normal*rad
            verts["Cedar"].append((*v, j/9, t, *haze(v,color*shade)))
            if i*j:
                q = base+i*10+j
                indices["Cedar"].extend([q-11,q-10,q,q-11,q,q-1])


def cedar(x, z, r, height, lean):
    """Ribbed cedar trunk flaring into irregular roots, moss, and hanging ivy."""
    n, k = 26, 23
    base = len(verts["Cedar"])
    phase = u(-4, 4)
    def trunk(t):
        return V([x+lean*t*.37+.14*sin(t*.91+phase), t, z+.131*cos(t*1.14+phase)])
    def radius(t,a):
        flute = .046*sin(7*a+phase+t*.65) + .073*cos(5*a-t*.33)
        buttress = (.62+.39*cos(8*a+phase+t*.38))*math.exp(-1.9*t)
        return r*(.99-.042*t+flute+buttress)
    for i in range(k+1):
        t = height*(i/k)**1.8-.084
        for j in range(n+1):
            a = j*tau/n
            normal = V([sin(a),0,cos(a)])
            p = trunk(t)+radius(t,a)*normal
            dapple = max(0, sin(t*3.7+p[0]*4.3)+.34*cos(t*8-p[2]*8))
            rim = max(0, normal @ [-.82, 0, -.57])
            c = V([85, 103, 114]) + V([157,145,114])*(rim+.27*dapple)
            c *= (.68+.31*min(1,max(0,t)))*(.89+.19*cos(a*7+phase+t))
            verts["Cedar"].append((*p, j/n*2+phase+.04*sin(t*2), -t*.47+phase, *haze(p,c)))
            if i*j:
                q = base+i*(n+1)+j
                indices["Cedar"].extend([q-n-2,q-n-1,q,q-n-2,q,q-1])
    for i in range(12):
        a = tau*(i+u(-.1,.1))/12
        direction = V([sin(a),0,cos(a)])
        bend = V([cos(a),0,-sin(a)])*r*u(-.35,.35)
        knee = trunk(.23)+direction*r*u(1.09,1.58)
        tip = knee+direction*r*u(.37,1.13)+bend
        tip[2] = min(-2.67,tip[2])
        c = V([114,117,108])*u(.66,1.24)
        branch(trunk(.92)+direction*r*.71,knee,r*.264,r*.207,c)
        branch(knee,tip+[0,-.083,0],r*.217,r*.124,c)
        endpoint = tip+bend+direction*r*.61-[0,.29,0]
        endpoint[2] = min(-2.54,endpoint[2])
        branch(tip+[0,-.089,0],endpoint,r*.129,.04,c)
        bush(knee,.42,.26,[142,165,83],3)
    for i in range(6):
        a = u(-1.5, 1.5)
        last = None
        tmax = u(1.54,4.67)
        for t in np.arange(.073,tmax,.32):
            a += .177*sin(t*2.2+i)
            p = trunk(t) + V([sin(a),0,cos(a)])*(radius(t,a)+.04)
            if last is not None:
                branch(last,p,.014,.009,[72,69,41],4,"Solid")
            last = p
            bush(p,u(.24,.39),u(.42,.65),[93,122,87],2)
    for i in range(3):
        t = 3.92+i*1.34+u(-.2,.3)
        start = trunk(t)
        direction = 1 if x < 0 else -1
        knee = start + V([direction*u(.86,1.72),u(.41,1.2),u(-1.07,1.07)])
        c = V([114,121,117])*u(.77,1.12)
        limb(start,knee,r*.41,r*.194,c,V([-.04,-.17,.046]))
        for j in range(2):
            tip = knee+V([direction*u(.74,2.22), u(.18,1.29), u(-.8,.73)])
            limb(knee,tip,r*.203,.015,c,V([.05,.11,.069]))
            bush(tip,2.7,1.43,[119,165,96],6)
            strand = rng.getstate()
            for f in [.32,.65,.89]:
                p = knee*(1-f)+tip*f+[0,.04,0]
                end = p+V([u(-.37,.29),u(-.9,-.17),.131])
                branch(p,end,.011,.006,[82,74,41],5,"Solid")
                bush(p*.47+end*.53,.39,.54,[103,126,74],2)
                bush(end,.24,.45,[117,146,81],2)
            rng.setstate(strand)


def ground():
    # Keep the fighting line at Y=0. The PBR bake supplies cracks, grit, worn edges and AO.
    mask = sum(noise(1024, cells, cells)*w for cells, w in [(8, .31), (16, .4), (64, .17), (256, .12)])
    mask = np.clip((mask-.38)*4.77, 0, 1)
    xvals = [-24,-15,-10] + list(np.linspace(-8,8,225)) + [10,15,24]
    zvals = [-3.54]+list(np.linspace(-3.3,2.3,78))+[2.67,3.4,4.8,7.7]
    for i, x in enumerate(xvals):
        for j, z in enumerate(zvals):
            light = mask[int((z+6)*114)%1024, int((x+14)*76)%1024]
            ao = min(1., .56 + (z+3.54)*.41) if abs(x-.68)>1.5 else 1
            color = (V([117,143,154])+V([118,102,77])*light)*ao
            tex_u = .147*x+.11+.04*sin(z*1.04)
            tex_v = -.208*z+.05*sin(x*.85)
            verts["Pavers"].append((x,0,z,tex_u,tex_v,*color))
            if i*j:
                q = i*len(zvals)+j
                indices["Pavers"].extend([q-len(zvals)-1,q-len(zvals),q,q-len(zvals)-1,q,q-1])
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
        if z > -1.8 and rng.random() > .26:
            continue
        a = u(0, tau)
        p = V([x, .006, z])
        dx = V([cos(a), 0, sin(a)]) * u(.032, .073)
        dy = V([-sin(a), 0, cos(a)]) * u(.012, .023)
        c = V(rng.choice([[123, 67, 22], [201, 148, 57], [101, 117, 31]]))*u(.67, 1.16)
        face("Solid", [p-dx, p-dy, p+dx, p+dy], c)


def steps(x):
    # Split, bevelled stair treads with dark wet joints and mossy edges.
    def slab(x0,x1,y,z,d,tint):
        depth = d*.5
        cut = u(.018,.052)
        dz = u(.003,.021)
        contour = V([(x0+cut,z+depth),(x1-cut,z+depth+dz),(x1,z+depth-cut),(x1,z-depth),
                     (x0,z-depth),(x0,z+depth-cut)])
        corners = []
        midpoint = contour.mean(axis=0)
        for lift, bevel in [(-.118,0.),(-.016,0.),(0.,.015)]:
            ring = []
            for a,b in contour:
                ring.append(V([a-(a-midpoint[0])*bevel, y+lift+u(-.004,.004), b-(b-z)*bevel]))
            corners.append(ring)
        def lit(p):
            # Adjacent slabs share the same pools of light.
            return haze(p,tint*(.89+.16*cos(p[0]*2.64+p[2])+.14*sin(p[2]*2.32-p[0]*1.34)))
        for j in range(6):
            for k in [0,1]:
                q0,q1 = corners[k], corners[k+1]
                pts = [q0[j-1],q0[j],q1[j],q1[j-1]]
                face("Moss",pts,[lit(p)*(.72 if k==0 else 1.17) for p in pts],
                     [(p[0]*.69, .76-p[1]*.67) for p in pts])
            pts = [V([midpoint[0],y,midpoint[1]]),corners[2][j-1],corners[2][j]]
            face("Stone",pts,[lit(p)*1.23 for p in pts],[(p[0]*.48,p[2]*.64) for p in pts])
    for i in range(14):
        z = -6.54-i*.615
        width = 1.97+.1*cos(.29*i)
        cuts = [-width,-1+u(-.29,.41),u(-.36,.28),1+u(-.32,.34),width]
        for a,b in zip(cuts,cuts[1:]):
            slab(x+a,x+b-.009,.045+i*.054,z,.611,V([132,143,141])*u(.91,1.06))
        for sign in (-1,1):
            box((x+(width+.102)*sign,i*.054,z),(.235,.239,.622),[119,137,107],"Moss")
            bush(V([x+width*sign,i*.054+.124,z]),.46,.245,[104,127,88],3)
    for i in range(5):
        for j in range(3):
            offset = .14*cos(i*1.28)
            slab(x+1.08*(j-1.5)+offset, x+1.08*(j-.513)+offset, .008,
                 -3.83-i*.534,.521,V([131,146,133])*u(.79,1.04))


def inner_shrine():
    """A second courtyard and tiled roof seen through the torii."""
    mist = V([193,208,189])
    def fog(color):
        return V(color)*.369 + mist*.631
    def panel(x,y,z,w,h,color):
        c = fog(color)
        face("Solid",[(x-w,y,z),(x+w,y,z),(x+w,y+h,z),(x-w,y+h,z)],
             [c*.97,c*.97,c,c])
        for edge in (x-w,x+w):
            face("Solid",[(edge,y,z),(edge,y,z-.25),(edge,y+h,z-.25),(edge,y+h,z)],c*.95)
    # Continue the stone approach beyond the first landing.
    for i in range(14):
        z = -19.26-i*.793
        w = .79
        h = .728-i*.031
        face("Solid",[(-w,h,z),(w,h,z),(w,h-.028,z-.778),(-w,h-.028,z-.778)],
             fog([95,117,102])*(.96+.057*cos(i*2.11)))
        face("Solid",[(-3,h-.023,z),(3,h-.023,z),(3,h-.053,z-.797),(-3,h-.053,z-.797)],
             fog([61,83,63])*.89)
    start = len(verts["Solid"])
    x, y, z = .18, .09, -30.
    panel(x,y,z,2.56,1.54,[79,68,58])
    panel(x,y,z+.17,2.68,.23,[118,119,97])
    panel(x,y+.19,z+.06,1.86,.96,[40,54,52])
    for j in [-2.15,-1.47,-.55,.55,1.47,2.15]:
        panel(x+j,y,z+.16,.078,1.52,[154,55,31])
    for j in [-1,1]:
        panel(x+j*.99,y+.41,z+.14,.29,.61,[171,138,96])
        for dx in [-.15,0,.15]:
            panel(x+j*.99+dx,y+.41,z+.18,.025,.61,[77,59,47])
    for h,c in [(1.14,[165,89,45]),(1.31,[54,61,56]),(1.4,[103,50,25])]:
        panel(x,y+h,z+.24,2.45,.103,c)
    # Sweep out a concave hip roof with raised corners, two fascia bands and a ridge.
    for side in (-1,1):
        for k in range(7):
            for j in range(24):
                def roof(u,t):
                    w = 1.51 + 1.7*t
                    h = 1.53+.818*(1-t)**2+.19*t*u**6
                    return V([x+w*u,y+h,z-1.12+side*t*2.55])
                a,b = j/12-1,(j+1)/12-1
                p,q = k/7,(k+1)/7
                tone = V([52,79,87])*(1.21-.33*q+.085*sin(j*4))
                face("Solid", [roof(a,p),roof(b,p),roof(b,q),roof(a,q)],fog(tone))
                if k == 6:
                    for height,tint in [(.061,[35,42,43]),(.108,[109,58,33])]:
                        offset = V([0,-height,0])
                        face("Solid",[roof(a,1),roof(b,1),roof(b,1)+offset,roof(a,1)+offset],fog(tint))
    panel(x,y+2.32,z-1.02,1.76,.108,[53,64,57])
    for i in range(start,len(verts["Solid"])):
        px,py,pz,*other = verts["Solid"][i]
        verts["Solid"][i] = (.83*px,.827*py,pz,*other)
    strand = rng.getstate()
    first = len(verts["DistantFoliage"])
    for sign in [-1,1]:
        for i in range(12):
            bush(V([sign*u(1.73,2.84),u(.51,.81),u(-27,-21)]),u(.65,1.15),u(.62,1.41),
                 [116,154,129],4)
    plants = verts["DistantFoliage"]
    for i in range(first,len(plants)):
        px,py,pz,tu,tv,r,g,b = plants[i]
        plants[i] = (px,py,pz,tu,tv,r*.71,g*.78,b*.7)
    rng.setstate(strand)


def grove():
    ground()
    inner_shrine()
    torii(.23,.728,-17.3)
    box((.23,.675,-16.91),(6.2,.1,4.84),[107,125,126])
    steps(.23)
    for x, z in [(-2.06,-11.63),(2.53,-11.63)]:
        box((x,.394,z),(.68,.39,.61),[147,158,131],"Moss")
        lantern(x,.581,z,.847)
    for x, z, s in [(-3.42,-2.95,1.01),(3.91,-2.98,1.08)]:
        lantern(x,0,z,s)
    # Layered ridges close off the distant horizon without a panorama.
    for layer in range(3):
        z = -36-layer*9
        for i in range(-26, 26):
            x = i*2.5
            def summit(a):
                return 3+layer*2 + 1.61*sin(a*.33+layer) + .58*sin(a*1.51) + .37*cos(a*.68)
            low = V([143, 170, 162]) + V([21, 13, 15])*layer
            high = low + [16, 11, 14]
            face("Solid", [(x,-.15,z+4), (x+2.5,-.15,z+4),
                           (x+2.5,summit(x+2.5),z), (x,summit(x),z)], [low, low, high, high])
    # Distant forest disappears into sunlit mist. A narrow gap leads to the gate.
    for layer in range(5):
        for i in range(-10, 11):
            z, x = -11-layer*5.1+u(-1.5, 1.5), (i+u(-.37, .37))*(1.7+layer*.36)
            if abs(x-.2) < 3.9 and layer < 2:
                continue
            if layer > 1 and abs(x-.23)<3.7:
                x += 5 if x>.8 else -5
            tree(x, z, u(.16, .48), u(14, 21), u(-.38, .38), u(.72, 1.21))
            bush(V([x, .36, z]), u(2.86,4.44), u(1.43,3.47), [62, 107, 66], 3)
    # Slender cedars through the gateway.
    for i in range(-8,9):
        x = i*.91+u(-.69,.93)
        z = -24.4+u(-3,3)
        if abs(x)<3.24:
            x += 3.16 if x>0 else -3.16
        branch(V([x,0.,z]), V([x+u(-3.1,2.6),17.,z]), u(.09,.34), .08,
               [62,104,93],8, "Solid")
        bush(V([x,.94,z]),1.22,1.72,[106,135,119],4)
    for x, z, r, h, lean in [
        (-10.1, -5.1, .59, 14, -.18), (-7.2, -8.3, .48, 11, .22),
        (-5.05, -3.87, .631, 12.2, .33), (-3.42, -6.3, .28, 12, -.49),
        (4.21, -7.2, .33, 11, .25), (5.41, -4.43, .642, 11, -.27),
        (8.1, -6.5, .41, 14, -.29), (10.18, -4.3, .95, 12, .12),
    ]:
        cedar(x, z, r, h, lean)
    # Branch masses around the receding forest, lit from behind.
    strand = rng.getstate()
    for side in [-1,1]:
        for j in range(26):
            z = u(-21,-9)
            x = .24+side*u(4.25,8.21)
            bush(V([x,u(2.3,6.4),z]),u(1.7,3.9),u(1.5,2.4),[111,146,114],4)
    for i in range(44):
        z = u(-27,-21)
        x = u(-7,7)
        bush(V([x,u(4.4,7.8),z]),u(2.8,5.2),u(1.9,4.5),[95,138,107],4)
        if abs(x)<2.68:
            x += 2.64 if x>0 else -2.64
        bush(V([x,u(.46,1.31),z]),u(1.,2.18),u(.79,1.76),[97,135,92],3)
    rng.setstate(strand)
    # Additional soft silhouettes beyond the stairs.
    for side in (-1,1):
        for i in range(5):
            p = V([side*(2.36+i*.61),1.38,-22.-i*.42])
            branch(p-[0,1.4,0],p+[side*.75,9.4,0],.17+i*.04,.072,
                   [87,126,107],7,"Solid")
    # Mossy forest bank hugs the steps and screens the far horizon.
    for side in [-1,1]:
        for j in range(13):
            z = -6.5-j*.93
            x = .23+side*(3.61+.22*cos(j*1.343))
            bank = V([x,.052*j,z])
            rock(bank-[0,.44,0],1.44+.26*cos(j*3.1),.82)
            bush(bank+[0,.64,0],1.51,1.27,[103,134,93],5)
            fern(x-side*.41,bank[1]+.4,z,.82)
            bush(bank+[side*1.04,.74,0],2.39,2.64,[95,136,99],6)
    for _ in range(104):
        x, z = u(-9, 10), u(-10, -3.8)
        if abs(x-.23) > 3.03:
            bush(V([x, .51, z]), u(.8, 2.8), u(.64, 1.76), [72, 129, 73], 4)
    for x, z, s in [(-4.74, -3.1, .71), (-2.79, -3.96, .64), (-1.7, -4, .36),
                     (3.14, -4.09, .74), (5.42, -3.1, .78), (7.55, -3.5, .64),
                     (-7.44, -3.52, .95), (-6.65, -5.16, 1.53), (7.7, -7.81, 1.67)]:
        rock((x, -.1, z), s, u(.7, 1.17))
        rock((x+.7, -.04, z+.4), s*.48, u(.7, 1.17))
    for _ in range(142):
        x, z = u(-11, 11), u(-4, -2.47)
        if abs(x-.23) < 1.57:
            continue
        h = u(.26, .68)
        bush(V([x, h*.4, z]), u(.49, .98), h, V([122, 158, 92])*u(.58, 1.03), 3)
    for _ in range(180):
        x,z = u(-9,9),u(-5.1,-2.46)
        if abs(x-.23) > 1.57:
            fern(x,0,z,u(.41,.817))
    for _ in range(626):
        x, z = u(-10, 10), u(-3.8, -2.17)
        if abs(x-.23) < 1.45:
            continue
        p = V([x, .003, z])
        h = u(.074, .31)
        tone = V([113, 149, 87])*u(.55, 1.14)
        for _ in range(4):
            d = V([u(-.12, .12), h*u(.42, 1.23), u(-.04, .04)])
            t = V([.0067, 0, 0])
            face("Solid", [p-t, p+t, p+d], [tone*.27, tone*.34, tone*1.29])
        if rng.random() < .2:
            q = p + d
            face("Solid", [q-t, q-[0, .02, 0], q+t, q+[0, .02, 0]], [247, 198, 95])


def sunlight(v, material):
    """Bake directional canopy light, distance tint, and local lantern bounce."""
    x,y,z = v[:,:3].T
    c = v[:,5:8]
    t = x+.58*y+.16*z
    angle = .5+.29*np.sin(t*2.6)+.21*np.cos(t*4.78+.31*z)
    light = np.clip(2.5*(angle-.56),0,1)
    if material not in ("Vermilion", "Solid", "Pavers"):
        dark = np.clip(1.-(-z-5)/16,0,1)
        field = (light*.36-.14)*dark
        c += c*field[:,None]*[1.01,.91,.48]
        c *= [1.00,.983,1.057]
        c += np.array([5,11,16])*np.clip(((-z)-2.61)/4.7,0.,1.)[:,None]
    if material not in ("Solid","Vermilion"):
        # Light escapes from the central canopy break and scatters in the far mist.
        scatter = np.exp(-((x+.42*y-1.5)**2/11.2 + (z+23.)**2/46.))
        c += np.array([29,24,14])*scatter[:,None]
        for px,py,pz in [(-3.42,1.087,-2.95),(3.91,1.17,-2.98),(-2.06,1.49,-11.63),(2.53,1.49,-11.63)]:
            falloff = .074/((x-px)**2+(y-py)**2+(z-pz)**2+.055)
            c += np.array([103,51,8])*falloff[:,None]
    if material in ("Fern","Foliage","Cedar"):
        c += np.array([8,14,21])*np.clip((y-.4)/4.,0,1)[:,None]
    if material in ("Foliage","DistantFoliage","Cedar","Fern"):
        d = np.clip((-z-6)/12.,0,1)
        c += np.array([-9,-4,16])*d[:,None]
    if material == "DistantFoliage":
        c *= [.962,.986,.943]
    if material == "Solid":
        glow = np.clip((-z-19.)/6.,0,1)*np.exp(-((x+.42*y-1.5)**2/14.))*np.clip((z+30.)/3.,0,1)
        c += np.array([32,22,11])*glow[:,None]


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
        doc["bufferViews"][acc["bufferView"]]["target"] = 34963 if kind == "SCALAR" else 34962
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
        sunlight(v,name)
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
