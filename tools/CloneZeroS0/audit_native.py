"""Validate private Ikemen S0 captures. Only digests and selected observations are exported."""

from argparse import ArgumentParser
from bisect import bisect_right
from collections import Counter
from dataclasses import dataclass, field
import gzip
from hashlib import sha256
from itertools import accumulate
import json
from pathlib import Path
from zipfile import ZipFile

from build import HERE, PIN, check_space, digest
import history
from native import MODES
from source import SLOTS, load_source

COMMON = dict(FUNC="functions", ACTION="action", DEMO="demo", DIZZY="dizzy",
              GUARD="guardbreak", SCORE="score", SYSTEM="system", TAG="tag", TRAIN="training")
BUTTONS = "UDLRabcxyzsdwm"


def check(ok, label):
    if not ok:
        raise ValueError(f"S0 native mismatch at {label}")


def sha(data):
    return sha256(data).hexdigest()


def provenance(out, archive, src):
    """Verify raw installed files. H's git export may differ only in line endings."""
    meta = json.loads((out / "observer.json").read_bytes())
    check(meta["pin"] == src.receipt["engine"] == PIN and meta["fixtureCommit"] == history.H, "revision")
    check(meta["binary"] == digest(out / "S0.exe"), "observer binary")
    check(meta["hooks"] == {k: digest(HERE / k) for k in
                            ("build.py", "observe.go.txt", "fixtures/probe.go.txt")}, "observer hooks")
    with ZipFile(archive) as z:
        definition, = [k for k in z.namelist() if k.lower().endswith(".def")]
        base = definition.split("/")[0] + "/"
        files = {"DEF": Path(definition).name}
        for line in src.members["DEF"].splitlines():
            key, _, value = line.partition(";")[0].partition("=")
            if key.strip().upper() in {*SLOTS, "SPRITE", "SOUND", "PAL1", "PAL2"}:
                files[key.strip().upper()] = value.strip()
        zero = out / "chars/zero"
        check({p.relative_to(zero).as_posix() for p in zero.rglob("*") if p.is_file()}
              == set(files.values()), "staged member set")
        for name in files.values():
            check((zero / name).read_bytes() == z.read(base + name), "staged member bytes")

    h = history.manifest()
    fixtures = out / "tools/R19E/root_schedule/fixture"

    def fixture(name):
        data = (fixtures / name).read_bytes()
        check(sha(data.replace(b"\r\n", b"\n")) == h["fixture"][name], name)
        return data

    staged = {"chars/control/" + k: fixture(k) for k in ("peer.def", "peer.cns", "peer.cmd", "contact.air")}
    staged.update({"data/" + k: fixture(k) for k in ("round.def", "blank.def")})
    staged["stages/gap.def"] = fixture("empty.def.in").replace(b"{right}", b"-28")
    staged["data/clock.def"] = fixture("round.def").replace(b"ctrl.time = 4", b"ctrl.time = 5")
    staged["chars/control/special.def"] = fixture("peer.def").replace(b'"Peer"', b'"Maxima"', 1)
    for name, data in staged.items():
        check((out / name).read_bytes() == data, name)
    common, converted = {}, []
    for role, stem in COMMON.items():
        data = (out / "data" / (stem + ".zss")).read_bytes()
        common[role] = sha(data)
        if common[role] != h["common"][role]:
            check(sha(data.replace(b"\r\n", b"\n")) == h["common"][role], role)
            converted.append(role)
    meta.update(archiveSha256=src.receipt["archiveSha256"], definitionSha256=src.receipt["definitionSha256"],
                commonRawSha256=common, commonComparedToHAfterCRLFtoLF=converted,
                stageSha256={name: sha(data) for name, data in staged.items()})
    return meta, {k: Path(v).name for k, v in files.items()}


def preambles(src, files, common):
    """Two legal interleavings. Every observed registration, including losers, must match."""
    variants = {}
    for order in src.receipt["checkedStateOrders"]:
        rows = [["load", "air", files["ANIM"], SLOTS["ANIM"][1]],
                ["load", "commands", files["CMD"], SLOTS["CMD"][1]]]
        seen = set()
        for role in order:
            rows.append(["load", "state", files[role], SLOTS[role][1]])
            for number, line in src.receipt["headersBySlot"][role].items():
                rows.append(["def", files[role], int(number), line, number not in seen])
                seen.add(number)
        rows.extend(["load", "state", stem + ".zss", common[role]] for role, stem in COMMON.items())
        check(len(rows) == 150 and len(seen) == 131, "133 headers, 17 loads")
        variants[order[0]] = [json.dumps(row, separators=(",", ":")).encode("ascii") + b"\n" for row in rows]
    return variants


