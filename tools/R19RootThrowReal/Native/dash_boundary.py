"""F8 physical run-stop ST boundaries. Capture into fresh private rooms or audit them."""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import struct
import sys
import zipfile

from audit_wakeup import audit, read_room, require
from wakeup_probe import ROOT, compare, matrix, plan, private_room, replay, summary

F7 = json.loads((ROOT / "docs/r19-root-throw-recovery-bind-schedule/windows.json").read_bytes())
F6 = json.loads((ROOT / "docs/r19-root-throw-real/native.json").read_bytes())
OBSERVER = "f8aa25bd8b41b09c9ab009f1ceed4eaf255b3b365ccdf4e5f71d9fbba7afc7bd"


def originals(archive, room):
    require(hashlib.sha256(archive.read_bytes()).hexdigest() == F6["archive"], "wrong archive")
    definition = (room / "definition").read_text()
    require(hashlib.sha256((room / "chars" / definition).read_bytes()).hexdigest() == F6["definition"],
            "wrong character entry")
    require(hashlib.sha256((room / "data/common1.cns.zss").read_bytes()).hexdigest() == F6["common1"],
            "wrong common library")
    with zipfile.ZipFile(archive) as z:
        files = [f for f in z.namelist() if not f.endswith("/")]
        require(len(files) == F6["originals"], "incomplete source")
        root, = [PurePosixPath(f).parent for f in files if f.lower().endswith(".def") and
                 hashlib.sha256(z.read(f)).hexdigest() == F6["definition"]]
        for f in files:
            relative = PurePosixPath(f).relative_to(root)
            require((room / "chars/cz" / relative).read_bytes() == z.read(f), "edited source member")


def trials():
    # Shift the entire double tap one tick earlier/later while keeping the
    # down/back/button sequence fixed. Equal run lengths across edges yield
    # the same spacing but different attack-element cursors at gate opening.
    for edge in (373, 374):
        for delay in (edge - 364, edge - 363):
            for seat in (0, 1):
                spec = plan(seat, edge, "st")
                spec["pads"][-5][1] = 295 + delay
                spec["pads"].append([seat, 292 + delay, 292 + delay, 4 if seat else 8])
                spec["frames"] = edge + 285
                spec["speedtest"] = True
                yield f"dash-{edge}-{delay}-{seat}", seat, edge, delay, spec


def cases():
    for name, _, _, _, spec in trials():
        yield name, spec


def pair(work, name, spec, source):
    streams = []
    for mode in (0, 1):
        room = f"{name}-{mode}"
        if source:
            private_room(source, work / room)
            replay(work, dict(spec, room=room), bool(mode))
        rows = read_room(work / room, spec, bool(mode))
        require(rows is not None, f"{room}: incomplete recording")
        streams.append(rows)
    compare(*streams)
    return streams[0]


def coordinate(x):
    # Go writes the shortest float32 representation. Require each observed
    # value to round-trip to the native 1/256 grid, including signed mirrors.
    n = round(x * 256)
    require(struct.pack("<f", x) == struct.pack("<f", n / 256), "off-grid horizontal position")
    return n


def project(rows, low=0, high=1000, include_x=True):
    # The two observers share a 29-column prefix. LONG also records velocity
    # and defence, while the slot observer alone taps the HitBy writes/reads.
    for r in rows:
        if low <= r[0] < high and not r[1].startswith("mask-"):
            extra = r[28]
            if r[1] == "end":
                extra = extra[:3]
            elif r[1] == "paid":
                extra = extra[:4]
            yield r[:11] + r[11 if include_x else 12:28] + [extra]


