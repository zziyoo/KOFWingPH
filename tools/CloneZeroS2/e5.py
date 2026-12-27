"""Audit the historical 236A contract against the authorized source, offline.

Only read Git blobs. No checkout, imports from the old branch, runtime image
or replay input. The output is a receipt for this check, never a move permit.
"""
import argparse
import csv
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path, PureWindowsPath
import re
import subprocess
import sys
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from CloneZeroS0.source import ARCHIVE, ENGINE, load_source, require
from mugen_importer.state200 import collision_boxes

E5 = "2e9e83406b8bd69fa7ef22ecfd5eac4c9868ed8e"
ENVELOPE = "3c6c44d1cc34edede33fe962924353fd21656554ef15ecf7aaca31c2a5fa9502"
RECEIPT = ROOT / "docs/clone-zero-s2/e5.json"
PATHS = {
    "fighter": "data/fighters/r17/CloneZero2000.json",
    "route": "tools/CloneZero/State1000Route/route.json",
    "settlement": "tools/CloneZero/State1000Route/settlement.json",
    "reflection": "tests/BattleCore.Tests/Fixtures/ReflectionSource.json",
    "joint": "docs/clone-zero-import/state1000-joint.json",
    "controls": "docs/clone-zero-import/state1000-route.json",
    "strikes": "docs/clone-zero-import/state1000.json",
    "samples": "docs/clone-zero-import/state1000.csv",
    "returns": "docs/clone-zero-import/state9001-native.json",
    "loader": "core/BattleCore/Data/FighterDataLoader.HiddenSequence.cs",
}


def history():
    blobs = {key: subprocess.check_output(
        ["git", "--no-replace-objects", "--no-lazy-fetch", "cat-file", "blob", f"{E5}:{path}"],
        cwd=ROOT) for key, path in PATHS.items()}
    data = {k: b if k in ("samples", "loader") else json.loads(b) for k, b in blobs.items()}
    return data, {k: sha256(v).hexdigest() for k, v in blobs.items()}


def original(archive):
    # E5 hashed the unpacked members in Windows path order. Never unpack here.
    raw = Path(archive).read_bytes()
    require(sha256(raw).hexdigest() == ARCHIVE, "unexpected archive")
    with ZipFile(BytesIO(raw)) as z:
        files = {p.encode("cp437").decode("gbk", "replace"): p
                 for p in z.namelist() if not p.endswith("/")}
        require(len(files) == 45, "E5 member count")
        rows = []
        for name in sorted(files, key=PureWindowsPath):
            content = z.read(files[name])
            rows.append(f"{name}:{len(content)}:{sha256(content).hexdigest()}")
    return sha256("\n".join(rows).encode()).hexdigest()


def ast(node):
    """Compact S0 expression trees without losing trigger grouping or offsets."""
    op, kind = node["value"], node["kind"]
    if kind == "number":
        return float(op)
    if not node["args"]:
        return op
    if kind == "legacy-animelem":
        op = "elem" + op
    if kind == "redirect":
        op = "redirect"
    return op, *map(ast, node["args"])


def expr(c, key):
    node, = [e["ast"] for e in c["expressions"] if e["field"] == key]
    return ast(node)


def chain(op, tree):
    if isinstance(tree, tuple) and tree[0] == op:
        return chain(op, tree[1]) + chain(op, tree[2])
    return [tree]


def durations(z, anim):
    return [f["time"] for f in z.action(anim)["frames"]]