def streams(lines, variants, restore):
    header = lines[:150]
    first = next((name for name, candidate in variants.items() if header == candidate), None)
    check(first is not None, "load order, member bytes or registration")
    runtime = []
    it = iter(lines[150:])
    for line in it:
        check(not line.startswith(b'["restored",'), "unexpected restore")
        runtime.append(line)
        if restore and line.startswith(b'["end",'):
            check(next(it, None) == line.replace(b'["end",', b'["restored",', 1), "restore payload")
    return first, runtime


@dataclass
class Frame:
    pre: list
    end: list = field(default_factory=list)
    root: list = field(default_factory=list)
    keys: list = field(default_factory=lambda: ["", ""])


def parse(runtime, mode, seat, files):
    names = {"chars/zero/" + files[k]: k for k in ("ST", "ST0", "ST1", "ST2", "STCOMMON", "CMD")}
    names["chars/control/peer.cns"] = "PEER"
    resets = [["reset", 1, 1, [0, 0], 0]]
    if mode == "restart":
        resets.append(["reset", 2, 1, [0, 0], 0])
    if mode == "round":
        resets.append(["reset", 2, 2, [1, 1], -166])
    epochs, active = [], None
    for j, raw in enumerate(runtime):
        r = json.loads(raw)
        if r[0] == "reset":
            check(active is None and len(epochs) < len(resets) and r == resets[len(epochs)], "round reset")
            epochs.append([])
        elif r[0] == "player":
            check(j == 1 and r == ["player", seat, seat, 1, 0, 40, True], "seat / human / pal / persist")
        else:
            check(epochs and j >= 2 and r[1:3] == [len(epochs), len(epochs[-1])], "epoch or frame")
            if r[0] == "pre":
                check(active is None and len(r) == 17, "duplicate pre")
                active = Frame(r)
                continue
            check(active is not None, "outside action")
            if r[0] == "end":
                check(len(r) == 17 and r[3] == active.pre[3], "end")
                active.end = r
                epochs[-1].append(active)
                active = None
            elif r[0] == "pad":
                check(r[3] in (0, 1) and not active.keys[r[3]] and len(r[4]) == 14 and any(r[4]), "pad")
                active.keys[r[3]] = "".join(key for key, down in zip(BUTTONS, r[4]) if down)
            else:
                check(r[0] == "event" and len(r) == 6, "unrecognized runtime row")
                if r[3] == 0:
                    path, sep, suffix = r[4].partition("@")
                    site = names[path] + "@" + suffix if sep else path
                    active.root.append((site, r[5]))
    check(active is None and len(epochs) == len(resets) and all(epochs), "incomplete capture")
    return epochs


def root_sites(i, live, special, later, exit_frame):
    if special and i == 0:
        return ("ST1@25:changeState request anim init ST@149:assertSpecial ST@160:changeState "
                "request anim init ST@206:assertSpecial").split()
    sites = [] if live else ["ST1@51:assertSpecial"]
    sites += "ST1@56:assertSpecial ST1@62:assertSpecial ST1@80:varSet ST1@86:defenceMulSet ST1@241:varSet ST1@274:varSet".split()
    if not live:
        sites += ["ST1@388:varSet", "ST1@422:varSet", "ST1@449:varSet"]
    sites.append("ST1@707:stopSnd")
    if i == int(special):
        sites.append("ST1@743:helper")
    if i == 0:
        sites.append("init")
        if not later:
            sites += ("STCOMMON@2459:helper STCOMMON@2474:varRangeSet STCOMMON@2479:varRangeSet "
                      "STCOMMON@2484:changeState request anim init").split()
    if later:
        if live:
            sites += ["init", "STCOMMON@22:velSet", "STCOMMON@27:velSet"]
        return sites
    if i <= exit_frame:
        sites.append("ST@206:assertSpecial" if special else "ST@149:assertSpecial")
        if i == (103 if special else 5):
            sites.append("ST@212:playSnd" if special else "ST@155:playSnd")
    if i == exit_frame:
        sites.append("ST@217:changeState" if special else "ST@193:changeState")
        sites += ["request", "init", "STCOMMON@16:changeAnim", "anim", "STCOMMON@22:velSet"]
    if i >= exit_frame:
        sites.append("STCOMMON@27:velSet")
    return sites


def air_edges(src):
    return {n: list(accumulate((x["time"] for x in src.action(n)["frames"]), initial=0))
            for n in (0, 190, 191)}


