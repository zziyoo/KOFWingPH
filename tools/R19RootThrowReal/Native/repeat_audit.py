"""Audit F9 input-only NT repeat pairs against F8 AIR and the F7 observer."""
import argparse
from collections import Counter, defaultdict
from hashlib import sha256
import json
from math import ceil
from pathlib import Path

from audit_wakeup import check_clock, require, slot
from dash_boundary import originals
from probe800 import check_exe, pair, PIN
from repeat_probe import trials
from wakeup_probe import ROOT


DOC = ROOT / "docs/r19-root-throw-real"
IMAGE = json.loads((DOC / "normal-replay.json").read_bytes())["image"]


def load_image(path):
    raw = path.read_bytes()
    require(sha256(raw).hexdigest().upper() == IMAGE, "wrong F8 normal image")
    return json.loads(raw)


def air(image, label, age):
    action = image["Air"][label]
    lengths = action["Ticks"]
    if lengths[-1] > 0:
        age %= sum(lengths)
    for element, length in enumerate(lengths, 1):
        if length < 0 or age < length:
            return [action["Number"], element, age]
        age -= length
    raise ValueError("invalid AIR duration")


def receiver(age, a, b, dead):
    if age <= 52:
        return 820, a, age, "Receiver"
    if age <= 81:
        return 822, a, age-52, "Follow"
    if age <= 85:
        return 5100, b, age-81, "Landing"
    if age <= 104:
        return 5101, b, age-85, "Bounce"
    if age <= 107:
        return 5110, b, age-104, "Impact"
    if dead:
        return 5150, b, age-107, "Knockout"
    if age <= 134:
        return 5110, b, age-104, "Down"
    if age <= 161:
        return 5120, b, age-134, "Rise"
    return 0, b, age-161, "Idle"


def verify_round_change(ends):
    for seat in (0, 1):
        for t in range(701, 710):
            r = ends[t, seat]
            require(r[4:7] == ([5900, seat, t-700] if t < 709 else [0, seat, 1])
                    and r[10:16] == [1500, -70+140*seat, 0, 1-2*seat, -1, 0]
                    and not r[16] and r[17] == -1 and not r[26] and not r[29]
                    and r[19] == (t == 709) and r[23] == (0 if t <= 702 else 1 if t <= 708 else 2),
                    f"new round at {t}")
        require(ends[709, seat][7:10] == [0, 2, 4], "new round AIR")


def verify_strike(ends, a, b):
    # The one early attempt enters the ordinary strike fallback. Its hit
    # freeze belongs to the attacker only, not to the NT acquisition.
    require(ends[215, a][4] == 800 and ends[216, a][4] == 215 and ends[215, b][4] == 0
            and ends[222, b][17] == 215 and ends[222, b][10] == 1313
            and ends[223, b][10] == 1188, "fallback strike")
    for t in range(222, 266):
        require(ends[t, a][4:10] == [215, a, 7, 215, 5, 1]
                and ends[t, b][4:7] == [5000, b, t-222], "asymmetric freeze")
    require(ends[266, a][6:10] == [8, 215, 6, 0], "clock did not resume")


