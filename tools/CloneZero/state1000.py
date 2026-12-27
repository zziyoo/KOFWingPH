"""Capture and verify Clone Zero State 1000. Use only an isolated R19T runtime."""
import argparse
import csv
import io
import hashlib
import json
import os
import subprocess
from pathlib import Path

import native_compare as native
import native_probe

DOC = native.ROOT / "docs/clone-zero-import"
OUT = native.ROOT / "build/state1000"
CUTS = [*range(25, 40), 48, 49, 55, 56, 57, 88, 89, 102, 103, 106, 107, 125, 126, 155, 156]
KINDS = ("hit", "stand", "crouch", "whiff")
TICKS = [27, 29, 31, 33, 35, 38]


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def motion(seat, direction):
    forward = "right" if direction == 1 else "left"
    return [native.press(["down"], 8, 2, seat),
            native.press(["down", forward], 10, 2, seat),
            native.press([forward, "x"], 12, 2, seat)]


def scenarios():
    for seat, direction in [(0, 1), (1, -1), (0, -1), (1, 1)]:
        for mode in KINDS:
            xs = [-70 * direction, (160 if mode == "whiff" else -30) * direction]
            forward = "right" if direction == 1 else "left"
            windows = motion(seat, direction)
            if mode in ("stand", "crouch"):
                guard = [forward] + (["down"] if mode == "crouch" else [])
                windows.append(native.press(guard, 14, 85, 1-seat))
            name = f"cz1000_p{seat+1}_{forward}_{mode}"
            yield name, seat, direction, mode, (xs[::-1] if seat else xs), windows


def payload(name, mode, windows):
    return dict(name=name, seed=1337, maxFrames=335 if mode == "hit" else 225,
                inputs=windows, assertInputs=[], suppressAi=True, p1Power=0)


def run(runtime, spec, stage, folder, restore):
    name = spec["name"]
    folder.mkdir(parents=True, exist_ok=True)
    scenario = folder / (name + ".scenario.json")
    trace = folder / (name + ".ndjson")
    log = folder / (name + ".stderr.log")
    scenario.write_text(json.dumps(spec), encoding="utf-8")
    trace.unlink(missing_ok=True)
    env = dict(os.environ, R19T_TRACE=str(trace), R19T_SCENARIO=str(scenario),
               CZ_RESTORE=str(int(restore)))
    env["PATH"] = native_probe.DLL_DIR + os.pathsep + env.get("PATH", "")
    argv = [str(runtime / "Observed.exe"), "-p1", native.P1, "-p2", native.P2,
            "-s", stage, "-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound"]
    print(name, "restore" if restore else "continuous", flush=True)
    with log.open("wb") as err:
        result = subprocess.run(argv, cwd=runtime, env=env, stdout=subprocess.DEVNULL,
                                stderr=err, timeout=360)
    require(result.returncode == 0 and trace.exists(), f"engine failed, see {log}")


def gate(spec, restore=False):
    name = spec["name"]
    folder = OUT / ("restore" if restore else "normal") / name
    log = folder / (name + ".stderr.log")
    raw, result = native.gate_trace(name, folder / (name + ".ndjson"), log,
                                    folder / (name + ".scenario.json"), spec)
    require(not result["errors"], (name, result["errors"]))
    start = result["done"]["rs2FirstFrame"]
    require(start == 123, (name, start))
    cuts = [int(line.split()[-1]) for line in log.read_text(errors="replace").splitlines()
            if line.startswith("CZ_RESTORED ")]
    expected = [t for t in CUTS if t + start < spec["maxFrames"]] if restore else []
    require(cuts == expected, (name, cuts, expected))
    require(all(r["seq"] == i for i, r in enumerate(raw, 1)), (name, "sequence"))
    return [r for r in raw if r["frame"] >= start], result["traceSha256"], cuts


def root(r, seat):
    return next(a for a in r["actors"] if a["role"] == "root" and a["p"] == seat + 1)


