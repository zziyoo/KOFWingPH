"""Check the D12 operand slice against local ZIPs, the D11 engine and both native jab prefixes.

The two native paths are assertions only. No captured roll, health, position,
meter, gate result or missed controller is an input to the runtime.
"""
import argparse
import gzip
from hashlib import sha256
import json
from pathlib import Path
import re
import struct

import command_shot_source as shot
from native import PIN, ROOT
from reversal_source import ACTOR, COUNTER, ALWAYS, NORMAL, parsed, require, rows, tree, unique

DOC = ROOT / "docs/r19-root-command-impact"
FALLBACK = "d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0"


def data(ir, section, name):
    area, = [s for s in ir["otherSections"] if s["title"] == section]
    value, = [v for k, v in area["entries"] if k == name]
    return value


def check_meter(ir):
    seq = rows(ir, -2)
    income, cap, clamp, mode, refund = [seq[i-1] for i in (12, 148, 149, 150, 185)]
    single, first = ("=", "numpartner", 0), ("=", "roundsexisted", 0)
    not_turns = ("!", ("=", "teammode", "turns"))
    require(income["type"] == "poweradd" and income["semantics"] == NORMAL and
            tree(income["condition"]) == ("&&", ("&&", ("=", "palno", 12), ("=", "roundstate", 2)),
                                          ("=", ("%", "gametime", 2), 1)) and
            parsed(income, "value") == 2, "unproved passive gain or hitpause policy")
    require(cap["type"] == "varset" and all(c["semantics"] == ALWAYS for c in (cap, clamp, mode)) and
            tree(cap["condition"]) == ("&&", not_turns, ("&&", ("&&", single, ("=[]", "roundstate", 1, 2)), first)) and
            parsed(cap, "var(57)") == 3000 and clamp["type"] == mode["type"] == "powerset" and
            tree(clamp["condition"]) == ("&&", not_turns, ("&&", single, (">", "power", ("var", 57)))) and
            parsed(clamp, "value") == ("var", 57) and tree(mode["condition"]) ==
            ("&&", ("&&", single, ("var", 52)), (">", "power", ("var", 56))) and
            parsed(mode, "value") == ("var", 56), "unsupported meter cap")
    # #185 concerns other projectile IDs. A 1100 hit must not credit this extra 100.
    a, b, c = [("=", ("projcontacttime", n), 1) for n in (1501, 1502, 1503)]
    require(refund["type"] == "poweradd" and refund["semantics"] == NORMAL and
            tree(refund["condition"]) == ("&&", ("!", ("var", 52)), ("||", ("||", a, b), c)) and
            parsed(refund, "value") == 100, "unaccounted projectile refund")
    require([(i, c["type"]) for i, c in enumerate(seq, 1)
             if c["type"] in ("powerset", "poweradd", "targetpoweradd", "lifeadd", "lifeset", "targetlifeadd")] ==
            [(12, "poweradd"), (14, "lifeadd"), (15, "powerset"), (16, "lifeadd"),
             (149, "powerset"), (150, "powerset"), (172, "targetlifeadd"), (185, "poweradd")],
            "new root meter or life writer")
    require(tree(seq[159]["condition"]) == ("var", 52) and
            tree(seq[160]["condition"]) == ("||", (">", ("var", 52), 780), ("=", "roundstate", 4)) and
            all(seq[i-1]["semantics"] == ALWAYS for i in (160, 161, 163, 164)) and
            parsed(seq[3], "fvar(35)") == 100 and tree(seq[3]["condition"]) == 1 and
            parsed(seq[38], "fvar(20)") == 1 and tree(seq[38]["condition"]) == ("!", "numtarget") and
            seq[38]["semantics"] == ALWAYS, "unsupported mode or jab scale")
    return dict(powerCap=int(parsed(cap, "var(57)")), passiveGain=int(parsed(income, "value")))


