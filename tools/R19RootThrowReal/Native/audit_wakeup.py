"""Read existing physical F7 captures. No engine invocation or output files.

Run with the directory containing the paired native rooms. --partial skips
absent rooms and unfinished prefixes, never a complete but divergent pair.
All counts are for one stream per verified plain/restore pair. preGate counts
active ticks before the attribute gate. Of checks, geometryMiss includes the
nonoverlapDenied subset. afterDenial is a subset of acquired.
"""
import argparse
from collections import Counter, defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from wakeup_probe import compare, matrix, summary
from capture import pad_tape  # wakeup_probe selects the F4 native module


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def read_room(room, spec, restore):
    tape, trace = room / "input.json", room / "trace.jsonl"
    if not tape.is_file() or not trace.is_file():
        return None
    require(json.loads(tape.read_bytes()) == pad_tape(spec, restore), "input tape mismatch")
    raw = trace.read_bytes()
    # The observer emits one newline per row. Ignore a write in progress only
    # if its complete rows are still a proper prefix of the expected stream.
    lines = raw.splitlines()
    if raw and not raw.endswith(b"\n"):
        lines.pop()
    rows = [json.loads(line) for line in lines]
    markers = [(t, tag, seat) for t in range(spec["frames"])
               for tag in (("end", "loaded") if restore else ("end",)) for seat in (0, 1)]
    actual = []
    previous = -1
    for r in rows:
        require(len(r) == 30 and previous <= r[0] < spec["frames"] and r[2] in (0, 1),
                "bad trace schema or frame ordering")
        previous = r[0]
        if r[1] in ("end", "loaded"):
            actual.append(tuple(r[:3]))
    require(actual == markers[:len(actual)], "missing, duplicate or misplaced end/load")
    if len(actual) < len(markers):
        return None
    require(raw.endswith(b"\n") and tuple(rows[-1][:3]) == markers[-1], "trailing trace data")
    return rows


def slot(index, time, flag=7):
    return [index, time, flag, True, False, -2, -1, -1, -1]


def check_clock(events, ends, target, stand):
    # Each decrement is tapped BEFORE that slot changes. Track both slots at
    # every write, including the 13-tick throw mask overwritten on idle entry.
    one, throws = slot(0, 1), slot(0, 13, 9344)
    ticks = {
        -1: [("decrement", [0], [one]), ("before", None, []), ("after", None, [one]),
             ("before", None, [one]), ("after", None, [throws]),
             ("before", None, [throws]), ("after", None, [throws, slot(1, 4)])],
        0: [("decrement", [0], [throws, slot(1, 4)]),
            ("decrement", [1], [slot(0, 12, 9344), slot(1, 4)]),
            ("before", None, [slot(0, 12, 9344), slot(1, 3)]),
            ("after", None, [one, slot(1, 3)])],
        1: [("decrement", [0], [one, slot(1, 3)]), ("decrement", [1], [slot(1, 3)])],
        2: [("decrement", [1], [slot(1, 2)])],
        3: [("decrement", [1], [slot(1, 1)])],
    }
    expected = [[throws, slot(1, 4)], [one, slot(1, 3)], [slot(1, 2)], [slot(1, 1)], []]
    for offset, writes in ticks.items():
        t = stand + offset
        rows = events[t, target]
        taps = [r for r in rows if r[1] in ("mask-decrement", "mask-before", "mask-after")]
        require([(r[1][5:], r[28], r[29]) for r in taps] == writes, f"slot sequence at {t}")
        require(all(r[4:7] == [5120 if offset <= 0 else 0, target,
                               27 + offset if offset <= 0 else offset] for r in taps),
                f"slot owner or local time at {t}")
        after = expected[offset + 1]
        require(ends[t, target][29] == after and
                all(r[29] == after for r in rows if r[1] in ("mask-check", "immune")),
                f"wrong post-controller slots at {t}")
        if offset == 0:
            require([r[1] for r in rows[:6]] == ["mask-decrement", "mask-decrement",
                    "mask-before", "mask-after", "request", "init"] and
                    rows[4][4:7] == [0, target, 0] and rows[4][28] == [5120] and
                    rows[4][29] == rows[5][29] == after, "idle transition or mask carry")


