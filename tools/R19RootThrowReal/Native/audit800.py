"""Validate privately retained F8 native throw observations and emit numeric receipts."""
import argparse
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import re
import zipfile

from audit_wakeup import check_clock, require, slot
from probe800 import check_exe, pair, plans


def scan(archive):
    # A text census of active lines in the exact archive, not a runtime or
    # reachability claim about every parsed definition.
    sites, reads, commands = [], [], []
    with zipfile.ZipFile(archive) as source:
        for path in source.namelist():
            if not path.lower().endswith((".cmd", ".cns", ".txt", ".def")):
                continue
            state = controller = None
            lines = source.read(path).decode("latin1").replace("\r", "").split("\n")
            for n, raw in enumerate(lines, 1):
                code = raw.partition(";")[0].strip().lower()
                if m := re.match(r"\[statedef\s+(-?\d+)", code):
                    state = int(m[1])
                if code.startswith("[state "):
                    controller = None
                if re.match(r"type\s*=", code):
                    controller = code.partition("=")[2].strip()
                if controller == "hitdef" and re.match(r"attr\s*=", code):
                    attr = re.sub(r"\s", "", code.partition("=")[2])
                    sites.append((state, attr))
                if re.search(r"\bht\b", code):
                    reads.append((state, n, controller))
                if state in (810, 820, 822) and re.search(r"\bcommand\s*[!=]", code):
                    commands.append((state, n))
    throws = [(s, attr) for s, attr in sites if re.search(r"\b[nsh]t\b", attr)]
    require(sorted(throws) == [(800, "s,nt"), (1500, "s,st")] and not commands,
            "unreviewed throw or controller command")
    require(sorted(reads) == [(-2, 735, "playsnd"), (-2, 737, "playsnd"), (5120, 2243, "nothitby")],
            "new HT use")
    return dict(hitDefAttrs=len(sites), throwAttrs=sorted(throws),
                htReferences=sorted(reads), commandsIn810820822=commands)


def schedule(image):
    raw = image.read_bytes()
    root = Path(__file__).resolve().parents[3]
    contract = root / "docs/r19-root-throw-recovery-bind-schedule/receipt.json"
    require(sha256(raw).hexdigest() == json.loads(contract.read_bytes())["imageSha256"],
            "expected the generated F7 normal bind image")
    return {t: (w["X"], w["Y"]) for w in json.loads(raw)["Windows"]
            for t in range(w["Start"], w["End"])}


