"""Verify every observed S1 tick. The public receipt contains no imported image or trace."""
from argparse import ArgumentParser
from collections import Counter
from copy import deepcopy
import gzip
from hashlib import sha256
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from CloneZeroS1.native import (
    CASES, HERE, check, check_build, check_space, digest, mirrored, prepare, s0, verify_base,
)

T0 = 123
ROWS = {"t", "f", "mask", "cmd", "input", "pre", "sites", "phases", "changes", "end", "buffers"}
SNAP = {"Root", "Seed", "Integers", "Floats", "Sys", "Kind", "Motion", "Helpers", "Explods"}
EDGES = {"up", "down", "fwd", "back", "start"}


def line(row):
    return json.dumps(row, sort_keys=True, separators=(",", ":"), allow_nan=False).encode("ascii") + b"\n"


def split(blob, variants):
    rows = blob.splitlines(keepends=True)
    order, = [name for name, header in variants.items() if rows[:150] == header]
    return order, rows[150:]


def checked_rows(ordinary, restored):
    """The two added fields must be exact copies, and all original fields must still match."""
    for i, (plain, loaded) in enumerate(zip(ordinary, restored, strict=True)):
        r = json.loads(plain)
        check(set(r) == ROWS and plain == line(r), f"ordinary JSON at {i}")
        expected = dict(r, restored=r["end"], restoredBuffers=r["buffers"])
        check(loaded == line(expected), f"save / load mismatch or later divergence at {i}")
        yield r


def opening(row, reference, seat):
    f, before, after = row["f"], row["pre"]["Root"], row["end"]["Root"]
    check([before[i] for i in (0, 1, 2, 4, 5, 7)] == list(reference["pre"].values()), "H opening pre")
    # The first controllable tick can legitimately take external input.
    if f < T0:
        check([*after[:3], after[3] * (1 - 2 * seat)] == list(reference["after"].values()), "H opening end")
        path = [int(s.rstrip("?")) for s in reference["path"].split("|") if s[0] not in "is"]
        check([s[1] for s in row["phases"] if not s[0]] == path, "H phase order")


def inputs(row, seat, clocks):
    mask, face = row["mask"], 1 - 2 * seat
    active = [bool(mask & (1 << i)) for i in range(4)]
    left, right = active[2:]
    active += [left if seat else right, right if seat else left, not any(active), bool(mask & 1024)]
    for actor, buf in row["input"].items():
        prev = clocks.get(actor, [0] * 8)
        current = [(max(0, n) + 1 if held else min(0, n) - 1) for n, held in zip(prev, active, strict=True)]
        keys = [True, actor == "0", actor == "0", True]
        check(buf[:11] == [bool(seat), keys, face, *current], "physical and facing-relative key age")
        clocks[actor] = current
    check(row["input"].keys() == row["cmd"].keys(), "command libraries")
    root = row["cmd"]["0"]
    check(sorted(set(root)) == root and all(names == root for names in row["cmd"].values()), "commands")
    return root


def helpers(row, seat, live, commands):
    """The independent command library starts one tick after birth and can disappear mid-tick."""
    f, t, end = row["f"], row["t"], row["end"]
    hit = live and bool(EDGES.intersection(commands))
    controlled = {"0", "20000"} if live and f else {"0"}
    check(set(row["cmd"]) == controlled, "command sampling before destruction")
    expected = [[20000, "ST0@1414", 20000, f, None], [20000, "ST0@1429", 20000, f, -1]]
    check([s for s in row["sites"] if s[0] == 20000] == (expected if hit else []), "helper variable 59")
    live = live and not hit
    check(set(row["buffers"]) == ({"0", "20000"} if live else {"0"}), "end command libraries")
    face = 1 - 2 * seat
    meter = [8000, 58, [8000, f + 1, False, face, 8500, 1, 0, 0, seat, seat, 1, 0, False], {}, {}]
    listener = [20000, 59, [20000, f + 1, False, face, 9999, 1, f + 1, f + 2, seat, seat, 1, 0, False], {}, {}]
    check(end["Helpers"] == ([meter, listener] if live else [meter]), "helper lifecycle and AIR")
    base = 4000 + 100 * seat
    effects = [] if t < 0 else [[base, 58, 1065353216, t + 1], [base + 2, 58, 0, t + 1]]
    check(end["Explods"] == effects, "8000 owner, effects, scale and clock")
    return live


def sites(row, live, source, counts):
    root = [s[1] for s in row["phases"] if not s[0]]
    phases = [[0, n] for n in root] + [[8000, n] for n in (-4, 8000, -10)]
    if live:
        phases.extend([[20000, n] for n in (-4, -1, 20000, -10)])
    landing = row["pre"]["Root"][0] == 50 and row["end"]["Root"][0] == 52
    valid = root[4:] == [50, -10, 52] if landing else (
        len(root) >= 6 and root[-1] == -10 and min(root[4:-1]) >= 0)
    check([s[:2] for s in row["phases"]] == phases and root[:4] == [-4, -3, -2, -1]
          and valid, "state execution order")
    if row["f"] == 0:
        births = [s[1] for s in row["sites"] if source[s[1]][1] == "helper"]
        check(births == ["ST1@743", "STCOMMON@2459"], "helper creation")
    for actor, site, state, time, var59 in row["sites"]:
        owner, _ = source[site]
        check(owner in root if not actor else owner == actor, "site and phase")
        check(owner < 0 or owner == state, "site source")
        counts[owner] += 1