def audit(rows, seat, edge, kind, advance, spec):
    result = summary(rows, seat, edge, kind, advance)
    target, first = 1 - seat, 94 + advance
    events = defaultdict(list)
    ends = {}
    for r in rows:
        events[r[0], r[2]].append(r)
        if r[1] == "end":
            ends[r[0], r[2]] = r
    issuer, victim = ends[first, seat][3], ends[first, target][3]
    require(issuer != victim and all(r[3] == (issuer if r[2] == seat else victim) for r in rows),
            "root identity changed")

    def cycle(hit, life):
        stand = hit + 278
        for delay, state, owner, time in ((0, 1502, seat, 0), (152, 1406, seat, 1),
                                         (198, 5100, target, 1), (202, 5101, target, 1),
                                         (221, 5110, target, 1), (251, 5120, target, 1),
                                         (277, 5120, target, 27), (278, 0, target, 1)):
            r = ends[hit + delay, target]
            require(r[4:7] == [state, owner, time] and r[10] == life - (221 if delay >= 102 else 0),
                    f"wrong state, owner, time or life at {hit + delay}")
        for t in range(hit, stand + 1):
            a, b = ends[t, seat], ends[t, target]
            retained = t < hit + 251
            require((a[16] or []) == ([victim] if retained else []) and
                    (b[26] or []) == ([[issuer, 1]] if retained else []), f"target links at {t}")
        require(ends[stand, target][19] is True, "idle without control")
        check_clock(events, ends, target, stand)

    cycle(first, 1500)
    initial = [r for r in rows if r[1] == "mask-check" and r[0] <= first]
    require(len(initial) == 1 and initial[0][:5] == [first, "mask-check", target, victim, 0]
            and initial[0][28:] == [[issuer, 1025, 1, 1500, True], []], "first throw geometry")
    nt = kind == "nt"
    move, attr, active = (800, 129, 1) if nt else (1500, 1025, 3)
    hits = result["acquired"]
    last = hits[0] if hits else edge + active - 1
    stand = first + 278
    # A live HitDef during recovery can still reach attrCheck with no Clsn1.
    # Only the attack element supplies physical throw opportunities.
    for t in range(edge, last + 1):
        a = ends[t, seat]
        if nt:
            require(any(r[1] == "init" and r[4:8] == [800, seat, 0, 800]
                        for r in events[t, seat]), "missing NT entry")
        else:
            require(ends[t-1, seat][4:10] == [1500, seat, 40+t-edge, 1500, 19, t-edge],
                    f"missing ST attack element at {t}")
        if t not in hits:
            require(a[4] == move and a[27] == attr, f"inactive HitDef at {t}")
    checks = result["checks"]
    require([c["t"] for c in checks] == list(range(max(stand, edge), last+1)),
            "missing or unexpected throw attribute check")
    for c in checks:
        t = c["t"]
        distance = abs(ends[t, seat][11] - ends[t, target][11])
        # This NT control was measured at a gap of 30 only. It does not
        # establish a maximum range for 800. ST uses the audited F6 boxes.
        require((not nt or distance == 30) and c["overlap"] is (nt or distance <= 105),
                f"unsupported or inconsistent geometry at {t}")
        require(c["state"] == 0 and c["denied"] == (t < stand+3) and
                c["slots"] == ends[t, target][29], f"attribute decision at {t}")
    require(hits == [c["t"] for c in checks if c["overlap"] and not c["denied"]],
            "unexplained throw acquisition or miss")
    throw_checks = [r for r in rows if r[0] > first and r[1] == "mask-check" and r[28][1] in (129, 1025)]
    stop = last if hits or nt else edge + 37
    require([r[0] for r in throw_checks] == list(range(max(stand, edge), stop+1)) and
            all(r[2] == target and r[28][:4] == [issuer, attr, 1, move] and
                (r[0] <= last or r[28][4] is False) for r in throw_checks), "unexpected HitDef tail")
    require([(r[0], r[2], r[28]) for r in rows if r[1] == "immune" and r[28][1] in (129, 1025)]
            == [(r[0], target, [issuer, attr]) for r in throw_checks if r[0] < stand+3],
            "unpaired immunity decision")
    other = result["other"]
    require(other == ([[edge+7, 215, 65]] if nt and not hits else []), "unexpected follow-up strike")
    acquisitions = [(first, 1500, [victim, 1025, 1, 1500])]
    acquisitions += [(t, move, [victim, attr, 1, 0 if nt else 1500]) for t in hits]
    for t, state, data in acquisitions:
        a, b, offset = (810, 820, 50) if state == 800 else (1501, 1502, 85)
        require(ends[t, seat][4:7] == [a, seat, 0] and ends[t, target][4:7] == [b, seat, 0]
                and ends[t, seat][16] == [victim] and ends[t, target][26] == [[issuer, 1]],
                f"pending states or links at {t}")
        require([(r[4], r[5], r[28]) for r in events[t, target] if r[1] == "p2"]
                == [(b, seat, [issuer, data[1], True, 1])], f"receiver request at {t}")
        require([r[28] for r in events[t+1, target] if r[1] == "bound"]
                == [[issuer, offset, 0]], f"initial bind at {t+1}")
    acquisitions += [(t, state, [victim, code, 1, state]) for t, state, code in other]
    require([(r[0], r[2], r[4], r[28]) for r in rows if r[1] == "acquire"]
            == [(t, seat, state, data) for t, state, data in acquisitions],
            "acquisition owner, type or ID mismatch")
    paid = [(first+102, 1502, 1279, [issuer, -221, 221, True])]
    returned = [(first+198, 1406, seat)]
    full = bool(hits and not nt and hits[0]+281 < spec["frames"])
    if full:
        cycle(hits[0], 1279)
        paid.append((hits[0]+102, 1502, 1058, [issuer, -221, 221, True]))
        returned.append((hits[0]+198, 1406, seat))
    if hits and nt:
        paid.append((hits[0]+50, 820, 1092, [issuer, -187, 187, True]))
        returned.append((hits[0]+82, 822, seat))
    require([(r[0], r[4], r[10], r[28]) for r in rows if r[1] == "paid" and r[2] == target] == paid
            and [(r[0], r[4], r[5]) for r in rows if r[1] == "self" and r[2] == target] == returned,
            "payment or return mismatch")
    return dict(pairs=1, frames=spec["frames"], preGate=sum(t < stand for t in range(edge, last+1)),
                checks=len(checks), overlapDenied=len(result["immune"]),
                nonoverlapDenied=sum(c["denied"] and not c["overlap"] for c in checks),
                geometryMiss=sum(not c["overlap"] for c in checks), acquired=len(hits),
                afterDenial=int(bool(hits and result["immune"])), strike215=len(other),
                fullSecondST=int(full))


