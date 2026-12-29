"""Private D11 review of the first 1100 launch. No projectile installer or raw source export."""
import argparse
import json
from pathlib import Path
import re
from zipfile import ZipFile

import command_helper_birth as birth
from hit_source import boxes
from reversal_source import ACTOR, COUNTER, NORMAL, d, parsed, require, rows, tree


def action(ir, number):
    row, = [a for a in ir["actions"] if a["action"] == number]
    require(row["frames"] and all(not f["flip"] and type(f["time"]) is int and f["time"] > 0
                                  for f in row["frames"]), "unsupported AIR transform or duration")
    return row


def unit_scale(ir):
    size, = [s for s in ir["otherSections"] if s["title"] == "size"]
    fields = [(k, v) for k, v in size["entries"] if k in ("xscale", "yscale")]
    require(sorted(fields) == [("xscale", "1"), ("yscale", "1")], "unsupported collision scale")


def neutral_boxes(ir):
    """Geometry only. This cannot prove a transition into neutral or any actual contact."""
    unit_scale(ir)
    neutral = action(ir, 0)
    all_boxes = boxes(neutral, 2)
    require(not any(boxes(neutral, 1)) and len(all_boxes[0]) == 3 and
            all(frame == all_boxes[0] for frame in all_boxes), "varying neutral collision")
    return all_boxes[0]


def first_hit_box(ir):
    unit_scale(ir)
    shot = action(ir, 8110)
    attack = boxes(shot, 1)
    require(shot["loop_start"] == 0 and [f["time"] for f in shot["frames"]] == [1]*4 and
            len(attack[0]) == 1 and all(frame == attack[0] for frame in attack) and
            all(len(frame) == 1 for frame in boxes(shot, 2)), "unproved shot clock or geometry")
    return attack[0][0]


def launch_clock(body, air):
    require([c["type"] for c in body] ==
            ["playsnd", "playsnd", "projectile", "explod", "changestate"] and
            all(c["semantics"] == NORMAL for c in body), "unexpected body order or pause policy")
    for c in body[1:4]:
        require(c["condition"]["kind"] == "legacy-animelem" and
                tree(c["condition"]) == ("=", 7, 1) and
                [k for k, _ in c["entries"] if k.startswith("trigger")] == ["trigger1"],
                "launch gates are not simultaneous")
    _, element, offset = tree(body[1]["condition"])
    element, offset = int(element), int(offset)
    times = [f["time"] for f in air["frames"]]
    tick = birth.body_boundary(times, element, offset)
    end = body[4]
    require(air["loop_start"] is None and tree(end["condition"]) == ("=", "animtime", 0)
            and parsed(end, "value") == 0 and parsed(end, "ctrl") == 1 and tick < sum(times) == 39,
            "unverified exit gate")
    return dict(element=element, offset=offset, startupTicks=times[:element], triggerTime=tick)


def fields(c):
    result = dict(c["entries"])
    require(len(result) == len(c["entries"]), "duplicate controller fields")
    return {k: parsed(c, k) for k in result if k not in ("type", "trigger1")}


def check_damage_dependencies(ir):
    # Deliberately leave these reads unresolved. The human control does not
    # warrant replacing a live shared draw, mode or scale with a constant.
    minus_two = rows(ir, -2)
    scale, draw, inc, reset, on, off = [minus_two[i-1] for i in (6, 33, 160, 161, 163, 164)]
    require(parsed(scale, "fvar(37)") == 100 and tree(scale["condition"]) == 1 and
            draw["type"] == "varrandom" and tree(draw["condition"]) == 1 and
            dict(draw["entries"])["v"] == "50" and parsed(draw, "range") == ("", 95, 105) and
            draw["semantics"]["ignorehitpause"] == "1" and inc["type"] == "varadd" and
            parsed(inc, "var(52)") == 1 and parsed(reset, "var(52)") == 0 and
            tree(on["condition"]) == ("var", 52) and parsed(on, "fvar(10)") == .75 and
            tree(off["condition"]) == ("!", ("var", 52)) and parsed(off, "fvar(10)") == 1,
            "unproved damage dependency")