def audit(rows, spec, expected, slots):
    seat = spec["seat"]
    target = 1 - seat
    first = spec["pads"][1][1]
    events = defaultdict(list)
    ends = {}
    for r in rows:
        events[r[0], r[2]].append(r)
        if r[1] == "end":
            ends[r[0], r[2]] = r
            require(r[28][:3] == [123, 125 + r[0], 126 + r[0]], "engine clock")
    issuer = ends[0, seat][3]
    victim = ends[0, target][3]
    require(issuer != victim and all(r[3] == ends[0, r[2]][3] for r in rows), "unstable root ID")
    require(ends[0, seat][10] == 1500 and ends[0, target][10] == spec.get("life", 1500),
            "lobby life mismatch")
    throw_hits = [r for r in rows if r[1] == "acquire" and r[4] == 800]
    hits = [r[0] for r in throw_hits]
    require([r[0] for r in rows if r[1] == "paid"] == [h+50 for h in hits], "payment count")
    require([r[0] for r in rows if r[1] == "self" and r[4] == 822] == [h+82 for h in hits],
            "return count")
    require(sum(r[1] == "bind" for r in rows) == sum(r[1] == "bound" for r in rows)
            == len(hits) * len(expected), "wrong number of binds")
    shifts = []
    cycles = []
    for hit in throw_hits:
        h = hit[0]
        direction = hit[13]
        require(hit[2:6] == [seat, issuer, 800, seat] and hit[28] == [victim, 129, 1, 0],
                "invalid NT hit receipt")
        if slots:
            require([r[28] for r in events[h, target] if r[1] == "mask-check"]
                    == [[issuer, 129, 1, 800, True]], "missing NT overlap")
        require([(r[4], r[5], r[28]) for r in events[h, target] if r[1] == "p2"]
                == [(820, seat, [issuer, 129, True, 1])]
                and ends[h, seat][4:7] == [810, seat, 0] and ends[h, target][4:7] == [820, seat, 0]
                and ends[h, seat][18] and ends[h, target][18], "pending transfer")
        for local, (x, y) in expected.items():
            t = h + local + 1
            a, b = ends[t, seat], ends[t, target]
            issued, = [r for r in events[t, seat] if r[1] == "bind"]
            applied, = [r for r in events[t, target] if r[1] == "bound"]
            require(issued[4:7] == [810, seat, local] and applied[4:6] == [820, seat]
                    and applied[28] == [issuer, x, y] and applied[14:16] == [issuer, 1]
                    and b[14:16] == [issuer, 0] and a[13] == direction, "bind schedule")
            require(abs(b[11]-a[11]-direction*x) < 0.0001 and b[12] == a[12]+y, "bind position")
            shift = (a[11]-issued[11])*direction
            if shift:
                require(local == 0 and -30.0001 <= shift < 0, "unexpected push")
                shifts.append([t, round(shift, 5)])
        payment, = [r for r in events[h+50, target] if r[1] == "paid"]
        before = ends[h, target][10]
        after = payment[10]
        require(after == {1500: 1313, 1313: 1126, 200: 103, 1: 0}.get(before), "wrong life band")
        require(payment[4:7] == [820, seat, 49] and payment[28][:4] == [issuer, -187, before-after, True]
                and 0 <= after < before and [r[8] for r in events[h+50, seat] if r[1] == "life"] == [14],
                "wrong debit or clock")
        if len(payment) == 29:
            require(payment[28][4:] == [False, 0, 1, 100, 1, 1, 1, 1] and before-after == 187,
                    "unexpected active source bonus or defense")
        require([r[4:7] for r in events[h+82, target] if r[1] == "self"] == [[822, seat, 29]],
                "SelfState origin")
        release = h + (135 if after else 108)
        wake = h + 162 if after else None
        for t in range(h, release + 1):
            a, b = ends[t, seat], ends[t, target]
            own = t >= h+82
            live = t < release
            require(b[10] == (before if t < h+50 else after) and b[5] == (target if own else seat),
                    f"clocked payment or library at {t}")
            require((a[16] or []) == ([victim] if live else []) and
                    (b[26] or []) == ([[issuer, 1]] if live else []), f"relation lifetime at {t}")
        for delay, state in ((1, 820), (53, 822), (82, 5100), (86, 5101), (105, 5110)):
            require(ends[h+delay, target][4:7] == [state, target if delay >= 82 else seat, 1],
                    f"missing state {state}")
        require(ends[release, target][4] == (5120 if after else 5150), "exit state")
        if wake:
            require(ends[wake, target][4:7] == [0, target, 1] and ends[wake, target][19],
                    "ground control")
            if len(hit) == 30:
                # The earlier F7 observer records slots on commit without
                # decrement taps. Do not infer contact from these slots.
                require([ends[t, target][29] for t in range(wake-1, wake+4)] == [
                    [slot(0, 13, 9344), slot(1, 4)], [slot(0, 1), slot(1, 3)],
                    [slot(1, 2)], [slot(1, 1)], []], "rise masks")
            if slots:
                check_clock(events, ends, target, wake)
        else:
            require(not ends[h+50, target][24] and ends[h+51, target][23] == 3 and
                    ends[release+1, target][23] == 4, "death and round transition")
        cycles.append(dict(hit=h, payment=h+50, requested=payment[28][1], actual=before-after,
                           after=after, returned=h+82, released=release, woke=wake))
    gap = abs(ends[first-1, seat][11]-ends[first-1, target][11])
    return dict(ticks=spec["frames"], gapBefore=gap, shifts=shifts, cycles=cycles,
                ntEntries=[[r[0], r[2]] for r in rows if r[1] == "init" and r[4] == 800],
                immune=[r[0] for r in rows if r[1] == "immune" and r[28][1] == 129],
                otherHits=[[r[0], r[2], r[4], r[28][1]] for r in rows
                           if r[1] == "acquire" and r[4] != 800])


