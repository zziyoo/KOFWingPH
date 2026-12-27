"""Build a private, role-specific peer for the two existing hidden issuer images.

Only values derived from the two authorized archives go into the image. Input
tapes and observer results have no role in lowering, linking or execution.
"""
import argparse
from collections import Counter
from decimal import Decimal
from hashlib import sha256
import json
from pathlib import Path
import re
import zipfile

from mugen_importer.combat import archive_inputs
from mugen_importer.root_throw import require
from mugen_importer.root_throw_normal import compile_throw
from mugen_importer.root_throw_real import compile_real, _action, _one, _ticks, _unique, FALL_Y
from mugen_importer.root_throw_site import ARCHIVE
from mugen_importer.source_ir import build_ir, selected_state
from mugen_importer.state200 import collision_boxes
from mugen_importer.sff import read_sff

RUGAL = "1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390"
DEFINITION = "622dee4e4c5165aaf749e6467b173453bde57636f2b3169e1a082a55f3aad8eb"
PACKS = {
    ARCHIVE: "zero", RUGAL: "rugal",
    "299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698": "terry",
    "f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2": "krizalid",
    "f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb": "kyo",
}
NT = "16af1097dc69f81de44a98f2d54f1fcbab113c5bdbcc92b502dd5933321f492d"
ST = "71f42b8f73b2fb64f542b816ae0b2f75dae926597bdc69bfc8794b65106f605e"
OWN = (5100, 5101, 5110, 5120, 5150)
ROOT = Path(__file__).resolve().parents[2]


def encode(image):
    return (json.dumps(image, indent=2) + "\n").encode()


def fingerprint(path):
    return sha256(path.read_bytes()).hexdigest()


def inputs(folder):
    files = {fingerprint(p): p for p in folder.glob("*.zip")}
    require(set(files) == set(PACKS) and len(list(folder.glob("*.zip"))) == len(PACKS),
            "expected the five authorized inputs")
    return {PACKS[d]: files[d] for d in PACKS}


def borrowed(issuer):
    sources, air, absent, meta = archive_inputs(issuer)
    require(not absent and meta["zipSha256"] == ARCHIVE, "unknown issuer")
    ir = build_ir(sources, air)
    return [[(f["group"], f["image"]) for f in _action(ir, n)["frames"]]
            for n in (820, 822, 1503, 1504)]


def compatible(path, actions):
    # ChangeAnim2 changes the animation library, not the sprite source.
    # Inspect keys only. No images are emitted or substituted.
    with zipfile.ZipFile(path) as z:
        name = _one(n for n in z.namelist() if n.lower().endswith(".sff"))
        keys = Counter((s.group, s.image) for s in read_sff(z.read(name)))
    require(all(keys[k] == 1 for frames in actions for k in frames),
            "missing or ambiguous receiver sprite")
    return list(map(len, actions))


def inventory(folder):
    result = []
    files = inputs(folder)
    actions = borrowed(files["zero"])
    for key, path in sorted(files.items()):
        sources, air, absent, meta = archive_inputs(path)
        ir = build_ir(sources, air)
        numbers = [s["number"] for s in ir["states"]]
        own = [n for n in OWN if numbers.count(n) == 1]
        same = [n for n in (820, 822, 1502, 1406) if n in numbers]
        result.append(dict(key=key, archive=meta["zipSha256"], definition=meta["definitionSha256"],
                           own=own, borrowedNumbersInOwnBank=same, verifiedReceiverFrames=compatible(path, actions),
                           missing=sorted({m["field"] for m in absent}), selectedPeer=key == "rugal"))
    return result


def verify_fields(state, index, kind, *conditions, **expected):
    row = state["controllers"][index]
    entries = row["entries"]
    compact = lambda text: re.sub(r"\s+", "", text).lower()
    actual = [compact(k + "=" + v) for k, v in entries if k.startswith("trigger")]
    values = _unique([(k, compact(v)) for k, v in entries if not k.startswith("trigger") and k != "type"])
    require(row["type"] == kind and actual == list(conditions) and
            all(values.get(k) == v for k, v in expected.items()) and "redirectid" not in values,
            f"unverified controller {state['number']}/{index}")
    return values


def recorder(role, origins):
    def fields(state, index, kind, *conditions, **expected):
        values = verify_fields(state, index, kind, *conditions, **expected)
        if origins is not None:
            origins.append(dict(role=role, state=state["number"], ordinal=index,
                                line=state["controllers"][index]["line"], kind=kind))
        return values
    return fields