def air(edges, anim, tick):
    starts = edges[anim]
    position = tick % starts[-1]
    element = bisect_right(starts, position)
    # Ikemen wraps curelem before the next draw and keeps AnimTime zero at the seam.
    draw = bisect_right(starts, max(0, tick - 1) % starts[-1])
    return [anim, element, position - starts[element-1], tick - starts[-1]], draw


def opening(frames, mode, seat, later, edges):
    special = mode == "special"
    intro = 191 if special else 190
    exit_frame = edges[intro][-1]
    ctrl_time = 5 if mode == "clock" else 4
    released = 29 if later else exit_frame + 1
    fight = released + ctrl_time + 2
    face = 1 - 2 * seat
    root = {"8": 1, "9": 0, "12": 0, "13": 0, "14": 0}
    if later:
        root.update({"2": 0, "5": 0, "10": 0})
    check(len(frames) > fight and not frames[0].pre[10], "opening length or helper leak")
    check(frames[0].pre[8:10] == [root if later else {}, {}], "entry bank")
    for i, frame in enumerate(frames[:fight + 1]):
        pre, end = frame.pre, frame.end
        live = i == fight
        phase = 2 if live else int(i >= 29)
        timer = ctrl_time + 1 + max(0, 29 - i) if i <= released else min(ctrl_time, fight - i)
        check(pre[3:6] == end[3:6] == [1 + int(later), phase, timer], (i, "round clock"))
        check(not pre[15] and end[15] == (not later and i <= exit_frame), (i, "intro flag"))
        for offset, snap in enumerate((pre, end)):
            tick = i + offset
            if later:
                state, age = (0, offset) if live else (5900, tick)
                anim, elapsed = 0, tick
            elif tick == 0:
                state, age, anim, elapsed = 5900, 0, 0, 0
            elif tick <= exit_frame:
                state, age, anim, elapsed = intro, tick, intro, tick
            else:
                state, age, anim, elapsed = 0, tick - exit_frame, 0, tick - exit_frame
            clock, draw = air(edges, anim, elapsed)
            point = snap[6]
            check(point[:4] == [state, age, live, face] and point[8:10] == [seat, seat]
                  and point[12] == (offset == 0 and (not i or later and live)), (i, "state / ctrl / owner"))
            check(point[4:8] == clock and point[10] == draw, (i, "AIR clock"))
            check(snap[11:15] == [1500, 974 if later else 0, [-60 + seat*32, 0, 0], [0, 0, 0]]
                  and snap[16][3] == -face, (i, "opening geometry"))
        if i:
            check(frames[i-1].end[7:11] == pre[7:11], (i, "actor/seed carry"))
        expected_seed = pre[7] if special and not i else pre[7] * 16807 % 2147483647
        check(end[7] == expected_seed, (i, "random draws"))
        check(end[8:10] == ([root, {"1": 1}] if later or i else [{}, {}]), (i, "sparse bank"))
        helpers = [8000] if later or special else [8000, 20000]
        if special and not i:
            helpers = []
        check([helper[0] for helper in end[10]] == helpers, (i, "helper set"))
        for actor, _, point, ints, floats in end[10]:
            check(point[:5] == [actor, i + 1 - int(special), False, face, 8500 if actor == 8000 else 9999]
                  and not ints and not floats, (i, "helper clock"))
        check([name for name, _ in frame.root] == root_sites(i, live, special, later, exit_frame),
              (i, "ordered root sites"))
        if not i:
            changes = [(site, pt[0], pt[4]) for site, pt in frame.root if site in ("init", "request", "anim")]
            expected = [] if special else [("init", 5900, 0)]
            if not later:
                expected.extend([("request", 190, 0), ("anim", 190, 190), ("init", 190, 190)])
            if special:
                expected.extend([("request", 191, 190), ("anim", 191, 191), ("init", 191, 191)])
            check(changes == expected, "first action selections")
        if not later and i == exit_frame:
            inherited = dict(frame.root)["STCOMMON@16:changeAnim"]
            check(inherited[:3] == [0, 0, False] and inherited[4:8] == [intro, 1, 0, 0],
                  "inherited AIR before ChangeAnim")
    return fight