def anchors(rows):
    """Compare F4 and F7 at their common taps, ignoring observer-only columns."""
    result = []
    for r in rows:
        if r[1].startswith("mask-"):
            continue
        detail = r[28]
        if r[1] == "paid":
            detail = detail[:4]
        if r[1] in ("end", "loaded"):
            detail = detail[:3]
        row = [*r[:28], detail]
        for i in (16, 26):
            row[i] = row[i] or []
        result.append(row)
    return result


def negative_checks(rows, spec, expected, slots):
    checks = 0
    for tag, column, forged in (("paid", 10, 1), ("bound", 14, -1), ("p2", 5, 1-spec["seat"]),
                                ("acquire", 28, [0, 129, 1, 800]), ("self", 4, 820)):
        changed = list(rows)
        i = next(i for i, r in enumerate(changed) if r[1] == tag)
        changed[i] = list(changed[i])
        changed[i][column] = forged
        try:
            audit(changed, spec, expected, slots)
        except ValueError:
            checks += 1
        else:
            raise ValueError("accepted tampering with "+tag)
    return checks


def check_scenario(name, seat, rows, result):
    hits = [c["hit"] for c in result["cycles"]]
    starts = {"wall": [246], "air": [], "clash": [], "pursue": [51, 216], "outside": []}
    require(hits == starts.get(name, [51]), "wrong NT acquisition in "+name)
    other = {"clash": [[58, 0, 215, 65], [58, 1, 215, 65]],
             "early": [[222, seat, 215, 65]], "outside": [[64, seat, 210, 65]]}
    require(result["otherHits"] == other.get(name, []), "unexpected strike in "+name)
    require(result["immune"] == ([215] if name == "early" else []), "wrong immunity in "+name)
    gap = {"inside": 53.703125, "outside": 56.785156}.get(name, 30)
    require(result["gapBefore"] == gap, "unverified spacing")
    entries = {"air": [[51, seat]], "early": [[51, seat], [215, seat]],
               "clash": [[51, 0], [51, 1]]}
    require(result["ntEntries"] == entries.get(name, [[t, seat] for t in hits]), "wrong command")
    ends = {(r[0], r[2]): r for r in rows if r[1] == "end"}
    if name == "air":
        b = ends[51, 1-seat]
        require(b[4] == 50 and b[12] < 0 and ends[51, seat][27] == 129 and
                ends[52, seat][4] == 215, "air control")
        require(not any(r[0] == 51 and r[1] == "mask-check" for r in rows),
                "air candidate reached the attribute gate")
    if name == "clash":
        require(all(ends[51, s][27] == 129 and ends[52, s][4] == 215 for s in (0, 1)),
                "simultaneous normal throw control")
        if len(ends[51, 0]) == 30:
            gates = [r for r in rows if r[0] == 51 and r[1] == "mask-check"]
            require(sorted(r[2] for r in gates) == [0, 0, 1, 1] and
                    all(r[28] == [ends[51, 1-r[2]][3], 129, 1, 800, True]
                        and not r[29] for r in gates), "unverified simultaneous overlap")
            result["overlappingGateCalls"] = len(gates)
    if name == "wall":
        require(result["shifts"] == [[247, -30]], "wall displacement")
    if name in ("early", "pursue"):
        t = 215 if name == "early" else 216
        a, b = ends[t, seat], ends[t, 1-seat]
        require(abs(a[11]-b[11]) == 30 and a[12] == b[12] == 0, "rethrow spacing")