def observe(rows, seat, edge, delay, spec, control=None):
    if control is None:
        counts = audit(rows, seat, edge, "st", 0, spec)
        checks = summary(rows, seat, edge, "st")["checks"]
    else:
        require(list(project(rows, high=292)) == list(project(control, high=292)),
                "LONG diverged before the dash")
        counts = dict(pairs=1, frames=spec["frames"])
        checks = None
    end = {(r[0], r[2]): r for r in rows if r[1] == "end"}
    facing = 1 - 2 * seat
    tap, sprint, stop, cast = 292 + delay, 295 + delay, edge - 43, edge - 40
    requests = [(r[0], r[28], r[4]) for r in rows
                if r[1] == "request" and r[2] == seat and tap <= r[0] <= cast]
    require(requests == [(tap, [0 if delay else 1501], 20), (tap+1, [20], 0), (sprint, [0], 20),
                         (sprint, [20], 100), (stop, [100], 101), (cast, [101], 1500)],
            "wrong dash route")
    require(end[tap, seat][4:7] == [20, seat, 1] and end[tap-1, seat][19], "forward tap")
    x = coordinate(end[tap, seat][11]) * facing
    require(x - coordinate(end[tap-1, seat][11]) * facing == 789, "tap displacement")
    for t in range(tap+1, edge):
        a = end[t, seat]
        if sprint+3 <= t < stop:
            x += 1621
        if t == stop:
            # F7 observed transient overrun while sprinting at the wall.
            x = min(x, 265*256)
        require(a[12:14] == [0, facing] and coordinate(a[11]) * facing == x, f"dash position at {t}")
        if t < cast:
            state, start = (0, tap+1) if t < sprint else (100, sprint) if t < stop else (101, stop)
            require(a[4:8] == [state, seat, t-start+1, state] and
                    a[19] is (t < sprint or t == cast-1), f"dash control at {t}")
        else:
            require(a[4:8] == [1500, seat, t-cast+1, 1500], f"1500 clock at {t}")
    gap = coordinate(end[edge, 1-seat][11]) * facing - x
    inside = gap <= 105*256
    if delay:
        require(gap == (25508 if delay == edge - 364 else 27129), "changed spacing")
    expected_hit = [max(edge, 375)] if inside and edge+2 >= 375 else []
    actual = [r[0] for r in rows if r[1] == "acquire" and r[0] > 94]
    denied = [r[0] for r in rows if r[1] == "immune" and edge <= r[0] < edge+3 and r[28][1] == 1025]
    require(actual == expected_hit and denied == list(range(max(edge, 372), min(375, edge+3))),
            "late ST outcome")
    for t in range(edge, expected_hit[0]+1 if expected_hit else edge+3):
        a, b = end[t, seat], end[t, 1-seat]
        require(end[t-1, seat][4:10] == [1500, seat, 40+t-edge, 1500, 19, t-edge], "attack clock")
        require(coordinate(a[11]) * facing == x and coordinate(b[11]) * facing == x + gap and
                a[12] == b[12] == 0 and b[13] == -facing, "contact drift")
    if checks is not None:
        require(all(c["overlap"] is inside for c in checks), "physical overlap changed")
    elif expected_hit:
        # The successful post-contact sequence must match the F7 near case,
        # except for the horizontal position at a different starting distance.
        require(list(project(rows, low=375, include_x=False)) ==
                list(project(control, low=375, include_x=False)), "LONG settlement mismatch")
    else:
        require(all(r[0] < edge or r[1] not in ("p2", "bind", "paid", "send", "self") for r in rows),
                "settlement on a miss")
        for t in range(edge, spec["frames"]):
            a, b = end[t, seat], end[t, 1-seat]
            require(not a[16] and not b[26] and b[10] == 1279 and b[4:6] == [0, 1-seat],
                    "target changed on miss")
            require((a[4], a[27]) == ((1500, 1025) if t < edge+38 else (0, 0)), "miss tail")
    acquired = expected_hit[0] if expected_hit else None
    if acquired:
        hit, = (r for r in rows if r[1] == "acquire" and r[0] == acquired)
        cursor = acquired-edge
        require(hit[4:10] == [1500, seat, 41+cursor, 1500, 19, cursor], "wrong active cursor")
        require(end[acquired, seat][18] and end[acquired, 1-seat][18], "pending state pair")
        for who, state in ((seat, 1501), (1-seat, 1502)):
            initial = end[acquired+1, who]
            require(initial[4:7] == [state, seat, 1] and not initial[18],
                    "borrowed initialization")
        a, b = end[acquired+1, seat], end[acquired+1, 1-seat]
        require((b[11] - a[11]) * facing == 85 and a[12] == b[12] == 0, "committed bind")
    return counts, dict(firstActive=edge, tap=tap, run=sprint, stop=stop, cast=cast,
                        gap=gap/256, inRange=inside, masked=denied,
                        slotChecks=[c["t"] for c in checks] if checks is not None else None,
                        hit=acquired, activeIndex=acquired+1-edge if acquired else None)