def integer_damage(ctrl):
    # tree() alone loses the difference between /100 and /100.0. Preserve
    # integer arithmetic up to the first fvar read in both damage branches.
    expr, = [e["ast"] for e in ctrl["expressions"] if e["field"] == "damage"]

    def visit(node):
        if node["kind"] == "number":
            require(re.fullmatch("[0-9]+", node["value"]), "floating-point damage literal")
        for arg in node["args"]:
            visit(arg)
    visit(expr)
    return tree(expr)


def jab(ir):
    state = unique(ir, 200)
    header, body = dict(state["entries"]), rows(ir, 200)
    require([c["type"] for c in body] == ["playsnd", "playsnd", "hitdef", "changestate"] and
            header["poweradd"] == "0" and header["anim"] == "200" and header["movetype"] == "A",
            "jab order or entry")
    c = body[2]
    air = shot.action(ir, 200)
    frames = [f["time"] for f in air["frames"]]
    attack = shot.boxes(air, 1)
    require(air["loop_start"] is None and frames == [1, 2, 2, 4, 3, 4, 4] and
            attack == [[], [], [], [[36, -86, 99, -55]], [], [], []] and c["semantics"] == NORMAL and
            tree(c["condition"]) == ("&&", ("!", ("var", 9)), ("=", 4, 1)) and
            c["condition"]["args"][1]["kind"] == "legacy-animelem" and
            shot.birth.body_boundary(frames, 4, 1) == 6, "wrong jab attack window")
    base = ("/", ("*", 78, ("var", 50)), 100)
    meter = ("ifelse", ("var", 52), 0, 59)
    require(integer_damage(c) == ("ceil", ("/", ("*", ("*", ("*", base, ("fvar", 10)),
              ("fvar", 20)), ("fvar", 35)), 100)) and parsed(c, "getpower") == ("", meter, meter) and
            parsed(c, "givepower") == ("", 15, 15), "wrong jab damage or meter")
    require(parsed(c, "animtype") == "light" and parsed(c, "ground.type") == "low" and
            parsed(c, "pausetime") == ("", 11, 11) and parsed(c, "ground.velocity") == ("/", ("-", 5), .85)
            and parsed(c, "ground.slidetime") == parsed(c, "ground.hittime") == 9,
            "unsupported jab response")
    return dict(jabBase=int(base[1][1]), jabMeterGain=int(meter[-1]), jabMeterGiven=int(parsed(c, "givepower")[1]),
                jabBox=attack[3][0], jabPause=int(parsed(c, "pausetime")[2]),
                jabHitTime=int(parsed(c, "ground.hittime")), jabSlideTime=int(parsed(c, "ground.slidetime")),
                jabVelocity=int(parsed(c, "ground.velocity")[1][1]))


def impact(ir):
    ctrl = rows(ir, 1100)[2]
    shot.projectile(ctrl)
    p = shot.fields(ctrl)
    _, hit, guard = integer_damage(ctrl)
    # The complete expression shapes and conditional gains are checked by
    # projectile(). Only the no-mode, unit-scale case is admitted here.
    hit_ratio, guard_ratio = [expr[1][1][1][1] for expr in (hit, guard)]
    require(hit_ratio == ("/", ("*", 112, ("var", 50)), 100) and
            guard_ratio == ("/", hit_ratio[1], 1000), "unproved integer product")
    anim = shot.action(ir, int(p["projhitanim"]))
    ticks = [f["time"] for f in anim["frames"]]
    require(anim["loop_start"] is None and not anim["collisions"] and ticks == [1, 2, 2, 3, 3, 7, 10],
            "unproved projectile removal AIR")
    return dict(damageBase=int(hit_ratio[1][1]), hitDivisor=int(hit_ratio[2]), guardDivisor=int(guard_ratio[2]),
                meterGain=int(p["getpower"][1][-1]), meterGiven=int(p["givepower"][1]),
                hitPause=int(p["pausetime"][2]), guardPause=int(p["guard.pausetime"][2]),
                hitTime=int(p["ground.hittime"]), guardHitTime=int(p["guard.hittime"]),
                hitSpark=int(p["sparkno"][1:]), guardSpark=int(p["guard.sparkno"][1:]),
                sparkX=int(p["sparkxy"][1]), sparkY=-int(p["sparkxy"][2][1]),
                hitSound=[int(p["hitsound"][1][1:]), int(p["hitsound"][2])],
                guardSound=[int(p["guardsound"][1][1:]), int(p["guardsound"][2])],
                removeOnContact=p["projremove"] == 1, hitAnim=anim["action"], hitAnimTicks=ticks)


