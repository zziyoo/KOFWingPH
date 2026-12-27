"""D13 source review for 1100 first-contact alternatives, never a character installer.

The captured engine directory supplies actual staged inputs, not an outcome tape.
The five original ZIPs remain mandatory. Emit only numeric operands and digests.
"""
import argparse
from hashlib import sha256
import json
from pathlib import Path
from zipfile import ZipFile

import command_impact_random as draws
import command_impact_source as prior
from command_shot_source import action, boxes, load
from native import PIN, require
from reversal_source import NORMAL, parsed, rows, tree, triggers, unique
from mugen_importer.source_ir import build_ir


def digest(data):
    return sha256(data).hexdigest()


def encode(value):
    return (json.dumps(value, sort_keys=True, indent=2) + "\n").encode("ascii")


def close_strike(ir, peer, impact):
    # 200 vs 205 is decided before the ordinary attack. Both roots stand
    # facing each other. No width controller, team or turn is inferred here.
    widths = [int(prior.data(source, "size", "ground.front")) for source in (ir, peer)]
    require(widths == [15, 18] and [int(prior.data(s, "size", "ground.back")) for s in (ir, peer)] == [16, 18],
            "standing body widths")
    routes = rows(ir, -1)
    far, near = [next(i for i, c in enumerate(routes) if parsed(c, "value") == n) for n in (200, 205)]
    require(near == far + 1, "close/far command precedence")
    for index, op in ((far, ">="), (near, "<")):
        c = routes[index]
        require(c["semantics"] == NORMAL and triggers(c, "triggerall") == [
            ("&&", ("=", "command", ("x",)), ("!=", "command", ("holddown",))),
            ("!=", "statetype", ("A",)), ("!", ("var", 59)), (op, "p2bodydist x", 23)] and
            triggers(c, "trigger1") == [("||", "ctrl", ("=[]", "stateno", 100, 101))],
            "distance, human or posture gate")
    # D10 latch verifies triggerall, live command, parent write and Ctrl group.
    route = routes[18]
    require(triggers(route, "trigger2") == [
        ("&&", ("=", "stateno", 205), ("=[]", "movecontact", 1, 5))],
        "the 205 cancel must read contact history, not Ctrl or MoveHit alone")

    entry = dict(unique(ir, 205)["entries"])
    require(entry == dict(type="S", physics="S", movetype="A", juggle="15", poweradd="0",
                          ctrl="0", velset="0,0", anim="205", sprpriority="2"), "205 header")
    body = rows(ir, 205)
    require([c["type"] for c in body] == ["playsnd", "playsnd", "hitdef", "changestate"] and
            all(c["semantics"] == NORMAL for c in body), "205 order and stop policy")
    voice, sound, hit, exit_gate = body
    chance = ("=", ("%", "random", 2), 1)
    require(tree(voice["condition"]) == ("&&", chance, ("=", "time", 0)) and
            parsed(voice, "value") == ("", "s2", 0) and tree(sound["condition"]) == ("=", "time", 0)
            and parsed(sound, "value") == ("", "s4", 0) and
            parsed(hit, "hitsound") == ("", "s5", ("ifelse", chance, 0, 10)) and
            tree(exit_gate["condition"]) == ("=", "animtime", 0) and
            parsed(exit_gate, "value") == 0 and parsed(exit_gate, "ctrl") == 1, "205 body draws or exit")
    air = action(ir, 205)
    ticks, strike = [f["time"] for f in air["frames"]], boxes(air, 1)
    active = prior.shot.birth.body_boundary(ticks, 2, 1)
    require(air["loop_start"] is None and ticks == [2, 2, 3, 4, 4] and active == 3 and
            strike == [[], [[28, -108, 59, -61]], [[12, -148, 43, -109]], [], []] and
            tree(hit["condition"]) == ("&&", ("!", ("var", 9)), ("=", 2, 1)) and
            hit["condition"]["args"][1]["kind"] == "legacy-animelem", "205 AIR and HitDef timing")
    # Compare to the fully checked 200 strike, preserving typed integer division.
    ordinary = rows(ir, 200)[2]
    require(prior.integer_damage(hit) == prior.integer_damage(ordinary) and
            all(parsed(hit, k) == parsed(ordinary, k) for k in
                ("getpower", "givepower", "pausetime", "ground.velocity", "ground.slidetime",
                 "ground.hittime", "animtype", "attr", "hitflag")) and
            parsed(hit, "ground.type") == "high" and parsed(hit, "sparkno") == "s8000" and
            parsed(hit, "ground.cornerpush.veloff") == ("/", ("-", 5.5), .7), "205 strike operands")
    return dict(state=205, commandOrdinal=near+1, cancelOrdinal=19, cancelGroup=2,
                moveContact=[1, 5], frontWidths=widths, bodyDistanceBelow=23,
                actionTicks=ticks, activeTime=active, attackBox=strike[1][0],
                shakeAction=5000, endAction=5005, jabBase=impact["jabBase"])