def compare_h(frames, mode):
    """Only P1 has same-seat H data. Stop immediately before any different physical input."""
    run = "Z-" + mode
    rows = history.for_run("intro-Z", history.metadata(run)["intro"], 1)
    rows += [x for x in history.table("frames-Z") if x["run"] == run]
    n = {"round": 580, "foreign": 184, "start": 364}[mode]
    bank = {}
    for i, (f, row) in enumerate(zip(frames[:n], rows[:n], strict=True)):
        before, after = f.pre[6], f.end[6]
        check(history.numbers(row, "f", "r", "rs", "before", "state", "time", "ctrl", "owner",
                              "anim", "elem", "animTime") ==
              (i, f.pre[3], f.pre[4], before[0], *before[:3], before[8], before[4], before[5], before[7]),
              (run, i, "H pre"))
        check([row["k1"], row["k2"]] == f.keys and
              tuple(float(row[k]) for k in ("end", "endTime", "endCtrl", "face", "pending", "life", "power", "x", "y", "p2"))
              == (*after[:4], after[12], *f.end[11:13], *f.end[13][:2], f.end[16][0]), (run, i, "H end / pad"))
        for key, snap in (("atStart", f.pre), ("atEnd", f.end)):
            for cell in filter(None, row[key].split("|")):
                name, value = cell.split("=")
                if name[0] not in ("v", "f"):
                    continue
                if value == "_":
                    bank.pop(name)
                else:
                    bank[name] = float(value)
            observed = {prefix + k: v for prefix, cells in zip("vf", snap[8:10]) for k, v in cells.items()}
            check(observed == bank, (run, i, key))
    if mode == "round":
        check(rows[n]["k1"] == "x" and rows[n]["end"] == "205"
              and frames[n].keys == ["", ""] and frames[n].end[6][0] == 0, "second-round input control")
    return n


def controls(mode, seat, epochs):
    first = epochs[0]
    check(first[0].pre[7] == 191702, "initial seed")
    pressed = [(epoch, i, p ^ seat, key) for epoch, frames in enumerate(epochs)
               for i, f in enumerate(frames) for p, key in enumerate(f.keys) if key]
    expected = {"start": [(0, 131, 0, "s")],
                "foreign": [(0, 131, 1, "y"), (0, 134, 0, "x"), (0, 145, 0, "x")],
                "round": [(0, 131, 0, "x")] + [(0, i, 1, "z") for i in range(183, 537, 54)]}
    check(pressed == expected.get(mode, []), "physical buttons")
    if mode == "restart":
        reset = epochs[1]
        check(first[-1].end[7] == reset[0].pre[7] == 899748832, "F4 seed continuity")
        for i, frame in enumerate(first):
            check(frame.end[7] == frame.pre[7] * 16807 % 2147483647, (i, "F4 draw"))
            if i < len(reset):
                check(frame.end[7] != reset[i].end[7] and frame.root == reset[i].root
                      and frame.end[3:7] == reset[i].end[3:7] and frame.end[8:] == reset[i].end[8:],
                      (i, "F4 fresh opening"))
    if mode == "round":
        pre, end = epochs[1][0].pre, first[-1].end
        check(end[11] == 0 and end[6][0] == 5150 and end[7:9] == pre[7:9]
              and end[9] == {"1": 1} and pre[9] == {}, "round KO / persistence")
    if mode == "start":
        check("CMD@1086:changeState" in dict(first[131].root) and "ST@287:changeState" in dict(first[158].root)
              and [i for i, f in enumerate(first) if f.end[6][0] == 195] == list(range(131, 158)), "Start 195")
    if mode == "foreign":
        check([i for i, f in enumerate(first) if f.pre[6][8] != seat] == list(range(132, 141)), "borrow")
        for i in range(131, 141):
            frame = first[i]
            check(frame.end[6][8:10] == [seat if i == 140 else 1-seat, seat]
                  and frame.end[6][0] == (0 if i == 140 else 780), (i, "borrowed state vs AIR"))
            expected_v10 = None if not seat and i == 131 else i - 130 + seat
            check(frame.end[8].get("10") == expected_v10, (i, "v10"))
        check("PEER@140:selfState" in dict(first[140].root), "return")


def compare_pair(lines, variants, mode, seat, files, edges):
    plain, runtime = streams(lines[0], variants, False)
    restored, other = streams(lines[1], variants, True)
    check(runtime == other, (mode, seat, "runtime bytes"))
    epochs = parse(runtime, mode, seat, files)
    lengths = {"restart": [202, 134], "round": [537, 46], "clock": [135],
               "special": [232], "start": [364], "foreign": [184]}
    check(list(map(len, epochs)) == lengths[mode], "capture extent")
    fights = [opening(frames, mode, seat, mode == "round" and i == 1, edges)
              for i, frames in enumerate(epochs)]
    controls(mode, seat, epochs)
    count = sum(map(len, epochs))
    pair = dict(firstSlots=[plain, restored], frames=count, firstCtrl=fights,
                runtimeBytes=sum(map(len, runtime)), runtimeSha256=sha(b"".join(runtime)),
                jsonlSha256=[sha(b"".join(trace)) for trace in lines])
    if seat == 0 and mode in ("start", "foreign", "round"):
        pair["HFrames"] = compare_h([f for epoch in epochs for f in epoch], mode)
    return pair