def peer_response(ir, peer):
    for owner, n, ticks in ((ir, 1100, [1, 2, 3, 2, 2, 2, 2, 3, 5, 4, 5, 5, 3]),
                            (peer, 0, [10, 10, 11, 13, 13, 11, 10, 16, 10, 10, 10, 10, 10, 10, 10])):
        a = shot.action(owner, n)
        require(a["loop_start"] is None and [f["time"] for f in a["frames"]] == ticks, "unexpected AIR clock")
    require(data(ir, "data", "life") == "1000" and data(peer, "data", "life") == "1200" and
            data(ir, "data", "attack") == data(peer, "data", "defence") == "100" and
            data(peer, "movement", "stand.friction") == ".85", "unproved life, multiplier or friction")
    require(not any(s["number"] in (150, 151, 5000, 5001) for s in peer["states"]),
            "fallback overridden in peer")
    require(not any(c["type"] in ("lifeadd", "lifeset", "poweradd", "powerset", "defencemulset",
                                 "nothitby", "hitby", "hitoverride")
                    for n in (-3, -2, -1, 0) for c in rows(peer, n)), "unreviewed peer global")
    for n in (5010, 5012):
        a = shot.action(peer, n)
        require(a["loop_start"] is None and [f["time"] for f in a["frames"]] == [2, 10],
                "unsupported ground reaction")
    guard, = [a for a in peer["actions"] if a["action"] == 150]
    require(guard["loop_start"] is None and len(guard["frames"]) == 1 and
            guard["frames"][0]["time"] == -1 and not guard["frames"][0]["flip"], "guard action")
    neutral = rows(peer, 0)
    require([c["type"] for c in neutral] == ["changeanim", "velset", "velset", "changestate"] and
            tree(neutral[0]["condition"]) == ("||", ("&&", ("!=", "anim", 0), ("!=", "anim", 5)),
                                              ("&&", ("=", "anim", 5), ("=", "animtime", 0))) and
            parsed(neutral[0], "value") == parsed(neutral[1], "y") == parsed(neutral[2], "x") == 0 and
            tree(neutral[3]["condition"]) == ("!", "alive"), "peer neutral return")
    return dict(actorLife=int(data(ir, "data", "life")), peerLife=int(data(peer, "data", "life")),
                standFrictionPct=85, jabReaction=5010, hitReaction=5012, guardReaction=150)