def project(work, expected, full, archive):
    from batch800 import LONG, check, read
    from dash_boundary import originals
    batch = work / "long"
    require(sha256((batch / "engine/Ikemen_GO.exe").read_bytes()).hexdigest() == LONG,
            "expected F4 long observer")
    originals(archive, batch / "batch")
    streams = read(batch)
    check(streams)
    evidence, controls = {}, {}
    observer = check_exe(work, True)
    for name in ("near", "ko"):
        for seat in (0, 1):
            spec = dict(plans(seat))[name]
            key = f"{name}-{seat}"
            originals(archive, work / f"{key}-0")
            rows = pair(work, name, spec, control=True)
            result = audit(rows, spec, expected, False)
            check_scenario(name, seat, rows, result)
            result["sha256"] = sha256((work / f"{key}-0/trace.jsonl").read_bytes()).hexdigest()
            controls[key] = result
    for name, _ in plans(0):
        for seat in (0, 1):
            spec = dict(plans(seat))[name]
            key = f"{name}-{seat}"
            if "life" in spec:
                continue
            raw, rows = streams[f"{key}-0"]
            restored = streams[f"{key}-1"][0]
            result = audit(rows, spec, expected, False)
            check_scenario(name, seat, rows, result)
            result["loadedRoots"] = 2 * (spec["frames"]-1)
            if name == "near":
                reference = pair(work, name, spec, control=True)
                require(anchors(reference) == anchors(rows), "independent opening")
                result["corruptionsRefused"] = negative_checks(rows, spec, expected, False)
            if name == "break":
                baseline = streams[f"near-{seat}-0"][1]
                require(rows == [r for r in baseline if r[0] < spec["frames"]],
                        "next-tick escape attempt changed outcome")
            result["pairSha256"] = sha256(raw + restored).hexdigest()
            evidence[key] = result
    extra = work / "verified"
    final = check_exe(extra)
    fresh = {}
    for seat in (0, 1):
        for name, spec in plans(seat):
            if not full and name not in ("near", "ko", "low", "wall", "early", "pursue"):
                continue
            key = f"{name}-{seat}"
            rows = pair(extra, name, spec)
            result = audit(rows, spec, expected, True)
            check_scenario(name, seat, rows, result)
            result["loadedRoots"] = 2 * spec["frames"]
            result["batchChecked"] = key in evidence
            if key in evidence:
                require(anchors(rows) == anchors(streams[f"{key}-0"][1]), "batch mismatch in "+key)
            if key in controls:
                require(anchors(rows) == anchors(pair(work, name, spec, control=True)),
                        "independent control mismatch in "+key)
            if name in ("early", "pursue"):
                t = 215 if name == "early" else 216
                tests = [r for r in rows if r[:3] == [t, "mask-check", 1-seat]]
                require(len(tests) == 1 and tests[0][28][1:] == [129, 1, 800, True]
                        and tests[0][29] == ([slot(1, 1)] if t == 215 else []), "wake-up contact")
                result["rethrow"] = dict(tick=t, overlap=True, slots=tests[0][29])
            digest = sha256()
            for mode in (0, 1):
                originals(archive, extra / f"{key}-{mode}")
                digest.update((extra / f"{key}-{mode}/trace.jsonl").read_bytes())
            result["pairSha256"] = digest.hexdigest()
            fresh[key] = result
    return dict(batch=report(evidence, LONG), standalone=report(fresh, final),
                controlObserver=observer, independentPlain=controls)


def report(cases, observer):
    totals = {k: sum(r[k] for r in cases.values()) for k in ("ticks", "loadedRoots")}
    totals["acquired"] = sum(len(r["cycles"]) for r in cases.values())
    totals["binds"] = totals["acquired"] * 35
    return dict(observer=observer, pairs=len(cases), totals=totals, cases=cases)


def main():
    import rerun
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("work", type=Path)
    p.add_argument("native", type=Path, help="pristine F6 native template with F4 binaries")
    p.add_argument("archive", type=Path)
    p.add_argument("image", type=Path, help="private F7 normal binding image")
    p.add_argument("--focus", action="store_true", help="verify only six standalone families on both seats")
    args = p.parse_args()
    require(__debug__, "enable assertions for the F6 source verification")
    count, common = rerun.verify_inputs(args.native, args.archive)
    expected = schedule(args.image)
    receipts = project(args.work, expected, not args.focus, args.archive)
    print(json.dumps(dict(members=count, commonSha256=common, source=scan(args.archive),
                          focus=args.focus, **receipts), indent=2))


if __name__ == "__main__":
    main()