def environment(out, archive):
    check_space(out)
    src = load_source(archive)
    meta, names = provenance(out, archive, src)
    return meta, preambles(src, names, meta["commonRawSha256"]), names, air_edges(src)


def captures(out, mode, seat):
    pairs = []
    for restore in (0, 1):
        with gzip.open(out / f"{mode}-{seat}-{restore}.gz", "rb") as stream:
            pairs.append(stream.readlines())
    return pairs


def audit(out, archive):
    meta, variants, names, edges = environment(out, archive)
    history.audit()
    pairs = {}
    for mode in MODES:
        for seat in (0, 1):
            lines = captures(out, mode, seat)
            pairs[f"{mode}-P{seat+1}"] = compare_pair(lines, variants, mode, seat, names, edges)
    frames = sum(p["frames"] for p in pairs.values())
    return {
        "observer": meta,
        "compiler": {
            "loadSequence": ["ANIM", "CMD commands", "ST + ST0 (either order)", "ST1", "ST2",
                             "CMD states", "STCOMMON", *COMMON],
            "firstSlotCounts": dict(sorted(Counter(s for p in pairs.values() for s in p["firstSlots"]).items())),
            "headersPerRun": 133, "installed": 131, "suppressed": ["STCOMMON@1223", "STCOMMON@1240"],
        },
        "opening": {
            "faceP1P2": [1, -1], "firstRoundState1": 29,
            "ordinary": {"f0": ["STCOMMON@2484", 190], "f116": ["ST@193", 0, "STCOMMON@16"],
                         "firstCtrl": 123, "time": 7, "elem": 2, "animTime": -96},
            "restart": {"resetFlagFrom": 133, "framesBeforeReset": 202, "roundNo": 1,
                        "firstSeeds": [191702, 899748832], "sameRootEventsThrough": 133},
            "round2": {"absoluteStart": 537, "firstCtrl": 35, "absoluteFirstCtrl": 572,
                       "stateBeforeCtrl": 5900, "atCtrl": 0, "time": 0, "elem": 8, "animTime": -68},
            "clock": {"ctrlTime": 5, "exit190": 116, "firstCtrl": 124},
            "special": {"f0": ["ST1@25", 190, "ST@160", 191], "f214": ["ST@217", 0, "STCOMMON@16"],
                        "firstCtrl": 221, "first8000": 1, "has20000": False},
            "start": {"t8": ["CMD@1086", 195], "t35": ["ST@287", 0]},
            "foreign": {"t8": 780, "t17": ["PEER@140", 0], "endV10P1P2": {"t8": [None, 2], "t17": [10, 11]}},
        },
        "H": {
            "commit": history.H, "seat": "P1", "frames": sum(p.get("HFrames", 0) for p in pairs.values()),
            "columns": "f r rs k1 k2 before state time ctrl owner anim elem animTime end endTime endCtrl face pending life power x y p2 and sparse v/f at both phases",
            "firstDifferentInput": {"run": "Z-round", "f": 580, "H": "x -> 205", "here": "idle -> 0"},
        },
        "comparison": {
            "order": ["ordinary", "save/load each action"],
            "runtime": "Raw JSONL after the verified load/def rows. Every extra restored row must match the preceding end payload byte for byte.",
            "scope": "Observer outputs only. Save pool memory and rendered frames were not serialized.",
            "sessions": 2 * len(pairs), "endRestoredPairs": frames, "pairedRuntimeFrames": frames,
            "rawRuntimeBytesPerArm": sum(p["runtimeBytes"] for p in pairs.values()),
            "pairsWithDifferentFirstSlot": sum(len(set(p["firstSlots"])) == 2 for p in pairs.values()),
        },
        "pairs": pairs,
    }


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--check", type=Path, help="verify the very same captures, including their compile order")
    args = parser.parse_args()
    receipt = audit(args.out, args.archive)
    if args.check:
        check(receipt == json.loads(args.check.read_bytes()), "saved native summary")
        print("All 12 pairs and the saved capture receipt passed")
    else:
        print(json.dumps(receipt, indent=2))