def projectile(c):
    def damage(divisor):
        first = ("/", ("*", 112, ("var", 50)), divisor)
        return ("ceil", ("/", ("*", ("*", first, ("fvar", 10)), ("fvar", 37)), 100))

    meter = ("ifelse", ("var", 52), 0, 100)
    p = fields(c)
    require(p == {
        "attr": ("", ("S",), "sp"), "hitflag": "m", "guardflag": "m", "animtype": "hard",
        "ground.type": "low", "pausetime": ("", 0, 12), "guard.pausetime": ("", 0, 10),
        "sparkno": "s8003", "guard.sparkno": "s8052", "sparkxy": ("", 15, ("-", 20)),
        "hitsound": ("", "s5", 1), "guardsound": ("", "s6", 1),
        "ground.slidetime": 20, "ground.hittime": 20, "guard.slidetime": 17,
        "guard.hittime": 17, "guard.ctrltime": 17, "ground.velocity": ("/", ("-", 9.5), .85),
        "damage": ("", damage(100), damage(1000)), "projid": 1100, "projanim": 8110,
        "projhitanim": 8111, "projremove": 1, "velocity": 4, "projpriority": 10,
        "projedgebound": 50, "projstagebound": 50, "offset": ("", 60, 1), "postype": "p1",
        "getpower": ("", meter, meter), "givepower": ("", 15, 15)
    }, "unreviewed projectile origin, motion or hit dependencies")
    return dict(projectileId=int(p["projid"]), projectileAnim=int(p["projanim"]),
                hitAnim=int(p["projhitanim"]), projectileX=int(p["offset"][1]),
                projectileY=int(p["offset"][2]), velocityX=int(p["velocity"]),
                priority=int(p["projpriority"]))


def requests(sound, effect):
    require(fields(sound) == {"value": ("", "s4", 5)}, "unreviewed sound or channel")
    e = fields(effect)
    require(e == {"anim": 8109, "pos": ("", 27, 4), "postype": "p1",
                  "sprpriority": 5, "ownpal": 1}, "unreviewed effect or origin")
    _, group, number = parsed(sound, "value")
    return dict(soundGroup=int(group[1:]), soundNumber=int(number), soundChannel=-1,
                effectAnim=int(e["anim"]), effectX=int(e["pos"][1]), effectY=int(e["pos"][2]),
                effectPriority=int(e["sprpriority"]), ownPal=e["ownpal"] == 1)


def generate(ir, actor, old_peer, pins, counter):
    historical = birth.generate(ir, actor, old_peer, pins)
    clock = launch_clock(rows(ir, 1100), action(ir, 1100))
    require(clock["triggerTime"] == historical["bodyStopTime"], "D10 boundary drift")
    check_damage_dependencies(ir)
    # P1 binding uses the owner's drawing origin. Explod.pos is a separate offset.
    size, = [s for s in ir["otherSections"] if s["title"] == "size"]
    origin, = [v for k, v in size["entries"] if k == "draw.offset"]
    anchor = [int(x) for x in origin.split(",")]
    require(anchor == [0, 3] and not any(c["type"] == "offset"
            for n in (-3, -2, -1, 1100) for c in rows(ir, n)), "unsupported binding origin")
    for n in (8109, 8111, 8003, 8052):
        a = action(ir, n)
        require(a["loop_start"] is None and not a["collisions"], "unreviewed secondary AIR")
    sound, shot, effect = rows(ir, 1100)[1:4]
    return dict(schemaVersion=1, state=historical["targetState"],
                prefixSha256=historical["prefixSha256"],
                counterSha256=pins["standard"][COUNTER]["archiveSha256"],
                **clock, **requests(sound, effect), **projectile(shot), effectAnchor=anchor,
                hitBox=first_hit_box(ir), peerNeutralBoxes=neutral_boxes(counter),
                dependencyClosed=False, finalLinked=False)


def load(paths):
    # D10 reviews CloneZero's identity for the D6 pairs. The actual parent,
    # shift and late matches use Krizalid. Check that distinct opponent here.
    ir, actor, old_peer, pins = birth.load(paths)
    by_hash = {d.batch.digest(p): p for p in paths}
    for label in (ACTOR, COUNTER):
        with ZipFile(by_hash[pins["standard"][label]["archiveSha256"]]) as archive:
            definition, = [f for f in archive.namelist() if f.lower().endswith(".def")]
            require(not re.search(rb"(?im)^\s*localcoord\s*=", archive.read(definition)),
                    "unreviewed coordinate system")
    pin = pins["standard"][COUNTER]
    path = by_hash[pin["archiveSha256"]]
    d.verify_zip(path, COUNTER, pin)
    sources, air, missing, origin = d.batch.archive_inputs(path)
    opponent = sources.root_identity
    require(origin["zipSha256"] == pin["archiveSha256"] and
            origin["definitionSha256"] == pin["definitionSha256"] and
            all(opponent.get(k) for k in ("authorName", "name")) and
            any(actor[k].casefold() != opponent[k].casefold() for k in ("authorName", "name")),
            "unverified counter identity")
    counter = d.build_ir(sources, air)
    require([m["field"] for m in missing] == ["stcommon"] and len(counter["parseIssues"]) == 8 and
            counter["airDiagnostics"] == ["line 5263: duplicate action 7060"],
            "opponent gaps changed, review before using geometry")
    return ir, actor, old_peer, pins, counter


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", nargs=5, type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    result = generate(*load(args.archives))
    with args.out.open("x", encoding="ascii", newline="\n") as out:
        out.write(json.dumps(result, indent=2, sort_keys=True) + "\n")
    print("Isolated launch operands verified. Damage, power and both characters remain unlinked.")