def peer_air(peer):
    durations = {21: [7]*8, 40: [3], 41: [5, 7, 10, 7, -1], 47: [4], 120: [1, 1],
                 130: [-1], 150: [-1], 5000: [2, 6], 5005: [3, -1]}
    guard = [[-4, -106, 8, -92], [-21, -93, 24, 0]]
    land = [[-11, -87, 14, -48], [-22, -29, 26, 0], [-14, -48, 21, -29], [-6, -103, 7, -87]]
    require(all(a["action"] != 44 for a in peer["actions"]), "unexpected airborne fallback")
    for n, times in durations.items():
        air, = [a for a in peer["actions"] if a["action"] == n]
        hurt = boxes(air, 2)
        require(air["loop_start"] is None and [f["time"] for f in air["frames"]] == times and
                not any(boxes(air, 1)) and all(hurt), f"peer {n} action or boxes")
        if n in (120, 130, 150):
            require(hurt == [guard]*len(times), "standing guard geometry")
        if n in (40, 47):
            require(hurt == [land], "jump boundary geometry")
    return dict(actionTicks={str(k): v for k, v in durations.items()},
                guardHurtBoxes=guard, landingHurtBoxes=land)


def peer_motion(peer):
    require(not {20, 50, 120, 130, 150, 151, 5000, 5001}.intersection(s["number"] for s in peer["states"]),
            "peer overrides a required common state")
    require(prior.data(peer, "velocity", "walk.back") == "-2.4" and
            prior.data(peer, "velocity", "jump.neu").replace(" ", "") == "0,-8.3" and
            prior.data(peer, "movement", "yaccel") == ".46" and
            prior.data(peer, "movement", "airjump.num") == "0", "peer ground/air constants")
    start = rows(peer, 40)
    require([c["type"] for c in start] == ["turn", *(["varset"] * 5), "afterimage",
            "changestate", "velset", "changestate"] and all(c["semantics"] == NORMAL for c in start),
            "jump start control order")
    up = ("=", "command", ("holdup",))
    require(dict(unique(peer, 40)["entries"]) == dict(type="S", physics="S", ctrl="0", anim="40",
                                                        velset="0,0,0") and
            tree(start[1]["condition"]) == ("=", "time", 0) and parsed(start[1], "var(1)") == 0 and
            all(("=", "command", (direction,)) in triggers(c, "triggerall") + triggers(c, "trigger1")
                for c, direction in zip(start[2:6], ("holdfwd", "holdback")*2)) and
            triggers(start[7], "triggerall") == [("=", "animtime", 0)] and
            triggers(start[7], "trigger1") == [("!=", ("var", 1), 0), ("!=", ("var", 1), 1),
                                               ("!=", ("var", 1), ("-", 1)), up] and
            triggers(start[7], "trigger2") == [("!=", "command", ("holdup",))] and
            parsed(start[7], "value") == 48, "ordinary neutral jump vs short/long jump")
    velocity, enter = start[-2:]
    require(tree(velocity["condition"]) == tree(enter["condition"]) == ("=", "animtime", 0) and
            parsed(velocity, "x")[:3] == ("ifelse", ("=", ("var", 1), 0), ("const", "velocity.jump.neu.x")) and
            parsed(velocity, "y") == ("const", "velocity.jump.y") and
            parsed(enter, "value") == 50 and parsed(enter, "ctrl") == 1, "neutral takeoff")
    _, floor, leave = rows(peer, 52)
    require(dict(unique(peer, 52)["entries"]) == dict(type="S", physics="S", velset="0,0", anim="47", ctrl="0")
            and floor["type"] == "posset" and tree(floor["condition"]) == ("=", "time", 0) and
            parsed(floor, "y") == 0 and leave["type"] == "changestate" and
            tree(leave["condition"]) == ("=", "animtime", 0) and parsed(leave, "value") == 0 and
            parsed(leave, "ctrl") == 1, "landing and return")
    return dict(walkBack=-2.4, neutralJump=[0, -8.3], gravity=.46, **peer_air(peer))