def recheck(wake):
    result, times, controls = Counter(), {}, {}
    for name, seat, edge, _, _, spec in matrix():
        if not name.startswith("dash-"):
            continue
        rows = pair(wake, name, spec, None)
        if edge in (373, 374):
            controls[edge, seat] = rows
        counts, sample = observe(rows, seat, edge, 0, spec)
        result.update(counts)
        require(times.setdefault(edge, sample) == sample, f"F7 mirror mismatch {name}")
    require(result == F7["native"]["groups"]["dash-st+0"], "F7 dash regression")
    return list(times.values()), controls


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path, help="private directory with engine/ and its observer manifest")
    parser.add_argument("wake", type=Path, help="F7 native rooms for the 14 retained dash pairs")
    parser.add_argument("baseline", type=Path, help="complete F7 audit_wakeup.py JSON including bind checks")
    parser.add_argument("archive", type=Path, help="authorized ZIP for the private room identity check")
    parser.add_argument("--capture", type=Path, metavar="MATCH", help="pristine F6 match on the same volume")
    args = parser.parse_args()
    work = args.work.resolve()
    source = args.capture.resolve() if args.capture else None
    require(json.loads(args.baseline.read_bytes()) == F7["native"], "F7 audit drift")
    engine = work / "engine"
    manifest = json.loads((engine / "wakeup-observer.json").read_bytes())
    require(manifest["pin"] == F7["ikemen"] and manifest["observerSha256"] ==
            hashlib.sha256((engine / "Ikemen_GO.exe").read_bytes()).hexdigest() == OBSERVER,
            "wrong F7 observer")
    originals(args.archive, source or work / "dash-373-9-0-0")
    os.environ.setdefault("GOMAXPROCS", "2")
    inherited, controls = recheck(args.wake)
    # Independent single launch with all slots and the t=0 reload.
    name, seat, edge, delay, spec = next(trials())
    reference = pair(work, name, spec, source)
    _, single = observe(reference, seat, edge, delay, spec)
    import batch800
    batch = work / "batch"
    require(hashlib.sha256((batch / "engine/Ikemen_GO.exe").read_bytes()).hexdigest() ==
            F6["longObserver"], "wrong F4 LONG observer")
    if source:
        batch800.play(batch, source, cases)
    originals(args.archive, batch / "batch")
    data = batch800.read(batch, cases)
    batch800.check(data, cases)
    require(list(project(reference)) == list(project(data[name+"-0"][1])), "independent control drift")
    totals, samples = Counter(), {}
    for name, seat, edge, delay, spec in trials():
        rows = data[name+"-0"][1]
        counts, info = observe(rows, seat, edge, delay, spec, controls[edge, seat])
        require(samples.setdefault((edge, delay), info) == info, f"unequal mirror {name}")
        totals["acquired"] += int(info["hit"] is not None)
        totals["restoredTicksAfterOpening"] += spec["frames"]-1
        totals.update(counts)
        print(f"checked {name}", file=sys.stderr)
    print(json.dumps(dict(ikemen=F7["ikemen"], observerSha256=OBSERVER, archive=F6["archive"],
                          f7Reference=F7["native"]["totals"], f7DashBothSeats=inherited,
                          freshSlotControlSeat0=single, longObserverSha256=F6["longObserver"],
                          freshBatch=totals, batchBothSeats=list(samples.values()),
                          batchTraceSha256=hashlib.sha256((batch/"batch/trace.jsonl").read_bytes()).hexdigest()),
                     indent=2))


if __name__ == "__main__":
    main()