def common(capture, pins):
    # The archive has no stcommon file. Ikemen compiler.go stateCompile
    # searches for the .zss alternative after the requested file is absent.
    shot.birth.verify_common(capture)
    probe = capture / "build/probe"
    fingerprint = json.loads((probe / "fingerprint.json").read_bytes())
    for label in (ACTOR, COUNTER):
        definition, = (probe / "chars" / label).glob("*.def")
        raw = definition.read_bytes()
        require(sha256(raw).hexdigest() == pins["standard"][label]["definitionSha256"] and
                not re.search(rb"(?im)^\s*ikemenversion\s*=", raw), "character version or definition")
    require(re.findall(rb"(?im)^\s*stcommon\s*=\s*(\S+)", raw) == [b"common1.cns"] and
            not any((p / "common1.cns").exists() for p in (definition.parent, probe, probe / "data")) and
            not any((p / "common1.cns.zss").exists() for p in (definition.parent, probe)),
            "alternate common provider")
    raw = (probe / "data/common1.cns.zss").read_bytes().replace(b"\r\n", b"\n")
    require(fingerprint["pin"] == PIN and fingerprint["fallback"] == sha256(raw).hexdigest() == FALLBACK,
            "unverified hit response library")
    # 5000/5001 and 150 are provided by this engine, not by a linked stcommon.
    for marker in (b"IkSys_GetHitShaking(ifElse(getHitVar(groundType) = 1, 5000, 5010))",
                   b"changeAnim{value: $lAnim + getHitVar(animType)}", b"changeAnim{value: anim}",
                   b"if time >= getHitVar(slideTime) {\n\tvelMul{x: .6}",
                   b"IkSys_GetHitKnockedBack(5005 + (getHitVar(groundType) = 2) * 10, 0)",
                   b"IkSys_GuardShaking(150)"):
        require(marker in raw, "unreviewed common response")
    return dict(commonSha256=FALLBACK, lateSlidePct=60)


def generate(inputs, capture):
    ir, _, _, pins, peer = inputs
    reviewed = shot.generate(*inputs)
    encoded = (json.dumps(reviewed, indent=2, sort_keys=True) + "\n").encode("ascii")
    require(encoded == (ROOT / "docs/r19-root-command-projectile/shot.json").read_bytes().replace(b"\r\n", b"\n"),
            "D11 operand mismatch")
    return dict(schemaVersion=1, state=reviewed["state"], shotSha256=sha256(encoded).hexdigest(),
                **check_meter(ir), **jab(ir), **impact(ir), **peer_response(ir, peer), **common(capture, pins),
                dependencyClosed=False, finalLinked=False)


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def push(op, start, facing):
    # common1.cns.zss GetHitKnockedBack and char.go movement, in order.
    # MUGEN positive ground hitTime has a one-tick compatibility increment.
    # The last shaking tick decrements it once. The first negative tick
    # selects neutral before movement, leaving hitTime + 1 displacements.
    friction = f32(op["standFrictionPct"] / 100)
    speed = f32(op["jabVelocity"] / friction)
    x = start
    for time in range(op["jabHitTime"] + 1):
        if time >= op["jabSlideTime"]:
            speed = f32(speed * f32(op["lateSlidePct"] / 100))
        x = f32(x + facing * speed)
        speed = f32(speed * friction)
        if abs(speed) < 1:
            speed = 0
        yield x


def prefix_gates(events, seq, i, paused):
    gain = i >= 385 and (i+2) % 2 == 1
    # Include the v53 health gate, v52 non-mode, targeted life drain,
    # both caps and the unrelated 1501..1503 refund. No silent skips.
    checks = (12, 13, 14, 15, 16, 148, 149, 150, 154, 155, 160, 161, 163, 164, 172, 185)
    sites = {n: f"ST1@{seq[n-1]['line']}" for n in checks}
    seen = [e for e in events if e[:2] == ["G", -2] and e[2] in sites.values()]
    expected = []
    for n in checks:
        active = n in (154, 164) or n == 148 and i >= 29 or n == 12 and gain
        skip = paused and seq[n-1]["semantics"]["ignorehitpause"] == "0"
        expected.append(["G", -2, sites[n], "hitpause" if skip else "yes" if active else "no"])
    require(seen == expected, "meter, life, mode or freeze gate")
    return not paused and gain


