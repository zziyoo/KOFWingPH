"""Verify the observed 1100 body, its real owner and first peer contact in a private capture."""
import argparse
from hashlib import sha256
from itertools import islice
import json
from pathlib import Path

import command_birth_projection as d10
import command_shot_probe as capture
from hit_observer import one, ordered
from native import PIN, ROOT, require
from reversal_trace import select, who

DOC = ROOT / "docs/r19-root-command-projectile"


def encode(data):
    return json.dumps(data, separators=(",", ":")).encode("ascii")


def digest(data):
    return sha256(encode(data)).hexdigest()


def check_d10(sample, out, case, side, orders, dest):
    """Verify every D10 helper/route datum against the earlier 441-tick capture."""
    receipt = json.loads((d10.DOC / "native.json").read_bytes())
    expected, = [x for x in receipt["results"] if x["case"] == case and x["seat"] == side]

    class Window:
        @staticmethod
        def frames(path):
            return islice(sample.frames(path), expected["frames"])

    target = dest / "birth"
    target.mkdir(exist_ok=True)
    require(d10.check_trial(Window, out, case, side, orders, target) == expected, "D10 prefix drift")


def get_one(events, *prefix):
    found = select(events, *prefix)
    if found:
        match, = found
        return match
    return None


def verify_route(row, actor, route, case, changes):
    """Distinguish an active t22 command from t39 after its buffer expired."""
    pre, events = row["pre"], row["events"]
    early, routed = case == "near", case != "late"
    command = one(pre, "C")[-1].get("reppux", 0)
    require(row["t"] == (22 if early else 39) and command == (11 if early else 0) and
            pre[-1][2].get("12") == (30 if routed else None), "command or parent carry")
    query = one(events, "Q", -1, route, actor, "reppux", early)
    parent = one(events, "V", -1, route, actor, actor, "read", "v", 12, 30 if routed else 0, routed)
    gate = one(events, "G", -1, route, "yes" if routed else "no")
    mode = select(events, "V", -1, route, actor, actor, "read", "v", 59)
    require(mode == ([["V", -1, route, actor, actor, "read", "v", 59, 0, False]] if routed else []),
            "route short circuit")
    ordered(events, one(events, "P", -1), query, parent, *mode, gate)
    if routed:
        change = one(events, "S", -1, route)
        require(change[6] == 1100, "unexpected command target")
        ordered(events, gate, change, one(events, "I", 1100), one(events, "action", "exit", actor))
    require(changes == ([[10000, 26, 0]] if routed and not early else []), "same-tick parent write")