def lower_target(ir, meta, *, origins=None):
    fields = recorder("peer", origins)
    require(meta["zipSha256"] == RUGAL and meta["definitionSha256"] == DEFINITION and
            "localcoord" not in ir["sourceInfo"], "unexpected peer or scale")

    def body(n, count=None, role="stcommon"):
        s = selected_state(ir, n)
        require(s["file"] == meta["dependencies"][role] and
                (count is None or len(s["controllers"]) == count), "wrong library or controller count")
        return s

    def values(title):
        return _unique(_one(s for s in ir["otherSections"] if s["title"] == title)["entries"])

    data, size = values("data"), values("size")
    require(size["xscale"] == size["yscale"] == "1", "unsupported local scale")
    global_state = body(-2, role="st1")
    fields(global_state, 197, "varset", "trigger1=roundstate!=2", **{"var(30)": "0"})
    fields(global_state, 198, "varset", "triggerall=!var(30)", "trigger1=ctrl",
           persistent="0", **{"var(30)": "gametime"})
    palette = fields(global_state, 10, "nothitby", "trigger1=palno=12", value=",at", ignorehitpause="1")
    fields(global_state, 12, "defencemulset", "trigger1=palno=12", "trigger1=var(53)", value="0.5")
    idle = body(0, 6)
    fields(idle, 0, "nothitby", "trigger1=!var(30)", value="sca", time="1")
    fields(idle, 2, "changeanim", "trigger1=anim!=0&&anim!=5", "trigger2=anim=5&&animtime=0", value="0")
    floor, bounce, down, rise, ko = (body(n, count) for n, count in zip(OWN, (15, 6, 17, 8, 7)))
    require(all(dict(s["entries"])["physics"].upper() == "N" for s in (floor, bounce, down, rise, ko)),
            "unsupported recovery physics")
    # Validate the guards as well as the action numbers. In particular
    # 5150 does not select another 5110 if impact has already switched AIR.
    fields(floor, 3, "changeanim", "triggerall=time=0", "trigger1=(anim!=[5051,5059])&&(anim!=[5061,5069])",
           "trigger2=!selfanimexist(5100+(anim%10))", value="5100")
    fields(bounce, 0, "changeanim", "triggerall=time=0", "trigger1=anim!=[5101,5109]",
           "trigger2=!selfanimexist(5160+(anim%10))", value="5160")
    fields(down, 2, "changeanim", "triggerall=time=0", "triggerall=anim!=[5110,5119]",
           "trigger1=anim!=[5161,5169]", "trigger2=!selfanimexist(5170+(anim%10))", value="5170")
    fields(down, 11, "changeanim", "triggerall=anim!=[5111,5119]", "trigger1=animtime=0",
           "trigger2=sysvar(0)", persistent="0", value="5110")
    fields(rise, 0, "changeanim", "triggerall=time=0", "trigger1=anim!=[5111,5119]",
           "trigger2=!selfanimexist(5120+(anim%10))", value="5120")
    fields(ko, 3, "changeanim", "trigger1=time=0", "trigger1=anim!=[5140,5159]",
           "trigger1=anim!=[5110,5119]", value="5110")
    fields(floor, 5, "posset", "trigger1=time=0", y="0")
    fields(floor, 6, "velset", "trigger1=time=0", y="0")
    slide = fields(floor, 7, "velmul", "trigger1=time=0")["x"]
    fields(floor, 8, "changestate", "trigger1=time=0", "trigger1=gethitvar(fall.yvel)=0", value="5110")
    fields(floor, 12, "posfreeze", "trigger1=1")
    fields(floor, 13, "changestate", "trigger1=animtime=0", value="5101")
    fields(bounce, 2, "hitfallvel", "trigger1=time=0")
    y = int(fields(bounce, 3, "posset", "trigger1=time=0")["y"])
    g = Decimal(fields(bounce, 4, "veladd", "trigger1=1")["y"])
    fields(bounce, 5, "changestate", "trigger1=vely>0", "trigger1=posy>=12", value="5110")
    fields(down, 5, "posset", "trigger1=time=0", y="0")
    fields(down, 9, "velset", "trigger1=time=0", y="0")
    fields(down, 12, "changestate", "triggerall=!alive", "trigger1=animtime=0", "trigger2=sysvar(0)",
           "trigger3=anim=[5110,5119]", value="5150")
    friction = fields(down, 14, "velmul", "trigger1=1")["x"]
    fields(rise, 2, "velset", "trigger1=time=0", x="0")
    refresh = fields(rise, 3, "nothitby", "trigger1=1", value="sca")
    throws = fields(rise, 5, "nothitby", "trigger1=animtime=0", value=",nt,st,ht")
    all_hits = fields(rise, 6, "nothitby", "trigger1=animtime=0", value2="sca")
    fields(rise, 7, "changestate", "trigger1=animtime=0", value="0", ctrl="1")
    fields(ko, 6, "nothitby", "trigger1=1", value="sca", time="1")

    def own_action(n):
        action = _one(a for a in ir["actions"] if a["action"] == n)
        require((action["loop_start"] is None or n == 0 and action["loop_start"] == 0) and
                all(not f["flip"] for f in action["frames"]), "unsupported peer AIR")
        return action

    def anim(s, ix):
        row = s["controllers"][ix]
        require(row["type"] == "changeanim", "wrong AIR owner")
        return int(dict(row["entries"])["value"])

    # The receiver has no 5140 and neither borrowed branch enters a
    # numbered 510x alternate. A 5150 StateDef does not imply AIR 5150.
    require(not any(a["action"] in (5102, 5140) for a in ir["actions"]), "unknown recovery alternate")
    actions = dict(Idle=anim(idle, 2), Landing=anim(floor, 3), Bounce=anim(bounce, 0),
                   Impact=anim(down, 2), Down=anim(down, 11), Rise=anim(rise, 0),
                   Knockout=anim(ko, 3), CrouchStart=10, Crouch=11, CrouchEnd=12,
                   JumpStart=40, Jump=41, FallStart=5052, Fall=5050)
    air = {name: dict(Number=n, Ticks=_ticks(own_action(n))) for name, n in actions.items()}
    duration = lambda key: sum(air[key]["Ticks"])
    # HitFallVel runs before VelAdd. The first integration is suppressed
    # by the last 5100 PosFreeze, including the entry into 5101.
    first = Decimal(str(FALL_Y)) + g
    pos, speed = Decimal(y), first
    for count in range(1, 120):
        if speed > 0 and pos >= 12:
            break
        speed += g
        pos += speed
    else:
        raise ValueError("no verified landing")
    recovery = dict(FloorTicks=duration("Landing"), Bounce=bounce["number"], BounceTicks=count,
                    BounceY=y, BounceSpeed=float(first), BounceGravity=float(g), BounceEnd=12,
                    Knockdown=down["number"], SlideScale=float(slide), Friction=float(friction),
                    DownTicks=int(data["liedown.time"]), DeadTicks=duration("Impact"), Rise=rise["number"],
                    RiseTicks=duration("Rise"), Knockout=ko["number"])

    def invariant(n):
        boxes = collision_boxes(own_action(n), 2)
        require(boxes and boxes[0] and all(x == boxes[0] for x in boxes), "nonuniform peer pose")
        return boxes[0]

    crouch_start, crouch, crouch_end = (body(n) for n in (10, 11, 12))
    fields(crouch_start, 0, "changestate", "triggerall=var(59)", "trigger1=time=0", value="0")
    fields(crouch_start, 2, "changestate", "trigger1=animtime=0", value="11")
    fields(crouch_end, 0, "changestate", "trigger1=animtime=0", value="0")
    for pose in (crouch_start, crouch, crouch_end):
        require(int(dict(pose["entries"])["anim"]) == pose["number"], "unresolved crouching AIR")
    walk = body(20, 5)
    fields(walk, 1, "velset", 'trigger1=command="holdfwd"', x="const(velocity.walk.fwd.x)")
    fields(walk, 2, "velset", 'trigger1=command="holdback"', x="const(velocity.walk.back.x)")
    fields(walk, 3, "changeanim", "triggerall=velx>0", "trigger1=anim!=20&&anim!=5",
           "trigger2=anim=5&&animtime=0", value="20")
    fields(walk, 4, "changeanim", "triggerall=velx<0", "trigger1=anim!=21&&anim!=5",
           "trigger2=anim=5&&animtime=0", value="21")
    action = _one(a for a in ir["actions"] if a["action"] == 20)
    require(action["loop_start"] == 0 and all(not f["flip"] for f in action["frames"]), "wrong walk AIR")
    air["Walk"] = dict(Number=20, Ticks=_ticks(action))
    back = _one(a for a in ir["actions"] if a["action"] == 21)
    require(back["loop_start"] == 0 and all(not f["flip"] for f in back["frames"]), "wrong backward AIR")
    air["Back"] = dict(Number=21, Ticks=_ticks(back))
    jump_start, jump = body(40), body(50)
    fields(jump_start, 9, "velset", "trigger1=animtime=0", y="const(velocity.jump.y)*ifelse(var(4),0.75,1)")
    fields(jump_start, 10, "changestate", "trigger1=animtime=0", value="50", ctrl="1")
    fields(jump, 5, "changeanim", "trigger1=time=0", "trigger1=!var(4)",
           value="ifelse((velx)=0,41,ifelse((velx)>0,42,43))")
    fields(jump, 7, "changestate", "trigger1=posy>=0&&vely>0", value="52")
    land = body(52, 5)
    fields(land, 1, "posset", "trigger1=time=0", y="0")
    fields(land, 2, "ctrlset", "trigger1=prevstateno!=1350", "trigger1=time=1", value="1")
    fields(land, 4, "changestate", "trigger1=animtime=0", value="0", ctrl="1")
    land_air = int(dict(land["entries"])["anim"])
    air["JumpLand"] = dict(Number=land_air, Ticks=_ticks(own_action(land_air)))
    require(dict(jump["entries"])["physics"].lower() == "a", "unverified air physics")
    x, vy = map(float, values("velocity")["jump.neu"].split(","))
    require(x == 0, "moving jump")
    return dict(Archive=RUGAL, Definition=DEFINITION, Life=int(data["life"]), Defense=int(data["defence"]),
                Front=int(size["ground.front"]), Back=int(size["ground.back"]), Air=air, Recovery=recovery,
                Back256=-grid(values("velocity")["walk.back"]), PaletteThrowTicks=int(palette["time"]),
                AirFront=int(size["air.front"]), Walk256=grid(values("velocity")["walk.fwd"]),
                Refresh=int(refresh["time"]), ThrowTicks=int(throws["time"]), AllTicks=int(all_hits["time"]),
                Standing=invariant(0), Crouching=invariant(11), JumpY=vy,
                Gravity=float(values("movement")["yaccel"]), Airborne=collision_boxes(own_action(41), 2))