def control(engine):
    # Original pause issuer, not a variant of either archive. The hashes also
    # cover the unused reversal and borrowed-state branches in the fixture.
    reviewed = {
        "peer.def": "7c6ba86b61e4f5682ba192a1137988afccd8684b67ee39928c315f44a0164596",
        "peer.cns": "c34ef980a046adc16fa2a14a7ce9cdb2d8cc84cfc213d577bda50657f6687a33",
        "peer.cmd": "408f301e12b596131d86f825343040654389955376a857b87f85eec33838510b",
        "contact.air": "a05748f057efa41ab6a057a89d98c7aa99d0a8b9140024c5d112c5233ca15781",
    }
    source = {}
    for name, expected in reviewed.items():
        data = (engine / "chars/control" / name).read_bytes().replace(b"\r\n", b"\n")
        require(digest(data) == expected, "authored control changed")
        source[name] = data.decode("ascii")
    peer = build_ir({name: source[name] for name in ("peer.cmd", "peer.cns")}, source["contact.air"])
    require(not peer["airDiagnostics"] and not peer["parseIssues"] and
            prior.data(peer, "data", "life") == "1800" and prior.data(peer, "data", "defence") == "100" and
            prior.data(peer, "size", "ground.front") == prior.data(peer, "size", "ground.back") == "12" and not rows(peer, 0), "control identity")
    begin, = rows(peer, 5900)
    require(begin["type"] == "changestate" and tree(begin["condition"]) == 1 and parsed(begin, "value") == 0
            and dict(unique(peer, 0)["entries"]) == dict(type="S", movetype="I", physics="N", anim="0", ctrl="1"),
            "control opening")
    pause, super_pause, jab, borrow = rows(peer, -1)
    require(jab["type"] == borrow["type"] == "changestate", "unexpected action before pause")
    for c, kind, name, key in ((pause, "pause", "pause", "b"), (super_pause, "superpause", "super", "c")):
        command, = [dict(cmd["entries"]) for cmd in peer["commands"] if dict(cmd["entries"])["name"] == f'"{name}"']
        require(command["command"] == key and command["time"] == "1" and
                c["type"] == kind and c["semantics"] == NORMAL and
                tree(c["condition"]) == ("=", "command", (name,)) and
                [parsed(c, k) for k in ("time", "movetime", "endcmdbuftime")] == [7, 0, 2],
                "unverified stop input or grant")
    require(parsed(super_pause, "p2defmul") == 1 and parsed(super_pause, "anim") == ("-", 1) and
            parsed(super_pause, "darken") == 0, "extra SuperPause effects")
    stop, exit_gate = rows(peer, 5000)
    require(dict(unique(peer, 5000)["entries"]) == dict(type="S", movetype="H", physics="N", anim="0", ctrl="0")
            and stop["type"] == "velset" and tree(stop["condition"]) == 1 and
            parsed(stop, "x") == parsed(stop, "y") == 0 and exit_gate["type"] == "changestate" and
            tree(exit_gate["condition"]) == "hitover" and parsed(exit_gate, "value") == 0 and
            parsed(exit_gate, "ctrl") == 1, "control must not inherit common recoil")
    neutral, = [a for a in peer["actions"] if a["action"] == 0]
    hurt = boxes(neutral, 2)
    require([f["time"] for f in neutral["frames"]] == [-1] and not any(boxes(neutral, 1)) and
            hurt == [[[-13, -85, 13, 0]]], "control jab/shot geometry")
    return dict(sourceSha256=digest(encode(reviewed)), life=1800, frontWidth=12, hurtBox=hurt[0][0],
                pause=7, superPause=7, moveTime=0, bufferEnd=2, hitState=5000, hitAction=0)