def verify_transaction(events, body, actor, side):
    """A passed gate alone is insufficient. Require the native commit in order."""
    root = one(events, "action", "enter", actor)[7]
    call = one(events, "soundCall", body[1])
    require(call[2:] == [4, 5, -1], "second sound arguments")
    run = one(events, "P", 1100)
    snap = run[-1][0]
    x, y, facing = snap[13:16]
    require(run[3] == 13 and snap[8:10] == [1100, 7] and run[-1][10][:3] == [13, 6, 1],
            "wrong launch element, offset or time")
    require(facing == 3-2*side, "wrong facing")
    arm = one(events, "shotBorn")
    require(arm[1:8] == [1100, body[2], actor, root, [x, y, 0], facing, 0] and
            arm[8:17] == [60, 1, 0, side - 1, root, 1100, 0, [x + 60*facing, y + 1, 0], facing] and
            arm[17:23] == [[4, 0, 0], 8110, 8111, 1, 0, True], "projectile source, ownership or motion")
    reads = select(events, "V", 1100, body[2])
    require(len(reads) == 8, "missing projectile operands")
    ratio = reads[2][8]
    expected = [["v", 52, 0, False]] * 2 + [["v", 50, ratio, True], ["f", 10, 1, True], ["f", 37, 100, True]] * 2
    require(95 <= ratio <= 105 and reads == [["V", 1100, body[2], actor, actor, "read", *r] for r in expected],
            "unexpected projectile operand")
    require(arm[23:31] == [112 * ratio // 100, 112 * ratio // 1000, 100, 100, 15, 15, [0, 12], [0, 10]],
            "computed damage or meter")
    require(arm[31:] == [[1, 1, 1, 1], [1, 1], [1, 1]], "parent multiplier or projectile scale")
    gate = one(events, "G", 1100, body[2], "yes")
    segment = events[events.index(gate)+1:events.index(arm)]
    require(select(segment, "V", 1100, body[2]) == reads, "operands outside projectile evaluation")
    effect = one(events, "effectBorn", 1100)
    require(effect[2:4] == [body[3], root] and effect[5:12] == [
        side - 1, root, 0, 8109, 0, [x, y + 3, 0], facing] and
        effect[12:] == [1, -2, [1, 1], 5, True], "effect ownership, orientation or animation")
    ordered(events, one(events, "G", 1100, body[1], "yes"), call, one(events, "soundMuted", body[1]),
            gate, arm,
            one(events, "G", 1100, body[3], "yes"), effect, one(events, "G", 1100, body[4], "no"))
    return arm, effect


def world_boxes(boxes, pos, scale, facing, dx=0, dy=0):
    """Only axis-aligned, already scaled boxes. Ikemen treats edge contact as overlap."""
    require(boxes and scale == 1 and facing in (-1, 1), "missing boxes, orientation or scale")
    x, y = pos[0] + dx, pos[1] + dy
    for (left, top, right, bottom), angle, _pivot in boxes:
        require(not angle and left <= right and top <= bottom, "unsupported collision geometry")
        if facing < 0:
            left, right = -right, -left
        yield x + left, y + top, x + right, y + bottom


def verify_boxes(event):
    (_, peer, ident, hitdef, pbox, cbox, pos, scale, facing, src,
     other, other_scale, other_facing, xoffset, yoffset, dst, overlap) = event
    require(hitdef and (pbox, cbox) == (1, 2), "not attack vs hurt")
    attack = list(world_boxes(src, pos, scale, facing))
    hurt = list(world_boxes(dst, other, other_scale, other_facing, xoffset, yoffset))
    expected = any(max(l, x) <= min(r, u) and max(t, y) <= min(b, v)
                   for l, t, r, b in attack for x, y, u, v in hurt)
    require(expected is overlap, "collision outcome disagrees with tested boxes")
    return overlap


def verify_contact(events, actor, peer, side):
    boxes = get_one(events, "boxes", peer)
    hit = get_one(events, "impact")
    if not boxes:
        require(not hit and not select(events, "overlap"), "credit without tested boxes")
        return None, None
    result = verify_boxes(boxes)
    root, receiver = [one(events, "action", "enter", who)[7] for who in (actor, peer)]
    checked = one(events, "eligible", peer, receiver)
    require(boxes[2] == receiver and checked[4] == boxes[6], "target or location changed")
    candidate = one(events, "candidate", side-1, 0, 1100, root, actor, peer, receiver)
    ordered(events, candidate, checked, boxes)
    if not result:
        require(not hit and not select(events, "overlap"), "disjoint boxes credited")
        return False, None
    require(hit and hit[1:5] == [actor, root, 1100, 0] and hit[6] in (1, 2) and
            hit[5] == hit[6]-1 and hit[7:11] == [0, True, peer, receiver] and
            hit[12] == (hit[6] == 2) and hit[-1] == 0, "projectile hit owner or result")
    ordered(events, boxes, one(events, "overlap", peer, receiver), hit)
    return True, hit[6]


def verify_flight(events, actor, peer, side, check, impact):
    """Observe the real update/collision/tick order, including the creation tick.

    p.anim.curtime is advanced by cueDraw and is not a physical clock. Require
    the collision boxes themselves every tick. Stop this projection at contact.
    """
    start, moved, pre, post, end = select(events, "projectile")
    require([e[1] for e in (start, moved, pre, post, end)] ==
            ["initial", "updated", "preTick", "postTick", "end"], "projectile phases")
    owner = one(events, "action", "enter", actor)[7]
    origin, face = start[6:8]
    require(start[2:5] == [side-1, owner, 1100] and start[7:9] == [3-2*side, 8110] and
            start[10:] == [1, 0, 0, False, False, [4, 0, 0]], "active projectile")
    require(start[2:6] == moved[2:6] and start[7:] == moved[7:] and
            moved[6] == [origin[0] + 4 * face, *origin[1:]], "unexpected movement before collision")
    require(moved[2:14] == pre[2:14] and pre[14] == bool(impact), "collision flag")
    require(post[2:5] == pre[2:5] and post[5] == pre[5] + 1 and post[6:10] == pre[6:10] and
            post[10:] == [int(not impact), int(bool(impact)), 0, False, False, [4, 0, 0]] and
            post[2:] == end[2:], "contact consumption and physical clock")
    tested = one(events, "eligible", peer)
    require(tested[3:] == [start[5], moved[6], False, 0] and check is not None, "missing peer test")
    ordered(events, select(events, "action", "exit")[-1], start, moved, tested,
            one(events, "boxes", peer), *select(events, "impact"), pre, post, end)
    if start[5] == 0:
        arm = one(events, "shotBorn")
        require(start[6] == arm[15], "projectile moved before update")
        ordered(events, arm, one(events, "effectBorn", 1100), one(events, "action", "exit", actor), start)
    return end


def shot_step(row, actor, peer, side, body, passed):
    events = row["events"]
    call = get_one(events, "soundCall")
    require(bool(call) == bool(passed) and bool(get_one(events, "soundMuted")) == bool(passed), "sound replay")
    if passed == [2, 3, 4]:
        verify_transaction(events, body, actor, side)
    else:
        require(not select(events, "shotBorn") and not select(events, "effectBorn", 1100), "ungated creation")
    run = get_one(events, "P", 1100)
    check, impact = verify_contact(events, actor, peer, side)
    x, y, facing = row["p1"][13:16]

    def offset(pos):
        return [(pos[0]-x)*facing, pos[1]-y]

    projectile = effect = None
    end = verify_flight(events, actor, peer, side, check, impact) if select(events, "projectile") else None
    if end:
        projectile = [end[4], *offset(end[6]), end[8], end[5], end[10]]
    effects = [e for e in select(events, "effectEnd") if e[4] == 8109]
    if effects:
        e, = effects
        require(e[2] == one(events, "action", "enter", actor)[7] and e[7:] == [0, -2], "unowned effect")
        if passed == [2, 3, 4]:
            require(e[1] == one(events, "effectBorn", 1100)[4], "effect slot drift")
        effect = [e[3], *offset(e[6]), e[4], e[5]]
    return dict(t=row["t"], time=run[3] if run else None, body=passed, sound=call[2:] if call else None,
                projectile=projectile, effect=effect, check=check, impact=impact)


def verify_window(rows, case):
    """Independent true, false, earlier attack, guard and matched pause controls."""
    if case == "late":
        require(all(r == dict(t=r["t"], time=None, body=[], sound=None, projectile=None, effect=None,
                              check=None, impact=None) for r in rows), "launch without command")
        return dict(triggers=[], checks=[], contacts=[])
    entry = 22 if case == "near" else 39
    delay = 7 if case in ("pause", "super") else 0
    fire = entry + 13 + delay
    until = {"parent": 59, "near": 35, "guard": 61, "control": 53, "pause": 60, "super": 60}[case]
    result = 2 if case == "guard" else 1
    require([r["t"] for r in rows] == list(range(entry, until+1)), "short or shifted window")
    for r in rows:
        t = r["t"]
        time = t-entry if t < entry+13 else None if t < fire else t-entry-delay
        body = {entry: [1], fire: [2, 3, 4]}.get(t, [])
        sound = {entry: [1, 3, -1], fire: [4, 5, -1]}.get(t)
        require((r["time"], r["body"], r["sound"]) == (time, body, sound), "wrong launch window")
        age = t-fire+1
        expected = None if t < fire else [1100, 60+4*age, 1, 8110, age, int(t != until)]
        # e.pos is the bind anchor with draw.offset, not the final screen
        # position. The controller's relative offset is stored separately.
        effect = None if t < fire else [0, 0, 3, 8109, age]
        require(r["projectile"] == expected and r["effect"] == effect, "projectile or effect position/clock")
        require(r["check"] is (None if t < fire else t == until) and
                r["impact"] == (result if t == until else None), "missing or repeated contact")
    return dict(triggers=[entry, fire], checks=list(range(fire, until+1)), contacts=[[until, result]])


def verify_trial(sample, out, case, side, orders, dest):
    if case in ("parent", "late"):
        check_d10(sample, out, case, side, orders, dest)
    actor, peer = who(side - 1), who(2 - side)
    spec = capture.plan(case, side)
    reviewed = json.loads((DOC / "shot.json").read_bytes())
    live, rows, streams = {}, [], []
    last = 191702
    value = parent = None
    active = 0
    births, writes, selections = [], [], []
    route = orders[-1][18]
    contact = None
    first = 22 if case == "near" else 39
    launch, landed, ratio = None, None, None
    freezes = []
    folder = out / f"{case}{side}"
    plan = json.loads((folder / "plan.json").read_bytes())
    require(plan["Round"] == 1 and plan["Seed"] == last and plan["Keys"] == spec["moves"] and
            plan["Stop"] == spec["stop"] and (folder / "probe.ini").read_bytes() ==
            (out / "parent1/probe.ini").read_bytes(), "unexpected command plan or settings")
    gap = spec.get("gap", 80)
    stage = out / f"build/probe/stages/gap{gap}.def"
    require(stage.read_bytes() == sample.fixed_text("empty.def.in").format(right=gap-60).encode("ascii"),
            "unexpected stage geometry")
    for tick, (meta, row) in enumerate(sample.frames(out / f"{case}{side}/trace.gz")):
        if not tick:
            require(meta["seed"] == last, "seed")
            child, = [e[4] for e in meta["loads"] if e[0] == "def" and e[2] == 12000]
            body, = [e[4] for e in meta["loads"] if e[0] == "def" and e[2] == 1100]
            native = d10.d8.real_trace.headers(meta, side - 1, 12)
            require(all(native[n] == sites for n, sites in orders.items()), "source order")
        t = row["t"]
        pre, events = row["pre"], row["events"]
        b = pre[0]
        require(row["begin"] == tick and row["round"] == 1 and b[4] == last, "timeline")
        if b[1] == 2:
            require(t == active and row["input"] == [
                "".join(m["Keys"] for m in spec["moves"] if m["Side"] == seat and m["From"] <= t <= m["To"])
                for seat in (1, 2)], "input")
            active += 1
        else:
            require(t == -1, "round")
        rng = [e for e in pre + events if e[0] == "dep" and e[4] == "rng"]
        end = one(events, "endSeed")[1]
        d10.d8.verify_draws(last, [e[-1] for e in rng], end)
        streams.append([last, end, [e[1:4] + [e[-1]] for e in rng]])
        last = end
        hid, _, new = d10.birth_step(row, actor, orders, live, value)
        if new:
            births.append([tick, hid])
        value = row["vars"][0].get("27")
        changes, parent = d10.children_step(row, actor, live, child, parent)
        if changes:
            writes.append([t, changes])
        if t == first:
            verify_route(row, actor, route, case, changes)
        if select(events, "S", -1, route):
            selections.append(t)
        if t >= 0 and (b[2] or b[3]):
            require(t >= 52 and row["p1"][:5] == [1100, 13, False, True, 0] and
                    not select(events, "P", 1100), "root advanced inside stop")
            freezes.append([t, b[2], b[3]])
        if contact:
            require(not select(events, "impact") and not select(events, "shotBorn") and
                    not select(events, "effectBorn", 1100) and not select(events, "soundCall") and
                    not select(events, "eligible", peer), "repeat after first contact")
            if t == landed+1:
                require(row["p2"][11:13] == [contact[14]-contact[11], 30], "post-contact life or meter")
        elif t >= first:
            passed = d10.body_step(row, body, route, actor)
            rows.append(shot_step(row, actor, peer, side, body, passed))
            boxes = get_one(events, "boxes", peer)
            if boxes:
                require([b[0] for b in boxes[9]] == [reviewed["hitBox"]], "projectile AIR changed")
                if case in ("parent", "near"):
                    require([b[0] for b in boxes[15]] == reviewed["peerNeutralBoxes"], "peer AIR changed")
            if passed == [2, 3, 4]:
                launch = one(events, "shotBorn")
                draw = one(events, "dep", -2, orders[-2][32], actor, "rng")
                ratio = d10.d8.bounded(draw[-1], 95, 105)
                require(one(events, "V", -2, orders[-2][32], actor, actor, "set", "v", 50)[8:] ==
                        [ratio, True] and select(events, "V", 1100, body[2])[2][8] == ratio,
                        "damage not from the current shared draw")
            contact = get_one(events, "impact")
            if contact:
                landed = t
                guard = contact[6] == 2
                require(launch and contact[11] == launch[23+int(guard)] and contact[13] == (10 if guard else 12)
                        and row["p2"][:3] == [150 if guard else 5000, 0, False] and
                        row["p2"][11:13] == [contact[14], 15], "impact damage, pending state or stop")
                spark = one(events, "effectBorn", 0, "")
                require(spark[8] == (8052 if guard else 8003), "impact spark")
                ordered(events, one(events, "overlap", peer), spark, contact)
        else:
            require(not any(select(events, *prefix) for prefix in (
                ("P", 1100), ("shotBorn",), ("projectile",), ("effectBorn", 1100), ("soundCall",))),
                "early entry or launch")
    require(tick+1-active == 385 and active == spec["stop"]+1 and births == [[0, 10000], [29, 31250]], "births or final tick")
    require(selections == ([] if case == "late" else [first]), "route drift")
    expected = [[t, 59-t, 0] if case == "pause" else [t, 0, 59-t] for t in range(52, 59)]
    require(freezes == (expected if case in ("pause", "super") else []), "wrong pause type or length")
    summary = verify_window(rows, case)
    path = dest / f"{case}{side}.json"
    path.write_bytes(encode(rows))
    return dict(case=case, seat=side, frames=tick+1, activeStart=tick+1-active,
                selections=selections, frozenTicks=len(freezes), ratio=ratio, damage=contact[11] if contact else None,
                writes=digest(writes), stream=digest(streams),
                draws=sum(len(s[2]) for s in streams), projection=digest(rows),
                coreSha256=digest([r for r in rows if 39 <= r["t"] <= 58])
                if case in ("parent", "late") else None, **summary)


def publish(args):
    from reversal_source import review
    from command_helper_birth import verify_common

    out, dest = args.capture.resolve(), args.dest.resolve()
    require((ROOT / "build").resolve() in out.parents and
            dest != ROOT and (ROOT not in dest.parents or (ROOT / "build").resolve() in dest.parents),
            "private capture and projections required")
    dest.mkdir(parents=True, exist_ok=True)
    sample, _ = capture.birth.modules(out)
    engine = out / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"] and
            all(sample.sha(engine / "src" / k) == v for k, v in proof["observedSources"].items()),
            "engine or observer drift")
    verify_common(out)
    sources = json.loads((out / "sources.json").read_bytes())
    actor = json.loads((d10.DOC / "slice.json").read_bytes())
    reviewed = json.loads((DOC / "shot.json").read_bytes())
    for label, archive_digest in [(capture.birth.probe.ACTOR, actor["actorSha256"]),
                          (capture.birth.probe.COUNTER, reviewed["counterSha256"])]:
        item = sources[label]
        require(item["archive"] == archive_digest and item["entry"] == label+"/"+item["inputs"]["DEF"] and
                sample.sha(engine / "chars" / item["entry"]) == item["definition"], "staged identity")
    require(sources["control"] == {"entry": "control/peer.def"}, "unexpected control")
    orders = review(args.archives)["orders"]
    results = []
    for case in capture.CASES:
        pair = [verify_trial(sample, out, case, side, orders, dest) for side in (1, 2)]
        require(all(pair[0][k] == pair[1][k] for k in ("projection", "writes", "ratio", "damage")),
                f"physical seat drift in {case}")
        results.extend(pair)
        print(case, "both seats", pair[0]["frames"], pair[0]["projection"], flush=True)
    receipt = dict(pin=PIN, go=proof["go"], observer=proof["observedSources"], seed=191702,
                   d10MatchingFrames=441*4, results=results, dependencyClosed=False, finalLinked=False)
    text = json.dumps(receipt, indent=2) + "\n"
    (dest / "native.json").write_text(text, encoding="ascii", newline="\n")
    if args.check:
        require(text == (DOC / "native.json").read_text("ascii"), "native receipt drift")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", type=Path, nargs=5, required=True)
    parser.add_argument("--capture", type=Path, required=True)
    parser.add_argument("--dest", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    publish(parser.parse_args())