def grid(value):
    n = Decimal(value) * 256
    require(int(n) == n, "unverified speed grid")
    return int(n)


def approach(issuer, normal, *, origins=None):
    fields = recorder("issuer", origins)
    src, air, missing, meta = archive_inputs(issuer)
    require(not missing and meta["zipSha256"] == ARCHIVE, "unverified movement owner")
    with zipfile.ZipFile(issuer) as z:
        versions = [s.strip().lower() for s in z.read(meta["definition"]).splitlines()
                    if s.strip().lower().startswith(b"mugenversion")]
    # The pinned engine maps this empty old-version declaration to 0.5.
    # P2BodyDist truncates toward zero *before* the CMD and HitDef checks.
    require(versions == [b"mugenversion"], "different body-distance rules")
    ir = build_ir(src, air)
    cmd, run, stop = (selected_state(ir, n) for n in (-1, 100, 101))
    require(all(s["file"] == meta["dependencies"]["stcommon"] for s in (run, stop)),
            "wrong run library")
    counter = selected_state(ir, -2)
    slot = ("trigger1=p2stateno=5120", "trigger1=enemynear(var(58)),animtime=-1")
    fields(counter, 70, "nothitby", *slot, value="sca", time="4")
    throw_slot = fields(counter, 71, "nothitby", *slot, value=",at")
    fields(cmd, 8, "changestate", 'triggerall=command="ff"', "triggerall=roundstate=2",
           "triggerall=statetype=s", "triggerall=!var(59)", "trigger1=ctrl", value="100")
    fields(run, 1, "velset", "trigger1=animelem=2,>=0", x="const(velocity.run.fwd.x)")
    fields(run, 4, "changestate", "triggerall=!var(59)", "triggerall=time>12",
           'trigger1=command!="holdfwd"', value="101")
    fields(stop, 0, "ctrlset", "triggerall=!win", "trigger1=animtime=-1", value="1")
    fields(stop, 1, "changestate", "trigger1=animtime=0", value="0", ctrl="1")
    fwd = _one(dict(c["entries"]) for c in ir["commands"] if dict(c["entries"])["name"] == '"FF"')
    require(fwd["command"].replace(" ", "") == "F,F" and fwd["time"] == "10", "unverified double tap")
    velocity = _unique(_one(s for s in ir["otherSections"] if s["title"] == "velocity")["entries"])
    run_air = _one(a for a in ir["actions"] if a["action"] == 100)
    require(run_air["loop_start"] == 1 and _ticks(run_air) == [3, 2, 2, 2], "wrong run timing")
    fields(selected_state(ir, 800), 3, "changestate", "triggerall=!var(59)", "trigger1=animtime=0",
           value="ifelse(var(2)=1,235,215)")
    fields(cmd, 23, "changestate", 'triggerall=command="y"&&command!="holddown"', "triggerall=roundstate=2",
           "triggerall=statetype!=a", "triggerall=p2bodydistx>=18", "triggerall=!var(59)",
           "trigger1=ctrl||(stateno=[100,101])", value="210")

    def strike(n):
        state = selected_state(ir, n)
        require(state["file"] == meta["dependencies"]["st"] and
                int(dict(state["entries"])["anim"]) == n, "unresolved strike")
        fields(state, 0, "velset", "trigger1=!(prevstateno=[200,700))", "trigger1=time=0", x="0")
        fields(state, 1, "velset", "trigger1=time=0", y="0")
        fields(state, 7, "ctrlset", "triggerall=!win", "trigger1=animtime=-1", value="1")
        fields(state, 8, "changestate", "trigger1=animtime=0", value="0", ctrl="1")
        h = fields(state, 6, "hitdef", "trigger1=!var(9)", "trigger1=time=0",
                   attr="s,na", hitflag="maf", id=str(n))
        require(not any(k in h for k in ("p1stateno", "p2stateno", "p2getp1state")),
                "unverified strike state transfer")
        amount = re.fullmatch(r"ceil\(\((\d+)\+var\(5\)\)\*fvar\(1\)\*(\d+)/(\d+)\)", h["damage"])
        require(amount and normal["Payment"]["Bonus"] == 0 and normal["Payment"]["Scale"] == 1,
                "unproved neutral strike")
        base, mul, div = map(int, amount.groups())
        p1, p2 = map(int, h["pausetime"].split(","))
        action = _action(ir, n)
        return dict(State=n, Damage=(base*mul + div-1)//div, StopP1=p1, StopP2=p2,
                    Ticks=_ticks(action), Attack=collision_boxes(action, 1))

    return dict(Run256=grid(velocity["run.fwd"].split(",")[0]), RunLead=_ticks(run_air)[0],
                Run=_ticks(run_air), Brake=_ticks(_action(ir, 101)), CounterThrowTicks=int(throw_slot["time"]),
                BrakeTicks=sum(_ticks(_action(ir, 101))), Fallback=strike(215), Far=strike(210))