def check_route(z, route):
    cmd, = [dict(c["entries"]) for c in z.ir["commands"] if c["line"] == 259]
    definition, move = route["command"], route["move"]
    require([k.strip() for k in cmd["command"].split(",")] == ["~D", "DF", "F", "x"]
            and definition["directions"] == ["Down", "DownForward", "Forward"]
            and definition["buttons"] == ["LightPunch"]
            and definition["commandId"] == move["commandId"] == "236A"
            and int(cmd["time"]) == definition["maxSequenceFrames"] == 10
            and int(cmd["buffer.time"]) == 10 and definition["bufferLifetimeFrames"] == 9,
            "236A input or buffer")
    order = z.state(-1)["controllers"][:8]
    require([expr(c, "value") for c in order] == [2100, 2000, 1500, 1400, 1300, 1200, 1100, 1000]
            and all(c["type"] == "changestate" for c in order)
            and order[-1]["line"] == 653, "CMD priority")
    op, gates, choices = ast(order[-1]["condition"])
    require(op == "&&" and chain("&&", gates) == [
        ("||", ("=", "command", cmd["name"].strip('"')), ("=", ("var", 2), 8)),
        ("=", "roundstate", 2), ("!=", "statetype", "A"), ("=", "numproj", 0),
        ("!", ("var", 59))] and move["requiresNoActiveProjectiles"], "CMD guards")
    alternatives = chain("||", choices)
    require(alternatives[:2] == ["ctrl", ("=[]", "stateno", 100, 101)], "CMD entry")
    windows = {}
    for clause in alternatives[2:]:
        _, state, (_, contact, (_, (_, _, start), stop)) = clause
        number = int(state[2])
        require(clause == ("&&", ("=", "stateno", number),
                ("||", ("=[]", "movecontact", 1, contact[3]),
                 ("&&", ("&&", ("!", "movecontact"), ("elem>=", start[1], 0)),
                  ("elem<", stop[1], 0)))), "cancel gate")
        times = durations(z, int(dict(z.state(number)["entries"])["anim"]))
        windows[str(number)] = [contact[3], sum(times[:int(start[1])-1]), sum(times[:int(stop[1])-1])-1]
    require(len(alternatives) == 16 and windows == route["cancelWindows"], "cancel windows")


def controllers(z, state, kind):
    return [c for c in z.state(state)["controllers"] if c["type"] == kind]


def box(raw):
    (left, top, right, bottom), = raw
    return [left, right, -bottom, -top]


def damage(base, numerators, denominator):
    return ("redirect", *(("ceil", ("/", ("*", base, n), denominator)) for n in numerators))