def verify_prefix(path, ir, op, side):
    facing = 3 - 2*side
    root, start = (-60, 20) if side == 1 else (20, -60)
    x = start
    advances = list(push(op, start, facing))
    seq = rows(ir, -2)
    meter = received = 0
    life = op["peerLife"]
    jab_damage = shot_damage = None
    hit = 8 + shot.birth.body_boundary([f["time"] for f in shot.action(ir, 200)["frames"]], 4, 1)
    slide = hit + op["jabPause"] + 1
    idle = slide + len(advances)
    require((hit, slide, idle) == (14, 26, 36), "shifted jab")
    with gzip.open(path, "rb") as stream:
        meta = json.loads(next(stream))
        require(meta["seed"] == 191702 and meta["pal"] == 12, "seed or palette")
        for i in range(446):
            before, after = [json.loads(next(stream)) for _ in range(2)]
            t = i - 385
            require(before["begin"] == after["end"] == i and before["t"] == max(t, -1), "tick gap")
            a, b = after["p1"], after["p2"]
            events = after["events"]
            slots = after["vars"][0]
            require("52" not in slots and "59" not in slots and not slots.get("53") and
                    slots.get("57") == (op["powerCap"] if i >= 29 else None), "unexpected mode, AI or life")
            if prefix_gates(events, seq, i, hit < t < hit + op["jabPause"]):
                meter += op["passiveGain"]
            if t == hit:
                role = "r" if side == 1 else "p2"
                site = "ST@" + str(rows(ir, 200)[2]["line"])
                reads = [e for e in events if e[:2] == ["V", 200]]
                require(reads == [["V", 200, site, role, role, "read", k, n, v, present]
                                  for k, n, v, present in [
                                      ("v", 9, 0, True), ("v", 52, 0, False), ("v", 52, 0, False),
                                      ("v", 50, 97, True), ("f", 10, 1, True), ("f", 20, 1, True),
                                      ("f", 35, 100, True)]] and slots["50"] == 97, "jab operands")
                jab_damage = op["jabBase"] * slots["50"] // op["hitDivisor"]
            elif t == hit+1:
                meter += op["jabMeterGain"]
                received += op["jabMeterGiven"]
                life -= jab_damage
            elif t == 52:
                require(slots["50"] == 96, "launch roll")
                shot_damage = op["damageBase"] * slots["50"] // op["hitDivisor"]
            elif t == 59:
                require(slots["50"] == 95, "collision roll")
            elif t == 60:
                meter += op["meterGain"]
                received += op["meterGiven"]
                life -= shot_damage
            require(a[11:16] == [op["actorLife"], meter, root, 0, facing] and b[11:13] == [life, received],
                    "incorrect health or meter timeline")
            if slide <= t < idle:
                x = advances[t-slide]
            require(f32(b[13]) == x and b[14:16] == [0, -facing], "jab displacement")
            if t < hit:
                continue
            if t in (hit, 59):
                state, time, action, shake = 5000, 0, 0, op["jabPause"] if t == hit else op["hitPause"]
            elif t < slide:
                state, time, action, shake = 5000, t-hit, op["jabReaction"], slide-1-t
            elif t < idle:
                state, time, action, shake = 5001, t-slide+1, op["jabReaction"], 0
            elif t < 59:
                state, time, action, shake = 0, t-idle+1, 0, 0
            else:
                state, time, action, shake = 5000, 1, op["hitReaction"], op["hitPause"]-1
            require(b[:5] == [state, time, state == 0, False, 0] and b[8] == action and
                    b[16:19] == [time == 0, "S", "I" if not state else "H"] and b[21] == shake and
                    a[4] == (max(0, slide-2-t) if t >= hit else 0), "pending, shake, hitpause or control")
            if state == 5000 and time:
                require(b[9:11] == [1, -11], "each shake action must restart the selected AIR")


def review(paths, capture):
    inputs = shot.load(paths)
    result = generate(inputs, capture)
    for side in (1, 2):
        verify_prefix(capture / f"parent{side}/trace.gz", inputs[0], result, side)
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", nargs=5, required=True, type=Path)
    parser.add_argument("--capture", required=True, type=Path, help="private D11 observation directory")
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    result = review(args.archives, args.capture)
    with args.out.open("x", encoding="ascii", newline="\n") as output:
        output.write(json.dumps(result, indent=2, sort_keys=True) + "\n")
    print("Verified D12 source operands and 2 x 446 native prefix frames. No character installed.")