def select(rows, phase):
    return [r for r in rows if r["rec"] == "trace" and r["phase"] == phase]


def events(rows, kind):
    return [r for r in rows if r.get("kind") == kind]


def validate(rows, seat, direction, mode):
    """Check the collision, pending damage and settlement clocks separately."""
    frames = select(rows, "before-command")
    first = frames[0]["frame"]
    require(first == 123 and len(frames) == (212 if mode == "hit" else 102), "frame range")
    for phase in ("before-command", "after-collision", "after-globalTick", "end"):
        require([r["frame"] - first for r in select(rows, phase)] == list(range(len(frames))), phase)
    a = [root(r, seat) for r in frames]
    b = [root(r, 1-seat) for r in frames]
    attacker, target = a[0]["id"], b[0]["id"]
    require(attacker != target and a[13]["f"] == direction, "seat or facing")
    require([i for i, x in enumerate(a) if x["st"] == 1000] == list(range(13, 89)), "entry/exit")
    require(a[88]["ctrl"] and a[89]["st"] == 0, "attacker release")
    whiff = mode == "whiff"
    hit = mode == "hit"
    release = {"hit": 103, "stand": 56, "crouch": 57, "whiff": 0}[mode]
    damage = [83, 42, 21, 7, 7, 7] if hit else [28, 14, 7, 3, 3, 3]
    for t, (x, y) in enumerate(zip(a, b)):
        n = 0 if whiff else sum(t >= tick for tick in TICKS)
        expected = (1500, 208 * int(t >= 13) + n * 232, 1500 - sum(damage[:n]), 20 * n)
        require((x["lf"], x["pw"], y["lf"], y["pw"]) == expected, ("settlement", t, expected))
        require(x["v9"] == int(hit and 38 <= t < 104), ("var9", t))
        held = 26 <= t < 156 if hit else (26 <= t < release and t != 36)
        require((x["targets"] or []) == ([target] if held else []), ("target list", t))
        if whiff:
            require(x["contact"] == [0, 0, 0] and y["st"] == 0 and y["ctrl"], ("whiff", t))
        if 13 <= t < 89:
            require(x["edge"] == ([20, 0] if t < 18 else [0, 0]), ("Width", t))
            require(x["tm"] == t-12 and x["v5"] == 0 and x["fv1"] == 1, ("context", t))
            require(x["v6"] == min(5, n) and x["fv2"] == max(1, 12 >> min(n, 5)), ("decay", t))
            require(x["gd"][0] == (150 if t < 49 else 0), ("AttackDist", t))
            require(any(h["not"] for h in x["hitby"]) == (t < 34), ("NotHitBy", t))
    creates = [e for e in events(rows, "helper_create") if e["helper"]["st"] == 9000]
    require(len(creates) == 1 and creates[0]["frame"] == first+25, "Helper creation")
    helper = creates[0]["helper"]
    hid = helper["id"]
    require(creates[0]["actor"]["id"] == helper["parentId"] == attacker and
            hid not in (attacker, target) and helper["h"] == 0, "Helper identity")
    require(not any(e["to"] == 9001 for e in events(rows, "state_change")), "unexpected 9001")
    for t, r in enumerate(frames):
        hs = [h for h in r["actors"] if h["role"] == "helper" and
              (h["st"] in (9000, 9001) or h["id"] == hid)]
        require(len(hs) == int(26 <= t < 49), ("Helper lifetime", t))
        if hs:
            h = hs[0]
            require((h["h"], h["an"], h["x"], h["y"]) == (0, 9000, a[t]["x"], 0),
                    ("Helper position", t))
            require(any(v["flag"] == 18695 and not v["not"] for v in h["hitby"]), ("HitBy", t))
            require((h["id"], h["p"], h["parentId"], h["st"], h["tm"], h["f"]) ==
                    (hid, seat+1, attacker, 9000, t-25, direction), ("Helper clock", t))
    lifecycle = [e for e in rows if e.get("kind") in ("destroyself_call", "char_remove")
                 and e["actor"]["id"] == hid]
    require([(e["frame"]-first, e["kind"], e["phase"]) for e in lifecycle] ==
            [(48, "destroyself_call", "actionRun"), (48, "char_remove", "after-actionFinish")]
            and lifecycle[0]["accepted"] and lifecycle[0]["self"], "Helper destruction")
    routes = [(e["frame"]-first, e["to"]) for e in events(rows, "state_change")
              if e["actor"]["id"] == target and e["to"] in (1005, 1006, 1007)]
    expected = {"hit": [(37, 1005)], "stand": [(37, 1006)],
                "crouch": [(37, 1007), (38, 1006)], "whiff": []}
    require(routes == expected[mode], ("TargetState", routes))
    if hit:
        require(not b[182]["ctrl"] and b[183]["ctrl"] and b[183]["st"] == 0, "wake control")
        for t, st in [(38, 1005), (103, 5100), (107, 5101), (126, 5110), (156, 5120)]:
            require(b[t-1]["st"] != st == b[t]["st"], ("landing", t))
    if not whiff:
        for t in range(38, release):
            state = 1005 if hit else 1007 if mode == "crouch" and t == 38 else 1006
            require((b[t]["owner"], b[t]["st"], b[t]["ctrl"]) == (seat+1, state, False),
                    ("foreign state", t))
        require(b[release]["owner"] == 2-seat and (hit or b[release]["ctrl"]), "SelfState")
    return frames, hid