def check_strikes(z, data):
    rules, move = data["settlement"], data["route"]["move"]
    state = z.state(1000)
    head = dict(state["entries"])
    times = durations(z, int(head["anim"]))
    require((state["file"], state["line"]) == ("ST", 3175)
            and int(head["poweradd"]) == move["powerGainOnStart"] == 208
            and times == rules["action"]["durations"]
            and sum(times) == sum(move[k] for k in ("startupFrames", "activeFrames", "recoveryFrames")) == 76,
            "1000 clock")
    d = rules["damage"]
    init, scale, floor = controllers(z, 1000, "varset")
    formula = ("floor", ("*", ("+", d["base"], ("var", 5)), ("**", 0.5, ("var", 6))))
    require(expr(init, "var(6)") == 0 and ast(init["condition"]) == ("=", "time", 0)
            and expr(scale, "fvar(2)") == formula and expr(floor, "fvar(2)") == d["minimum"]
            and ast(scale["condition"]) == (">=", formula, d["minimum"])
            and ast(floor["condition"]) == ("<", formula, d["minimum"]), "damage scale")
    adds = controllers(z, 1000, "varadd")
    hits = controllers(z, 1000, "hitdef")
    require(len(adds) == 5 and len(hits) == len(rules["segments"]) == 6, "strike count")
    boxes = collision_boxes(z.action(1000), 1)
    strike = box(boxes[7])
    samples = data["strikes"]["hitDefs"]
    for i, (c, seg) in enumerate(zip(hits, rules["segments"])):
        ident, element, offset = seg["id"], seg["element"], seg["offset"]
        tick = sum(times[:element-1]) + offset
        f = dict(c["entries"])
        require(int(f["id"]) == ident == 1000+i and seg["increment"] == (i < 5)
                and ast(c["condition"]) == ("&&", ("!", ("var", 9)), ("elem=", element, offset))
                and tick == (13, 15, 17, 19, 21, 24)[i] and box(boxes[element-1]) == strike,
                "HitDef activation")
        if i < 5:
            require(ast(adds[i]["condition"]) == ("&&", ("numtarget", ident), "movecontact")
                    and expr(adds[i], "var(6)") == 1 and expr(adds[i], "persistent") == 0,
                    "contact increment")
        common = {**rules["common"], **seg.get("override", {})}
        require(expr(c, "damage") == damage(("*", ("fvar", 2), ("fvar", 1)), d["numerators"], d["denominator"])
                and list(map(int, f["getpower"].split(","))) == common["get"]
                and list(map(int, f["givepower"].split(","))) == common["give"]
                and float(f["yaccel"]) == common["yaccel"]
                and int(f.get("nochainid", -1)) == common["noChain"]
                and int(f.get("p2facing", 0)) == common["p2Facing"]
                and int(f.get("fall", 0)) == common["fall"], "strike payload")
        for kind, count in (("contact", i), ("whiff", 0)):
            # The historical controls start at var(5)=0 and fvar(1)=1.
            base = max(d["minimum"], d["base"] >> count)
            amounts = [-(-base*n // d["denominator"]) for n in d["numerators"]]
            require(samples[kind][i] == dict(common, id=ident, rel=12+tick, element=element,
                                             damage=amounts), "historical HitDef")
    return strike


def check_redirects(z, link):
    targets = controllers(z, 1000, "targetstate")
    require(len(targets) == 3 and not any(collision_boxes(z.action(link["hit"]), 2)),
            "borrowed hurt boxes")
    for c, (posture, number) in zip(targets, [(None, link["hit"]), *link["guard"].items()]):
        gates = [("numtarget", link["targetId"])]
        if posture:
            gates.append(("=", ("redirect", "target", "statetype"), posture))
            require(durations(z, number) == link["guardDurations"], "guard animation")
        gates.extend(["moveguarded" if posture else "movehit", ("!=", ("redirect", "target", "stateno"), number)])
        anim, = controllers(z, number, "changeanim2")
        leave, = controllers(z, number, "selfstate")
        require(expr(c, "id") == link["targetId"] and expr(c, "value") == expr(anim, "value") == number
                and chain("&&", ast(c["condition"])) == gates
                and expr(leave, "value") == (0 if posture else 5100), "borrowed state")


def scalar(x):
    require(x["denominator"] == 1, "fractional coordinate")
    return x["numerator"]


def bounds(rect):
    return [scalar(rect[k]) for k in ("minX", "maxX", "minY", "maxY")]


def check_helper(z, reflection):
    p, = reflection["moves"][0]["projectiles"]
    h = p["reflectionHelper"]
    birth, = controllers(z, 1000, "helper")
    require(birth["line"] == 3525 and ast(birth["condition"]) == ("elem=", 8, 0)
            and expr(birth, "stateno") == 9000 and "id" not in dict(birth["entries"])
            and expr(birth, "keyctrl") == 0, "helper identity")
    for no, line in ((9000, 1155), (9001, 1189)):
        s = z.state(no)
        require((s["file"], s["line"]) == ("ST0", line) and dict(s["entries"])["anim"] == "9000",
                "helper AIR")
    by, override, expiry = z.state(9000)["controllers"]
    require([by["type"], override["type"], expiry["type"]] == ["hitby", "hitoverride", "destroyself"]
            and dict(by["entries"])["value"].replace(" ", "") == dict(override["entries"])["attr"] == "SCA,AP"
            and expr(by, "time") == expr(override, "time") == 2
            and expr(override, "ignorehitpause") == 1 and expr(override, "stateno") == 9001,
            "AP override")
    require(chain("||", ast(expiry["condition"])) == [
        ("=", "animtime", 0), ("redirect", "parent", ("elem=", 19, 0)),
        ("=", ("redirect", "parent", "movetype"), "H"),
        ("!=", ("redirect", "parent", "stateno"), 1000), ("=", ("numprojid", 9000), 1)],
        "sensor expiry")
    native = [box(b) for b, ticks in zip(collision_boxes(z.action(9000), 2), durations(z, 9000))
              for _ in range(ticks)]
    fixture = [bounds(b) for row in h["sensorTimeline"] for b, in [row["boxes"]] for _ in range(row["frames"])]
    require(native == fixture and len(native) == h["listeningFrames"] == sum(durations(z, 1000)[7:18]),
            "sensor geometry")
    transient = z.state(5000)["controllers"][0]
    require(z.state(5000)["file"] == "STCOMMON" and transient["type"] == "destroyself"
            and ast(transient["condition"]) == "ishelper", "transient 5000")
    immune, fire, end = z.state(9001)["controllers"]
    require([immune["type"], fire["type"], end["type"]] == ["nothitby", "projectile", "destroyself"]
            and ast(fire["condition"]) == ("=", "time", 0)
            and ast(end["condition"]) == ("=", "time", h["returnFrames"]), "return lifetime")
    fields = dict(fire["entries"])
    span, = p["timeline"]["hitSpans"]
    base = ("*", ("+", span["dynamicDamage"]["normalBase"], ("redirect", "parent", ("var", 5))),
            ("redirect", "parent", ("fvar", 1)))
    require(fields["attr"] == "S,SP" and fields["projid"] == fields["projanim"] == p["projectileTypeId"]
            and fields["projhitanim"] == "9002" and p["timeline"]["latchesDynamicDamageAtSpawn"]
            and list(map(int, fields["velocity"].split(","))) == [scalar(p["speedX"]), scalar(p["speedY"])]
            and list(map(int, fields["offset"].split(","))) == [scalar(p["hit"]["offsetForward"]),
                                                              -scalar(p["hit"]["offsetUp"])]
            and all(box(b) == bounds(span["localHitbox"]) for b in collision_boxes(z.action(9001), 1))
            and expr(fire, "damage") == damage(base, [1000, 100], 145), "return payload")


def compact(value):
    return json.dumps(value, ensure_ascii=False, separators=(",", ":")).encode()


def check_envelope(data, strike):
    parts = {k: data[k] for k in ("fighter", "route", "settlement", "reflection")}
    parts["strikeBox"] = strike
    pins = dict(re.findall(r'Verified\("(\w+)", "([a-f0-9]{64})"\)', data["loader"].decode()))
    require(pins == {k: sha256(compact(v)).hexdigest() for k, v in parts.items()}, "E5 loader pins")
    body = compact(dict(hidden=True, optIn="ground-reflection-v1", **parts)) + b"\n"
    require(sha256(body).hexdigest() == ENVELOPE, "E5 envelope")


def check_controls(data):
    cases = data["controls"] + data["joint"]["controls"]
    results = {c["scenario"]["name"]: c["changes"][-1][:3] for c in cases}
    require(len(results) == len(cases) == 24, "route case count")
    for prefix in ("cz_route_", "mirror_"):
        for suffix, outcome in (("6x", [13, 260, 0]), ("23x", [13, 400, 0]),
                                ("hit", [56, 1000, 333]), ("six_cancel", [56, 265, 125])):
            require(results[prefix + suffix] == outcome, "route exclusion or cancel")
    require(results["cz_route_late8"] == [21, 1000, 208] and results["cz_route_late9"] == [22, 260, 0]
            and results["cz_route_block"] == results["mirror_guard215"] == [44, 1000, 333],
            "route boundary")
    for name, dest in (("26x", 260), ("36x", 260), ("623x", 1200), ("236y", 1100),
                       ("236a", 1400), ("236b", 1400)):
        require(results["cz_route_" + name][1] == dest, "other command")


def check_contacts(data):
    samples = data["samples"]
    require(sha256(samples).hexdigest() == data["strikes"]["csvSha256"], "E5 sample binding")
    rows = {}
    for row in csv.DictReader(samples.decode().splitlines()):
        rows.setdefault(row["case"], []).append(row)
    amounts = tuple(map(sum, zip(*(hit["damage"] for hit in data["strikes"]["hitDefs"]["contact"]))))
    require(amounts == (167, 58), "six contacts")
    for seat in (1, 2):
        for side in ("left", "right"):
            for kind, borrowed, total in (("hit", 1005, amounts[0]), ("stand", 1006, amounts[1]),
                                          ("crouch", 1007, amounts[1]), ("whiff", 0, 0)):
                case = rows[f"cz1000_p{seat}_{side}_{kind}"]
                at = case[38]
                require(int(at["bState"]) == borrowed and int(at["stateOwner"]) == (seat if total else 3-seat)
                        and at["hState"] == "9000" and case[48]["hState"] == "9000" and not case[49]["hState"]
                        and int(case[-1]["stateOwner"]) == 3-seat and case[-1]["bState"] == "0"
                        and int(at["bLife"]) == int(case[-1]["bLife"]) == 1500-total,
                        "1000 historical settlement")


def check_joint(data):
    joint = data["joint"]
    require([c["seat"] for c in joint["cases"]] == [0, 1], "joint seats")
    for c in joint["cases"]:
        seat = c["seat"]
        forward = "left" if seat else "right"
        keys = [["down"], ["down", forward], [forward, "x"]]
        require(c["scenario"]["inputs"] == [dict(seat=seat, startRS2=8+2*i, lenRS2=2, buttons=b)
                                             for i, b in enumerate(keys)], "mirrored 236A")
        frames = [dict(zip(joint["fields"], r, strict=True)) for r in c["frames"]]
        require(len(frames) == len(c["projectiles"]) == 212 and len(set(c["cuts"])) == 30
                and c["changes"] == [[25, 0, 9000], [37, 9000, 5000], [37, 5000, 9001]]
                and frames[13]["aState"] == 1000 and frames[13]["aPower"] == 208, "joint timeline")
        for hit in data["strikes"]["hitDefs"]["contact"]:
            i = hit["rel"] + 1
            before, after = frames[i:i+2]
            require(before["contact"] == 1 and before["received"] == before["hitDef"] == hit["id"]
                    and before["bLife"] - after["bLife"] == hit["damage"][0]
                    and after["aPower"] - before["aPower"] == hit["get"][0]
                    and after["bPower"] - before["bPower"] == hit["give"][0], "joint settlement")
        require(frames[38]["bLife"] == 1333 and frames[38]["aPower"] == 1600
                and frames[38]["bPower"] == 120 and frames[38]["stateOwner"] == seat+1
                and frames[103]["stateOwner"] == 2-seat
                and [frames[i]["bState"] for i in (37, 38, 103, 107, 156, 183)] ==
                [5000, 1005, 5100, 5101, 5120, 0], "joint ownership")
        for i, (frame, projectile) in enumerate(zip(frames, c["projectiles"])):
            helper = (9000, i-25) if 26 <= i <= 37 else (9001, i-38) if 38 <= i <= 41 else ("", "")
            require((frame["hState"], frame["hTime"]) == helper, "helper clock")
            expected = []
            if 21 <= i <= 37:
                expected = [57-seat, 8100, 10, 2*seat-1]
            if 39 <= i <= 57:
                expected = [56+seat, 9001, 12, 1-2*seat]
            require(projectile == expected, "projectile owner or timing")


def check_returns(data):
    cases = data["returns"]["cases"]
    require(len(cases) == 12, "9001 case count")
    for seat in (1, 2):
        for name in ("hit", "pause", "miss", "repeat", "strike", "strike_late"):
            frames = cases[f"{name}_p{seat}"]["frames"]
            hit = name in ("hit", "pause", "repeat")
            at = 49 if name == "pause" else 45
            require(len(frames) == 107 and all(row[5][6:8] == ([889, 20] if hit and i >= at else [1000, 0])
                                                for i, row in enumerate(frames)), "9001 debit")
            expected = 1457 if name in ("repeat", "strike_late") else 1500
            require(frames[-1][4][6:8] == [expected, 208], "second attack or late strike")


def audit(archive):
    z = load_source(archive)
    raw = original(archive)
    data, hashes = history()
    for key in ("joint", "strikes"):
        origin = data[key]["provenance"]
        require(origin["raw"] == raw and origin["upstream"] == ENGINE, "E5 provenance")
    require(data["returns"]["runtime"]["rawSourceHash"] == raw, "E5 return provenance")
    check_route(z, data["route"])
    check_redirects(z, data["settlement"]["redirect"])
    check_helper(z, data["reflection"])
    check_envelope(data, check_strikes(z, data))
    check_controls(data)
    check_contacts(data)
    check_joint(data)
    check_returns(data)
    return dict(hidden=True, runtimeAdmitted=False, e5=E5, engine=ENGINE, archiveSha256=ARCHIVE,
                membersSha256=raw, envelopeSha256=ENVELOPE, e5BlobSha256=hashes,
                cancelWindows=len(data["route"]["cancelWindows"]),
                historicalCases=dict(route=len(data["controls"])+len(data["joint"]["controls"]),
                                     strikes=len(data["strikes"]["cases"]), joint=len(data["joint"]["cases"]),
                                     reflection=len(data["returns"]["cases"])))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    args = parser.parse_args()
    receipt = audit(args.archive)
    require(receipt == json.loads(RECEIPT.read_text(encoding="utf8")), "E5 receipt drift")
    print(json.dumps(receipt, sort_keys=True, indent=2))