def engine_rules(engine, ir):
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    # Scope the static review to the actual D12 instrumented versions.
    expected = {"char.go": "161b9692d4f0c5af3e8c0d14e6843a2028241c113df4cb793e0e6bcc56b847c0",
                "bytecode.go": "fcd540d770120ed70580f13402c2c7e3b4ff702f3f7288363a4ca4950eb96e8b"}
    require(proof["pin"] == PIN and all(proof["observedSources"][name] == value ==
            digest((engine / "src" / name).read_bytes()) for name, value in expected.items()),
            "unreviewed engine or D12 taps")
    code = (engine / "src/char.go").read_text("utf-8")
    defaults = (engine / "src/bytecode.go").read_text("utf-8")
    common = (engine / "data/common1.cns.zss").read_text("utf-8")
    for fragment in ('velSet{x: const(velocity.walk.back.x)}', 'changeAnim{value: 21}',
                     'changeAnim{value: cond(vel x = 0, 41, ifElse(vel x > 0, 42, 43))}',
                     'changeAnim{value: 120 + (stateType = C) + (stateType = A) * 2}',
                     'changeState{value: 130 + (stateType = C) + (stateType = A) * 2}',
                     'changeAnim{value: 130}', 'call IkSys_GuardShaking(150);'):
        require(fragment in common, "unreviewed common movement or guard")
    # Unlike P2BodyDist for the jab, proximity guard uses the attacker's
    # signed origin distance. The receiver can recover Ctrl in its own body.
    require(prior.data(ir, "size", "attack.dist") == "150" and
            prior.data(ir, "size", "proj.attack.dist") == "120" and
            "distX < c.hitdef.guard_dist_x[0]" in code and
            "distX < p.hitdef.guard_dist_x[0]*p.localscl" in code and
            'if command != "holdback" || !inGuardDist' in common, "standing proximity guard")
    for n, ticks in ((8109, [3] + [2]*10 + [3]*4 + [4]),
                     (8003, [2] + [1]*4 + [2]*5 + [3, 1]), (8052, [2] + [1]*7 + [2])):
        require([f["time"] for f in action(ir, n)["frames"]] == ticks, "effect AIR clock")
    p = prior.shot.fields(rows(ir, 1100)[2])
    require(p["projedgebound"] == p["projstagebound"] == 50 and
            p["hitflag"] == p["guardflag"] == "m" and "projremanim" not in p and
            "p.remanim = p.hitanim" in defaults, "bound, air eligibility or expiry action")
    start = code.index("func (p *Projectile) update()")
    left = code.index("p.pos[0] < (sys.xmin-sys.screenleft())/p.localscl-float32(p.edgebound)", start)
    right = code.index("p.pos[0] > (sys.xmax+sys.screenright())/p.localscl+float32(p.edgebound)", start)
    retire = code.index("p.velocity = p.remvelocity", start)
    free = code.index("p.anim.AnimTime() == 0", start)
    move = code.index("p.pos[0] + p.velocity[0]*p.facing", start)
    draw = code.index("func (p *Projectile) cueDraw()")
    require(left < right < retire < free < move < draw < code.index("p.anim.Action()", draw),
            "boundary is evaluated before motion, draw advances the AIR")
    for gap, expected in ((50, "564ece4e438e056e85cbcf530b192ee8143ce23e5cac66a0bcabd59b56bfc320"),
                          (80, "c4d8d79d54e7911ce5bc264d0aed738cec7fd859409a89c42cc548dd4c2e103d")):
        stage = (engine / f"stages/gap{gap}.def").read_bytes().replace(b"\r\n", b"\n")
        require(digest(stage) == expected, "reviewed stage geometry")
    return dict(pin=PIN, stageGaps=[50, 80], edgeBound=50, stageBound=50,
                removalAction=int(p["projhitanim"]), releaseClock="draw")


def staged_sources(paths, pins, engine):
    # Bind the reviewed text to both actual staged characters. Do not export
    # the private files, their archive paths or even their original names.
    checked = {}
    for path in paths:
        with ZipFile(path) as archive:
            defs = [f for f in archive.namelist() if f.lower().endswith(".def")]
            for label in (prior.ACTOR, prior.COUNTER):
                expected = pins["standard"][label]["definitionSha256"]
                if not any(digest(archive.read(f)) == expected for f in defs):
                    continue
                folder = engine / "chars" / label
                sources = [f for f in folder.iterdir() if f.suffix.lower() in
                           (".def", ".cns", ".cmd", ".air", ".txt")]
                require(len(sources) == (8 if label == prior.ACTOR else 7), "staged source inventory")
                for source in sources:
                    member, = [f for f in archive.namelist() if Path(f).name.casefold() == source.name.casefold()]
                    require(archive.read(member) == source.read_bytes(), "staged text differs from source")
                checked[label] = len(sources)
    require(len(checked) == 2, "missing original character")
    return sum(checked.values())


def review(paths, capture):
    inputs = load(paths)
    actor, _, _, _, peer = inputs
    # Check both origins. Published D12 operands are only a comparison target.
    impact = prior.generate(inputs, capture)
    require(encode(impact) == (prior.DOC / "impact.json").read_bytes().replace(b"\r\n", b"\n"),
            "historical operands changed")
    draws.check_source(*inputs)
    engine = capture / "build/probe"
    return dict(schemaVersion=1, state=1100, impactSha256=digest(encode(impact)),
                stagedSourceCount=staged_sources(paths, inputs[3], engine),
                closeStrike=close_strike(actor, peer, impact), peer=peer_motion(peer),
                control=control(engine), engine=engine_rules(engine, actor),
                dependencyClosed=False, finalLinked=False)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", nargs=5, type=Path, required=True)
    parser.add_argument("--capture", type=Path, required=True, help="D12 private probe directory")
    parser.add_argument("--out", type=Path, required=True, help="new sanitized operand receipt")
    parser.add_argument("--check", type=Path, help="compare against an existing receipt")
    args = parser.parse_args()
    payload = encode(review(args.archives, args.capture))
    if args.check:
        require(payload == args.check.read_bytes().replace(b"\r\n", b"\n"), "D13 operands changed")
    with args.out.open("xb") as output:
        output.write(payload)
    print(f"Verified 205, cancel, guard, jump, authored stops and removal rules. SHA256 {digest(payload)}")