def audit(name, rows, spec, image):
    a, b = spec["seat"], 1-spec["seat"]
    early = name in ("early", "earlyhold")
    hits = [51] if early else [51, 217 if name == "late" else 216]
    if name == "rematch":
        hits += [760, 925]
    if name in ("triple", "lowko"):
        hits.append(381)
    attempts = hits + ([215] if early else [])
    events, ends = defaultdict(list), {}
    for r in rows:
        if not early or r[0] < 222:
            require(r[20:23] == [False, 0, 0], "unexpected pause on NT or round transition")
        events[r[0], r[2]].append(r)
        if r[1] == "end":
            ends[r[0], r[2]] = r
    actor, target = ends[0, a][3], ends[0, b][3]
    require(actor != target and all(r[3] == ends[0, r[2]][3] for r in rows), "root ID change")
    require(ends[0, b][10] == spec.get("life", 1500), "initial life")

    def only(t, seat, tag):
        value, = [r for r in events[t, seat] if r[1] == tag]
        return value

    require([(r[0], r[2]) for r in rows if r[1] == "init" and r[4] == 800]
            == [(h, a) for h in attempts], "entry")
    require([r[0] for r in rows if r[1] == "mask-check" and r[28][1] == 129] == attempts,
            "unexpected NT gate")
    for t in attempts:
        gate = only(t, b, "mask-check")
        require(gate[4:6] == [0, b] and gate[19] and not gate[26]
                and gate[17] == (-1 if t in (51, 760) else 0)
                and gate[28] == [actor, 129, 1, 800, True]
                and gate[29] == ([slot(1, 1)] if t == 215 else [])
                and abs(ends[t, a][11]-ends[t, b][11]) == 30, "standing NT gate")
    expected = [(t, a, 800, [target, 129, 1, 0]) for t in hits]
    if early:
        expected.append((222, a, 215, [target, 65, 1, 215]))
        verify_strike(ends, a, b)
    if name == "rematch":
        verify_round_change(ends)
    require([(r[0], r[2], r[4], r[28]) for r in rows if r[1] == "acquire"] == expected,
            "unexpected hit or HitID")
    require([(r[0], r[2], r[28]) for r in rows if r[1] == "immune"]
            == ([(215, b, [actor, 129])] if early else []), "immunity")
    schedule = json.loads(image["Schedule"])
    offsets = {i: [w["X"], w["Y"]] for w in schedule["Windows"] for i in range(w["Start"], w["End"])}
    counts = Counter(r[1] for r in rows)
    require(not counts["pause"] and len(offsets) == 35
            and counts["bind"] == counts["bound"] == len(hits)*len(offsets)
            and all(counts[k] == len(hits) for k in ("paid", "life", "p2", "self")), "operation counts")
    payment = image["Payment"]
    request = -ceil((payment["Base"]+payment["Bonus"])*payment["Scale"]
                    *payment["Numerator"]/payment["Divisor"])
    cycles, occupied = [], set()
    health, phase = {0: spec.get("life", 1500)}, {0: 2}
    hit_ids = {0: -1, 51: 0}
    if name == "rematch":
        health[701] = 1500
        phase.update({701: 0, 703: 1, 709: 2})
        hit_ids.update({701: -1, 760: 0})
    if early:
        health[223] = 1188
        hit_ids.update({222: 215, 285: 0})
    for h in hits:
        p2 = only(h, b, "p2")
        require(p2[4:7] == [820, a, 0] and p2[28] == [actor, 129, True, 1]
                and ends[h, a][4:7] == [810, a, 0] and ends[h, b][4:7] == [820, a, 0]
                and ends[h, a][18] and ends[h, b][18], "pending pair")
        previous = ends[h-1, b]
        cursor = sum(image["Air"]["Idle"]["Ticks"][:previous[8]-1])+previous[9]+1
        require(p2[7:10] == previous[7:10] and ends[h, b][7:10] == air(image, "Idle", cursor),
                "pending idle clock")
        for local, (x, y) in offsets.items():
            t = h+local+1
            issue, apply = only(t, a, "bind"), only(t, b, "bound")
            f, g = ends[t, a], ends[t, b]
            require(issue[4:7] == [810, a, local] and apply[4:7] == [820, a, local]
                    and apply[28] == [actor, x, y] and apply[14:16] == [actor, 1]
                    and g[14:16] == [actor, 0] and abs(g[11]-f[11]-f[13]*x) < .0001
                    and g[12] == f[12]+y, "bind clock or position")
        issued, paid = only(h+50, a, "life"), only(h+50, b, "paid")
        before = ends[h, b][10]
        percent = next(band["Percent"] for band in payment["Defense"] if before >= band["MinLife"])
        actual = min(before, (-request*percent+50)//100)
        after = before-actual
        health[h+50] = after
        require(issued[4:10] == [810, a, 49, 810, 14, 0]
                and paid[4:11] == [820, a, 49, 820, 9, 2, after]
                and paid[28] == [actor, request, actual, True], "debit or receiver cursor")
        require(only(h+82, b, "self")[4:10] == [822, a, 29, 822, 2, 25], "SelfState clock")
        release = h+(135 if after else 108)
        wake = h+162 if after else None
        require(not occupied.intersection(range(h, release)), "two live NT targets")
        occupied.update(range(h, release))
        if wake:
            check_clock(events, ends, b, wake)
        else:
            phase[h+51], phase[release+1] = 3, 4
        for t in range(h+1, (wake or release)+1):
            f, g = ends[t, a], ends[t, b]
            state, owner, age, label = receiver(t-h, a, b, not after)
            if t-h <= schedule["Duration"]:
                require(f[4:7] == [810, a, t-h] and f[7:10] == air(image, "Issuer", t-h),
                        f"issuer cursor {t}")
            require(g[4:7] == [state, owner, age] and g[7:10] == air(image, label, age)
                    and not g[18] and g[19] == (t == wake),
                    f"receiver clock or library at {t}")
        cycles.append(dict(round=2 if h >= 709 else 1, hit=h, hitId=ends[h, b][17],
                           paid=h+50, before=before, loss=actual, after=after, self=h+82,
                           release=release, wake=wake, firstBindX=ends[h+1, a][11]*(1-2*a)))
    life, rs, hit_id = health[0], phase[0], hit_ids[0]
    for t in range(spec["frames"]):
        f, g = ends[t, a], ends[t, b]
        life, rs, hit_id = health.get(t, life), phase.get(t, rs), hit_ids.get(t, hit_id)
        require(f[23] == g[23] == rs and f[10] == 1500 and f[17] == -1 and g[10] == life
                and g[17] == hit_id and g[24] == (life > 0), f"round, HitID or debit at {t}")
        for r in (f, g):
            freeze = 265-t if early and r[2] == a and 222 <= t < 265 else 0
            require(r[20:23] == [False, freeze, 0] and r[28] == [123, 125+t, 126+t], "clock or freeze")
        if not early or t < 222:
            require((f[16] or []) == ([target] if t in occupied else []) and
                    (g[26] or []) == ([[actor, 1]] if t in occupied else []) and not f[26] and not g[16],
                    f"stale or absent NT relationship at {t}")
    return cycles


def project(work, archive, image):
    observer = check_exe(work)
    f8 = json.loads((DOC / "normal-native.json").read_bytes())["standalone"]["cases"]
    totals, cases = Counter(), {}
    for name, _ in trials(0):
        results, hashes = [], []
        for seat in (0, 1):
            spec = dict(trials(seat))[name]
            digest = sha256()
            for mode in (0, 1):
                room = work / f"{name}-{seat}-{mode}"
                originals(archive, room)
                digest.update((room / "trace.jsonl").read_bytes())
            rows = pair(work, name, spec)
            cycles = audit(name, rows, spec, image)
            results.append(cycles)
            hashes.append(digest.hexdigest())
            control = dict(earlyhold="early", hold="pursue", repress="pursue").get(name, name)
            if control in ("early", "pursue"):
                require(hashes[-1] == f8[f"{control}-{seat}"]["pairSha256"], "F8 trajectory drift")
            totals.update(pairs=1, ticks=spec["frames"], loadedRoots=spec["frames"]*2,
                          throws=len(cycles), binds=35*len(cycles), knockouts=sum(not x["after"] for x in cycles),
                          restarts=int(name == "rematch"), blocked=int(name.startswith("early")),
                          fallbackFreezeTicks=sum(r[1] == "end" and r[21] > 0 for r in rows))
        require(results[0] == results[1], "different mirrored outcomes")
        cases[name] = dict(ticks=spec["frames"], pairTraceSha256BySeat=hashes, cycles=results[0])
    return dict(ikemen=PIN, observerSha256=observer, imageSha256=IMAGE,
                archiveSha256=sha256(archive.read_bytes()).hexdigest(), totals=totals, bothSeats=cases)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("archive", type=Path)
    parser.add_argument("image", type=Path)
    args = parser.parse_args()
    print(json.dumps(project(args.work, args.archive, load_image(args.image)), indent=2))