def link(issuer, receiver, *, hidden=False, origins=None):
    require(hidden is True and fingerprint(issuer) == ARCHIVE and fingerprint(receiver) == RUGAL,
            "requires the hidden, ordered source pair")
    sources, air, absent, meta = archive_inputs(receiver)
    require(not absent, "missing receiver dependency")
    compatible(receiver, borrowed(issuer))
    checked = []
    target = lower_target(build_ir(sources, air), meta, origins=checked)
    normal = compile_throw(issuer, hidden=True, root_throw_800=True)
    special = compile_real(issuer, hidden=True, root_throw_1500=True)
    require(sha256(encode(normal)).hexdigest() == NT and sha256(encode(special)).hexdigest() == ST,
            "issuer proof changed")
    require(normal["Landing"] == special["Route"]["Own"] == 5100 and
            normal["Hit"]["Receiver"] == 820 and special["Route"]["Borrowed"] == 1502,
            "incompatible source ownership")

    def reach(hit, key):
        attack = hit["Attack"]
        return max(attack[2] + b[2] for b in target[key] if max(attack[1], b[1]) <= min(attack[3], b[3]))

    command = normal["Hit"]["Distance"] + normal["Motion"]["Front"] + target["Front"]
    movement = approach(issuer, normal, origins=checked)
    if origins is not None:
        key = lambda op: (op["role"], op["state"], op["ordinal"])
        require(not origins and len(checked) == len(set(map(key, checked))), "ambiguous origin accounting")
        origins.extend(sorted(checked, key=key))
    return dict(Format=1, Hidden=True, IssuerArchive=ARCHIVE, Normal=NT, Special=ST, Target=target,
                CommandLimit=command, CommandExclusive256=(command + 1)*256, **movement,
                StandingNT=reach(normal["Hit"], "Standing"),
                StandingST=reach(special["Entry"], "Standing"), CrouchST=reach(special["Entry"], "Crouching"))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("matrix", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--hidden", action="store_true", required=True)
    args = parser.parse_args()
    folder, dest = args.matrix.resolve(), args.output.resolve()
    require(folder.drive.upper() == dest.drive.upper() == "D:" and not dest.is_relative_to(ROOT),
            "private D inputs and output required")
    files = inputs(folder)
    program = link(files["zero"], files["rugal"], hidden=args.hidden)
    with dest.open("xb") as writer:
        writer.write(encode(program))
    print(fingerprint(dest))