def check_hitdefs(rows, frames, seat, mode):
    a = [root(r, seat) for r in frames]
    b = [root(r, 1-seat) for r in frames]
    first = frames[0]["frame"]
    attacks = select(rows, "after-charUpdate")
    collisions = select(rows, "after-collision")
    require(len(attacks) == len(frames), "charUpdate count")
    whiff = mode == "whiff"
    definitions = []
    for i, tick in enumerate(TICKS):
        hid = 1000+i
        x = root(attacks[tick-2], seat)
        pending = a[tick-1]
        victim = b[tick-1]
        require(attacks[tick-2]["frame"] == first+tick-2 and x["hid"] == hid and
                a[tick-2]["hid"] != hid and x["ae"] == i+8, ("activation", hid))
        base = 12 if whiff else max(1, 12 >> i)
        pair = ((base * 1000 + 144)//145, (base * 333 + 144)//145)
        for sample in (x, pending, a[tick]):
            require((sample["hid"], sample["hd"], sample["hgd"]) == (hid, *pair),
                    ("latched damage", hid))
        hd = x["def"]
        require(hd == dict(attr=513, hitflag=23, guardflag=3, priority=7, trade=0,
                           hitPause=[0, 1], guardPause=[0, 1], get=[232, 232], give=[20, 20],
                           ground=[0, 0, 0], guard=[-12, 0, 0], air=[-1, -4, 0],
                           groundHit=19, airHit=60, airFall=1, guardCtrl=19, guardSlide=19,
                           yaccel=0.48 if i == 2 else 0.55, fall=i == 5,
                           noChain=1005 if i == 5 else -1, p2Facing=int(i == 5)), ("HitDef", hid, hd))
        definitions.append(dict(id=hid, rel=tick-2, element=x["ae"], damage=pair, **hd))
        if whiff:
            continue
        require(pending["contact"] == ([1, 1, 0] if mode == "hit" else [1, 0, 1])
                and pending["targets"] == [victim["id"]] and victim["received"] == hid
                and victim["sh"] == 1 and root(collisions[tick-2], 1-seat)["sh"] == 1,
                ("contact", hid))
        runs = {r["run"]: r for r in rows if r["frame"] == first+tick-1
                and r["phase"] == "after-actionRun" and r["rec"] == "trace"}
        attack = runs[f"p{seat+1}/R#{x['id']}"]
        defense = runs[f"p{2-seat}/R#{victim['id']}"]
        require(attack["seq"] < defense["seq"] and root(attack, 1-seat)["lf"] == victim["lf"],
                ("damage before defender", hid))
        require(root(attack, seat)["pw"] == a[tick]["pw"] and
                root(attack, seat)["v6"] == min(i+1, 5) and
                root(defense, 1-seat)["lf"] == b[tick]["lf"], ("controller timing", hid))
        if i == 5:
            require(root(attack, 1-seat)["st"] == b[tick]["st"] and
                    root(attack, 1-seat)["sh"] == 1, "redirect before shake expires")
    return definitions


def timeline(frames, seat, helper_id):
    for t, r in enumerate(frames):
        a, b = root(r, seat), root(r, 1-seat)
        h = next((x for x in r["actors"] if x["id"] == helper_id), None)
        yield [t, a["id"], a["st"], a["tm"], a["ae"], a["f"], a["x"], int(a["ctrl"]),
               a["edge"][0], a["gd"][0], int(any(v["not"] for v in a["hitby"])),
               a["v5"], a["fv1"], a["v6"], a["fv2"], a["v9"], a["hid"], a["hd"], a["hgd"],
               *a["contact"], (a["targets"] or [""])[0], a["pw"],
               b["id"], b["received"], b["owner"], b["st"], b["tm"], b["an"], b["ae"],
               b["f"], b["x"], b["y"], *b["vel"], b["sh"], int(b["ctrl"]), b["lf"], b["pw"],
               *([h["id"], h["parentId"], h["h"], h["st"], h["tm"], h["ae"], h["at"],
                  h["f"], h["x"], h["y"]] if h else [""] * 10)]


HEADER = ("rel aId aState aTime aElem aFacing aX aCtrl edge dist notHitBy v5 fv1 v6 fv2 v9 "
          "hitDef damage guardDamage contact hit guarded target aPower bId received stateOwner "
          "bState bTime bAnim bElem bFacing bX bY bVx bVy shake bCtrl bLife bPower "
          "entity parent helperId hState hTime hElem hAnimTime hFacing hX hY").split()


def compare_restore(normal, replay):
    # Go Clone materializes nil target slices. Keep every other field, phase and event exact.
    require(len(normal) == len(replay), "restore length")
    for x, y in zip(normal, replay):
        for row in (x, y):
            for a in row.get("actors", []):
                if a["targets"] is None:
                    a["targets"] = []
        require(x == y, ("restore mismatch", x["frame"]-123, x.get("phase"), x["seq"]))


# JSON-normalized records between the start/done envelopes of the original 220/300-frame
# probes. Remove only the additional snapshot fields before comparing to those records.
HISTORY = {
    "hit": "a0a27d7a9adcc5d8ce0fbf5dd303e413205bbeec1a570521cc7a907db986c135",
    "stand": "1cb391e745c8318e70c30fb9e33451dbfd12e8233858b57c22de3406d43fa05b",
    "crouch": "a88cc315b1a78b71b2a0f5cda2acb15e21fa17004eb273f3d2dd4a1f8bc81017",
    "whiff": "b6fcbf0eb11cf6cfee325a7fa96f5c1a3252fc58769d3d6cdc38ad3f46647c93",
}


def historical_digest(path, mode):
    digest = hashlib.sha256()
    extra = "targets received contact v6 fv2 edge vel hid def owner".split()
    with path.open(encoding="utf-8") as stream:
        for line in stream:
            r = json.loads(line)
            if r["frame"] >= (300 if mode == "hit" else 220):
                break
            if r["rec"] == "start":
                continue
            for actor in r.get("actors", []) + ([r["helper"]] if "helper" in r else []):
                for key in extra:
                    actor.pop(key, None)
            digest.update((json.dumps(r, separators=(",", ":")) + "\n").encode())
    return digest.hexdigest()


def mirror(row, seat, direction):
    # Screen X and facing change sign. Vel X is local. Preserve the unsimplified CSV too.
    fields = dict(zip(HEADER, row, strict=True))
    for key in ("aFacing", "aX", "bFacing", "bX", "hFacing", "hX"):
        if fields[key] != "":
            fields[key] *= direction
    actor = fields["aId"]
    for key in ("aId", "bId", "parent", "target"):
        if fields[key] != "":
            fields[key] = "attacker" if fields[key] == actor else "defender"
    fields["stateOwner"] = "attacker" if fields["stateOwner"] == seat+1 else "defender"
    # Turning before the motion shifts the idle loop, including the first shake sample.
    if fields["bAnim"] == 0:
        del fields["bElem"]
    return fields


def verify_source(runtime, raw):
    probe = Path(__file__).parent / "probe"
    pin = json.loads((probe / "pinned-source.json").read_text())
    old = json.loads((DOC / "native-probe.json").read_text(encoding="utf-8"))["gate"]
    native.RUNTIME, native.RUNTIME_CHAR, native.RAW = runtime, runtime / "chars/clonezero", raw
    native.verify_runtime_source()
    require(native.raw_source_hash() == old["rawSourceHash"], "raw source")
    sources = {**pin["pinnedSourceSha256"], **pin["patchedSourceSha256"],
               "r19t_probe.go": "0e29370c43916a1b93cfcc70f87aa28b1fa15f6a3b44c33defbfea02569e544b"}
    for filename, expected in sources.items():
        require(native.sha256_file(runtime / "src" / filename) == expected, filename)
    return dict(upstream=pin["upstream"]["commit"], raw=old["rawSourceHash"],
                sources=sources, patch=hashlib.sha256((probe / "state1000.patch").read_text().encode()).hexdigest(),
                observedExe=native.sha256_file(runtime / "Observed.exe"))


def clashes(capture, writer):
    results = []
    for direction, side in ((1, "right"), (-1, "left")):
        name = "cz1000_clash_" + side
        xs = [-70 * direction, -30 * direction]
        stage, stage_sha = native.ensure_stage(*xs, 0, 0, True, 0, True)
        spec = payload(name, "clash", motion(0, direction) + motion(1, -direction))
        if capture:
            run(native.RUNTIME, spec, stage, OUT / "normal" / name, False)
        rows, digest, _ = gate(spec)
        frames = select(rows, "before-command")
        require([root(frames[0], seat)["x"] for seat in (0, 1)] == xs, ("stage", name))
        created = [e for e in events(rows, "helper_create") if e["helper"]["st"] == 9000]
        require(len(created) == 2, "clash helpers")
        ids = []
        for seat in (0, 1):
            a = [root(r, seat) for r in frames]
            target = root(frames[0], 1-seat)["id"]
            require(a[13]["f"] == direction * (1-2*seat) and a[13]["st"] == 1000, name)
            e, = [x for x in created if x["actor"]["id"] == a[0]["id"]]
            hid = e["helper"]["id"]
            ids.append(hid)
            require(e["frame"]-frames[0]["frame"] == 25 and e["helper"]["parentId"] == a[0]["id"], "clash parent")
            require(all(not x["targets"] for x in a[:34]), "early trade")
            for i, tick in enumerate(TICKS[:5]):
                x = a[tick-1]
                require((x["hid"], x["v5"], x["v6"], x["fv2"], x["hd"], x["hgd"]) ==
                        (1000+i, 8, 0, 20, 138, 46), ("counter", name, tick))
                require(x["def"]["priority"] == 7 and x["def"]["trade"] == 0, "7,Hit")
            require(a[34]["st"] == 5000 and a[34]["targets"] == [target] and
                    a[34]["received"] == 1004 and a[34]["contact"] == [1, 1, 0], "trade")
            for t, x in enumerate(a):
                require(x["hid"] != 1005 and x["v9"] == 0, ("unexpected finisher", name, t))
                require(x["lf"] == (1500 if t < 35 else 1362) and
                        x["pw"] == (0 if t < 13 else 208 if t < 35 else 460), ("trade cost", t))
                hs = [h for h in frames[t]["actors"] if h["id"] == hid]
                require(len(hs) == int(26 <= t < 35), ("clash helper", t))
                if hs:
                    require(hs[0]["st"] == 9000 and hs[0]["parentId"] == x["id"], "parent")
            for kind in ("destroyself_call", "char_remove"):
                event, = [v for v in events(rows, kind) if v["actor"]["id"] == hid]
                require(event["frame"]-frames[0]["frame"] == 34, kind)
                if kind == "destroyself_call":
                    require(event["accepted"] and event["self"], "clash DestroySelf")
            for row in timeline(frames, seat, hid):
                writer.writerow([f"{name}/p{seat+1}", *row])
        require(len(set(ids)) == 2, "independent helpers")
        print(name, len(frames), "OK", flush=True)
        results.append(dict(scenario=spec, startX=xs, stageSha256=stage_sha, traceSha256=digest,
                            frames=len(frames), helperEntities=ids))
    return results


def collect(capture):
    output = io.StringIO()
    csv_out = csv.writer(output, lineterminator="\n")
    csv_out.writerow(["case", *HEADER])
    reference = {}
    cases = []
    hitdefs = {}
    for name, seat, direction, mode, xs, windows in scenarios():
        spec = payload(name, mode, windows)
        stage, stage_sha = native.ensure_stage(*xs, 0, 0, True, 0, True)
        if capture:
            run(native.RUNTIME, spec, stage, OUT / "normal" / name, False)
        rows, digest, _ = gate(spec)
        frames, hid = validate(rows, seat, direction, mode)
        require([root(frames[0], i)["x"] for i in (0, 1)] == xs, ("stage start", name))
        defs = check_hitdefs(rows, frames, seat, mode)
        group = "whiff" if mode == "whiff" else "contact"
        require(hitdefs.setdefault(group, defs) == defs, ("HitDef mismatch", name))
        record = dict(scenario=spec, startX=xs, stageSha256=stage_sha, traceSha256=digest,
                      frames=len(frames), helperEntity=hid)
        comparable = []
        for row in timeline(frames, seat, hid):
            csv_out.writerow([name, *row])
            if row[0] >= 13:
                comparable.append(mirror(row, seat, direction))
        require(reference.setdefault(mode, comparable) == comparable, ("mirror", name))
        if seat == 0 and direction == 1:
            history = historical_digest(OUT / "normal" / name / (name + ".ndjson"), mode)
            require(history == HISTORY[mode], ("historical drift", name, history))
            if capture:
                run(native.RUNTIME, spec, stage, OUT / "restore" / name, True)
            replay, replay_digest, cuts = gate(spec, True)
            compare_restore(rows, replay)
            record.update(restoreSha256=replay_digest, restoredAt=cuts, recordsCompared=len(rows),
                          historicalProjection=history)
            del replay
        cases.append(record)
        print(name, len(frames), "OK", flush=True)
        del rows
    trades = clashes(capture, csv_out)
    return output.getvalue(), dict(rs2FirstFrame=123, hitDefs=hitdefs, cases=cases, clashes=trades)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--runtime", type=Path, default=native.ROOT / "build/ik")
    parser.add_argument("--raw", type=Path, default=native.RAW)
    parser.add_argument("--capture", action="store_true", help="replace local traces in build/state1000")
    parser.add_argument("--write", action="store_true", help="update tracked evidence after validation")
    args = parser.parse_args()
    provenance = verify_source(args.runtime.resolve(), args.raw.resolve())
    frames, metadata = collect(args.capture)
    metadata["csvSha256"] = hashlib.sha256(frames.encode()).hexdigest()
    summary = json.dumps(dict(provenance=provenance, **metadata), indent=2) + "\n"
    for suffix, data in (("csv", frames), ("json", summary)):
        path = DOC / ("state1000." + suffix)
        if args.write:
            path.write_text(data, encoding="utf-8", newline="\n")
        else:
            require(path.read_text(encoding="utf-8") == data, f"evidence drift: {path.name}")


if __name__ == "__main__":
    main()