def audit_nt_binds(rows, seat, hit, expected):
    # In a corner, the issuer can move between TargetBind and frame commit.
    # Check the issued local offsets separately from both committed roots.
    binds = [r for r in rows if r[1] == "bind" and r[0] > hit]
    bound = [r for r in rows if r[1] == "bound" and r[0] > hit]
    ends = {(r[0], r[2]): r for r in rows if r[1] == "end"}
    require([r[6] for r in binds] == list(expected) and len(bound) == len(binds) == 35,
            "missing or reordered 810 bind")
    shifted = 0
    for b, link in zip(binds, bound):
        t, local = b[0], b[6]
        x, y = expected[local]
        a, v = ends[t, seat], ends[t, 1-seat]
        require(t == hit + 1 + local and b[2:6] == [seat, a[3], 810, seat]
                and link[:6] == [t, "bound", 1-seat, v[3], 820, seat]
                and link[28] == [b[3], x, y] and link[14:16] == [b[3], 1]
                and v[14:16] == [b[3], 0], "wrong 810 bind owner, offset or lifetime")
        require(b[13] == a[13] == 1-2*seat and
                (v[11], v[12]) == (a[11]+a[13]*x, a[12]+y), "committed 820 position")
        dx = (a[11]-b[11])*b[13]
        require(dx == (-30 if local == 0 else 0) and a[12] == b[12], "unexpected corner displacement")
        shifted += dx != 0
    return dict(bindPositions=len(binds), issuerShiftAtBind=shifted)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("--partial", action="store_true")
    parser.add_argument("--normal-image", type=Path, help="verify the pinned 810 schedule against new NT captures")
    args = parser.parse_args()
    expected = None
    if args.normal_image:
        private = args.normal_image.read_bytes()
        receipt = Path(__file__).resolve().parents[3] / "docs/r19-root-throw-recovery-bind-schedule/receipt.json"
        require(sha256(private).hexdigest() == json.loads(receipt.read_bytes())["imageSha256"],
                "unexpected normal binding image")
        expected = {tick: (w["X"], w["Y"]) for w in json.loads(private)["Windows"]
                    for tick in range(w["Start"], w["End"])}
    totals, groups, seen = Counter(), defaultdict(Counter), {}
    missing = []
    for name, seat, edge, kind, advance, spec in matrix():
        try:
            pair = [read_room(args.work / f"{name}-{mode}", spec, bool(mode)) for mode in (0, 1)]
            if any(stream is None for stream in pair):
                missing.append(name)
                continue
            compare(*pair)
            counts = audit(pair[0], seat, edge, kind, advance, spec)
            if expected is not None and kind == "nt" and counts["acquired"]:
                counts.update(audit_nt_binds(pair[0], seat, edge, expected))
            key = name.rsplit("-", 1)[0]
            require(seen.setdefault(key, counts) == counts, "seat asymmetry")
            groups[f"{name.split('-')[0]}-{kind}+{advance}"].update(counts)
            totals.update(counts)
        except (ValueError, TypeError, IndexError, KeyError) as exc:
            parser.error(f"{name}: {exc}")
    if missing and not args.partial:
        parser.error(f"{len(missing)} incomplete pairs, first {missing[0]}")
    require(totals["pairs"] + len(missing) == 136, "unexpected case matrix")
    print(json.dumps(dict(complete=not missing, missing=len(missing), totals=totals,
                          groups=groups), indent=2))


if __name__ == "__main__":
    main()