def run(rows, case, seat, source, history, totals):
    keys = CASES[case]
    check(len(rows) == T0 + len(keys), case)
    live, clocks, death = True, {}, None
    for f, row in enumerate(rows):
        t = max(-1, f - T0)
        check((row["f"], row["t"], row["mask"]) == (f, t, mirrored(keys[t], seat) if t >= 0 else 0),
              "physical input schedule")
        pre, end = row["pre"], row["end"]
        check(set(pre) == set(end) == SNAP, "snapshot fields")
        if f:
            previous = rows[f - 1]["end"]
            if f == T0:
                previous = deepcopy(previous)
                previous["Root"][2] = True
            check(line(pre) == line(previous), "continuity")
        else:
            x = 1119748096 if seat else -1027735552
            check(pre["Seed"] == 191702 and pre["Motion"] == [x, 0, 0, 0] and not pre["Helpers"], "start")
        if f <= T0:
            opening(row, history[f], seat)
        for point in (pre["Root"], end["Root"]):
            check(len(point) == 13 and point[3] == 1 - 2 * seat and point[8:10] == [seat, seat], "owner")
        commands = inputs(row, seat, clocks)
        sites(row, live, source, totals)
        was_live = live
        live = helpers(row, seat, live, commands)
        if was_live and not live:
            death = t
    states = [r["end"]["Root"][0] for r in rows[T0:]]
    return dict(frames=len(rows), destroyed=death, states=sorted(set(states)))


def mirror(left, right):
    for a, b in zip(left, right, strict=True):
        check(a["cmd"] == b["cmd"] and a["phases"] == b["phases"], "relative commands and phases")
        for key in ("pre", "end"):
            p, q = a[key], b[key]
            for name in ("Seed", "Integers", "Floats", "Sys", "Kind"):
                check(p[name] == q[name], name)
            check(p["Motion"][0] ^ q["Motion"][0] == -(1 << 31)
                  and p["Motion"][1:] == q["Motion"][1:], "world X and local velocity")
            check(all(p["Root"][i] == q["Root"][i] for i in range(13) if i not in (3, 8, 9)), "mirrored AIR")


def cases_check(current, rows):
    # Intersections are checked at action time, so buffered overrun and stale helper input fail.
    expectations = (
        ("limit", 18, 100, "FF", "CMD@678"), ("late", 19, 20, None, None),
        ("interrupt", 14, 20, None, None), ("retreat", 12, 105, "BB", "CMD@698"),
        ("runjump", 14, 40, "holdup", "CMD@688"), ("start", 8, 195, "start", "CMD@1086"),
        ("long", 12, 40, "longjump", None), ("hop", 37, 52, None, None),
        ("jump", 37, 50, None, None), ("jump", 45, 52, None, None),
    )
    for case, tick, state, cmd, site in expectations:
        if case != current:
            continue
        row = rows[T0 + tick]
        check(row["end"]["Root"][0] == state, case)
        names = row["cmd"]["0"]
        check(cmd in names if cmd else "FF" not in names, case)
        actual = [s[1] for s in row["sites"] if s[1].startswith("CMD@")]
        check(actual == ([site] if site else []), case)


def audit(base, out, archive, repo):
    check_space(out)
    src = s0.load_source(archive)
    s0meta, files = s0.provenance(base, archive, src)
    verify_base(repo, base, out)
    meta = check_build(base, out)
    prepare(base, out, write=False)
    variants = s0.preambles(src, files, s0meta["commonRawSha256"])
    history = s0.history.opening()
    source = {f"{c['file']}@{c['line']}": (s["number"], c["type"])
              for s in src.ir["states"] for c in s["controllers"]}
    counts, orders, receipts = Counter(), Counter(), {}
    sizes = [0, 0]
    for case in CASES:
        streams = []
        for seat in (0, 1):
            edges, loads, hashes = [], [], []
            for restore in (0, 1):
                blob = gzip.decompress((out / f"{case}-{seat}-{restore}.gz").read_bytes())
                first, raw = split(blob, variants)
                orders[first] += 1
                sizes[restore] += sum(map(len, raw))
                edges.append(raw)
                loads.append(first)
                hashes.append(sha256(blob).hexdigest())
            rows = list(checked_rows(*edges))
            streams.append(rows)
            summary = run(rows, case, seat, source, history, counts)
            cases_check(case, rows)
            receipts[f"{case}-{seat}"] = dict(**summary, first=loads, jsonlSha256=hashes,
                                              runtimeSha256=sha256(b"".join(edges[0])).hexdigest())
        mirror(*streams)
    frames = sum(item["frames"] for item in receipts.values())
    counts.setdefault(-3, 0)
    return dict(engine=meta, archiveSha256=src.receipt["archiveSha256"],
                definitionSha256=src.receipt["definitionSha256"], common=s0meta["commonRawSha256"],
                stageSha256=digest(out / "stages/gap.def"), masksSha256=digest(HERE / "cases.json"),
                firstStateSlotCounts=dict(orders), ordinaryFrames=frames, restoredFrames=frames,
                runtimeBytes=sizes, ticksFromFirstCtrlPerSeat=sum(map(len, CASES.values())),
                ordinarySitesByState=dict(sorted(counts.items())),
                runs=receipts)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--repo", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    result = audit(args.base.resolve(), args.out.resolve(), args.archive, args.repo)
    check_space(args.out)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2) + "\n", "ascii", newline="\n")
    print(result["ordinaryFrames"], result["restoredFrames"], result["ordinarySitesByState"])
