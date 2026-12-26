"""Verify the witnessed legacy root schedule, without executing any imported controller."""
from collections import Counter
import json

import real_duel
import real_trace
import reversal_observer as probe
from hit_observer import digest, one, ordered, table
from native import AUDIT, PIN, ROOT, require

DOC = ROOT / "docs/r19-global-literal-movereversed"
SITE = "ST1@57"
NEXT = "ST1@65"
# Collision time, observed opposing strike, first controlled frame after hitpause.
WINDOWS = {
    "stand": (14, 200, 26), "low": (12, 400, 24), "jump": (43, 620, 55),
    "late": (14, 200, 25), "p11": (14, 200, 26),
    "pause": (14, 200, 28), "super": (14, 200, 28),
}
FOLLOW = {150: [150, 151, 130, 140], 152: [152, 153, 131, 140], 154: [154, 50]}
ROOT_VARS = [("f", 30, 1), ("f", 31, 1), ("f", 32, 1)] + [("f", i, 100) for i in range(35, 39)]


def select(events, *prefix):
    return [e for e in events if tuple(e[:len(prefix)]) == prefix]


def who(seat):
    return ("r", "p2")[seat]


def check_origin(ev, case, seat, strike):
    source = one(ev, "source")
    pause = case in ("pause", "super")
    require(source[1:] == [1-seat, 0, 701 if pause else 250, 65 if pause else 583, seat, 0,
                            strike, {200: 65, 400: 66, 620: 68}[strike], 0, 0,
                            [0, 6] if pause else [12, 12]], "opposed live root HitDefs")
    contacts = [one(ev, "M", tag) for tag in ("assigned", "pause", "commit.before", "commit.after")]
    ordered(ev, one(ev, "G", -2, SITE), one(ev, "P", -1), source, *contacts)
    hp = 7 if pause else 12
    for tap, raw, stop in zip(contacts, [-1, -1, -1, 1], [0, hp, hp, hp], strict=True):
        require(tap[4:10] == [strike, 2, raw, 1, 0, stop] and tap[12:] == [seat, seat],
                "contact must belong to the reversed attacker")


def prefix(row, orders, seat):
    ev = row["events"]
    a = row["pre"][-1]
    frozen, hp = a[1][3:5]
    own = a[6] == seat
    phases = [e[1] for e in ev if e[0] == "P" and e[1] < 0]
    expected = [] if frozen else [-3, -2, -1] if own else [-2]
    require(phases == [-4, *expected, -10], "wrong global passes or state owner")
    for n in expected:
        require(one(ev, "P", n)[7] == seat, "foreign global bytecode")
    gates = {n: select(ev, "G", n) for n in (-3, -2, -1)}
    jumps = select(ev, "S", -2)
    stop = {-1: 57, -2: 249, -3: 166}
    if jumps:
        jump, = jumps
        stop[-2] = {SITE: 8, real_trace.SITE: 192}[jump[2]]
    if select(ev, "S", -1):
        stop[-1] = orders[-1].index(one(ev, "S", -1)[2]) + 1
    require(not select(ev, "S", -3), "unproven -3 branch")
    for n, group in gates.items():
        sites = orders[n][:stop[n]] if n in expected else []
        if hp:
            if n == -2:
                sites = sites[7:]  # direct controllers skipped at bytecode.go:5203
            if n == -1:
                sites = []
        require([e[2] for e in group] == sites, f"source order or cutoff {n}")
    if own and not frozen:
        tests = select(ev, "Q", -3, orders[-3][0])
        require(len(tests) == len({e[4] for e in tests}) == 51 and
                all(e[3] == who(seat) and not e[5] for e in tests), "AI command activation")
        active = [i for i, e in enumerate(gates[-3], 1) if e[3] in ("yes", "direct")]
        require(active == ([] if hp else [2]), "unexpected AI prefix")
    if not frozen and not hp:
        require(all(e[3] == "direct" for e in gates[-2][:7]), "missing direct assignments")

    # Scope by BOTH actor and storage owner. An opposing -3 also writes a v8.
    watch = who(seat)
    require(not any(e[0] in ("V", "R") and e[4] == watch and
                    (e[0] == "R" or e[5] != "read") for e in row["pre"]), "pre-action write to root")
    relevant = [e for e in ev if e[0] in ("V", "R") and watch in e[3:5]]
    require(all(e[0] == "V" and (e[5] == "read" or e[3:5] == [watch, watch]) for e in relevant),
            "unattributed write or range")
    at = {(n, e[2]): i for n, group in gates.items() for i, e in enumerate(group, 1)}
    writes = []
    for e in relevant:
        if e[1] not in (-3, -2) or e[5] == "read":
            continue
        idx = at[e[1], e[2]] + (7 if hp and e[1] == -2 else 0)
        if e[1] == -2 and idx > 189:
            continue
        gate = gates[e[1]][at[e[1], e[2]] - 1]
        require(gate[3] in ("yes", "direct") and e[6:8] != ["v", 8], "prefix write")
        writes.append((e[1], idx, e[5], *e[6:9]))
    direct = [(-3, 2, "set", "f", 39, 0)] if own else []
    direct += [(-2, i, "set", *v) for i, v in enumerate(ROOT_VARS, 1)]
    if hp or frozen:
        direct = []
    if gates[-2]:
        first = one(ev, "P", -2)
        require(first[9][14] == 0 and first[9][19:] == one(row["pre"], "M", "enter")[5:8],
                "changed AI flag or reversal before -2")
        if gates[-3]:
            ordered(ev, one(ev, "P", -3), gates[-3][-1], first, gates[-2][0])
        if own:
            ordered(ev, gates[-2][-1], one(ev, "P", -1))
    require([w for w in writes if w[0] == -3 or w[1] <= 7] == direct, "prefix attribution")
    return gates, writes


def cycle(case, row, seat, gates, writes):
    t, ev = row["t"], row["events"]
    contact, strike, release = WINDOWS[case]
    start, a = row["pre"][0], row["pre"][-1]
    snap, end = a[1], row["p1"]
    m = one(row["pre"], "M", "enter")
    special = case in ("pause", "super")
    paused = special and 16 <= t <= 22
    require(start[2:4] == [(23-t) if paused and case == "pause" else 0,
                            (23-t) if paused and case == "super" else 0] and snap[3] == paused,
            "unexpected global freeze")
    successful = case not in ("late", "p11")
    hit = successful and t in (contact+1, release)
    repeat = successful and contact+1 < t < release and not paused
    raw = 0
    if case == "p11" and contact < t <= 28:
        raw = 1 + max(0, t-26)
    elif successful and contact < t <= release:
        raw = 1
    require(m[7] == raw and (not raw or m[5:9] == [2, raw, raw, 0]), "incoming contact age")
    if case != "late" and contact <= t <= release:
        hp = 0 if t == contact else release-t
        if special and (t == 15 or paused):
            hp = 6 if t == 15 else 5
        require(snap[4] == hp, "native hitpause countdown")
    if paused:
        require(end[4] == 5 and end[16] and not writes and not gates[-2], "pause must hold pending state")
    reads = [e for e in ev if e[:3] == ["M", "read", -2]]
    expected = []
    if not paused and not repeat and case != "p11":
        expected.append((SITE, raw))
    if not paused and not hit:
        expected.append((NEXT, raw))
    require([(e[3], e[7]) for e in reads] == expected, "short circuit or age")
    for read in reads:
        ordered(ev, one(ev, "P", -2), read, one(ev, "G", -2, read[3]))
    verdict = "-" if paused else one(ev, "G", -2, SITE)[3]
    require(verdict == ("-" if paused else "yes" if hit else "repeat" if repeat else "no"),
            "wrong SelfState verdict")
    if case == "stand" and t == release:
        other = who(1-seat)
        assignments = [e for e in row["pre"] + ev if e[0] == "V" and e[5] != "read" and e[6:8] == ["v", 8]]
        require([e[3:5] for e in assignments if e[1] == -3] == [[other, other]],
                "opponent assignment attributed to the watched actor")
    if repeat:
        require(gates[-3][7][3] == "repeat" and gates[-2][0][2] == SITE,
                "legacy hitStateChangeIdx suppression")
    if t == contact:
        if case == "late":
            require(one(ev, "M", "hit")[5:9] == [0, -1, 0, 1] and end[5:8] == [1, 1, 0],
                    "late input must give ordinary hit")
        else:
            check_origin(ev, case, seat, strike)
    if successful and contact < t < release:
        require(end[1:3] == [0, False] and end[8] == strike and end[16] and
                not select(ev, "I") and not select(ev, "M", "reset.before"), "premature init")
    if hit:
        target = {"S": 150, "C": 152, "A": 154}[snap[17]]
        require(target == {200: 150, 400: 152, 620: 154}[strike], "posture")
        jump, = select(ev, "S", -2)
        minus = one(ev, "P", -1)
        require(jump[2:8] == [SITE, who(seat), snap[0], snap[1], target, seat] and
                minus[2:8] == [target, 0, False, snap[4], True, seat] and
                all(g[3] == "no" for g in gates[-1]) and not select(ev, "S", -1) and
                len(writes) == (0 if snap[4] else 8), "pending target or cutoff")
        ordered(ev, one(ev, "G", -2, SITE), jump, minus)
        if t == release:
            entries = select(ev, "I")
            require([e[1] for e in entries] == FOLLOW[target] and all(e[2] == seat for e in entries)
                    and end[:3] == [FOLLOW[target][-1], 1, True], "thaw state chain")
            before, after = [one(ev, "M", tag, target) for tag in ("reset.before", "reset.after")]
            ordered(ev, minus, gates[-1][-1], entries[0], one(ev, "M", "header", target),
                    before, after, one(ev, "P", target))
            require(before[5:8] == [2, 1, 1] and after[5:8] == [2, 0, 0], "header reset")
    else:
        require(not select(ev, "S", -2), "unexpected global transition")
    if case == "p11" and t in (26, 27):
        require(one(ev, "M", "age")[7] == raw and row["detail"][21] == raw+1, "unfrozen age")
    if case == "p11" and t == 28:
        require(a[6] == 1-seat and one(ev, "I", 251)[2] == 1-seat and
                one(ev, "M", "reset.before", 251)[7] == 3 and one(ev, "M", "reset.after", 251)[7] == 0,
                "borrowed header")
        ordered(ev, one(ev, "M", "read", -2, NEXT), one(ev, "I", 251), one(ev, "M", "reset.before", 251))
    return dict(case=case, t=t, owner="own" if a[6] == seat else "peer", state=snap[0], time=snap[1],
                hp=snap[4], pause=start[2], super=start[3], incoming=m[7], read8=next(
                    (e[7] for e in reads if e[3] == SITE), "-"), gate8=verdict,
                read9=next((e[7] for e in reads if e[3] == NEXT), "-"),
                minus3=len(gates[-3]), minus2=len(gates[-2]), writes=len(writes), minus1=len(gates[-1]),
                path=real_trace.timeline(ev), end=end[0], pending=int(end[16]), anim=end[8], ctrl=int(end[2]),
                endHP=end[4], endRaw=row["detail"][20], endReversed=row["detail"][21])


def hit_prefix(case, row, seat, gates, writes):
    # D6's attack window follows the full prelude. Track both blank and present-zero keys.
    a, ev = row["pre"][-1], row["events"]
    require(all(str(i) not in a[2] for i in (59, 52, 51)) and a[2]["53"] == a[3]["39"] == 0,
            "unexpected prior AI, defense or command state")
    cut = one(ev, "G", -2, "ST1@2379")
    require(cut[-1][1] == a[2].get("8", 0) and cut[-1][14:16] == [0, 0] and
            cut[-1][19:] == [0, 0, 0], "context already changed before 190")
    require(len(gates[-3]) == 166 and len(gates[-2]) >= 192 and len(writes) in (22, 24),
            "partial prefix")
    group = gates[-2][:189]
    require([g[3] for g in group[:7]] == ["direct"]*7 and
            all(g[3] in ("yes", "no") for g in group[7:]), "unexpected prefix scheduling")
    early = ev[:ev.index(cut)]
    for e in early:
        if e[0] != "V" or e[4] != who(seat) or e[6] != "v":
            continue
        require(e[7] != 8, "prefix reached v8")
        if e[7] in (51, 52, 53, 59):
            require(e[8] == 0, "indirect read or write")
    if row["t"] in (549, 551) and case != "palette11":
        additions = [e for e in row["pre"] + ev if e[0] == "V" and e[5] != "read" and e[6:8] == ["v", 8]]
        require([(e[3], e[4], e[5], e[8]) for e in additions] == [
            (who(1-seat), who(1-seat), "set", 1),
            (who(seat), who(seat), "add", 203 if row["t"] == 549 else 207)],
                "two distinct v8 stores")
    if row["t"] >= 563 and case != "palette11":
        require(1000 <= cut[-1][0][12] < 2000, "asymmetric power gate")
    random, = [w[-1] for w in writes if w[:5] == (-2, 33, "set", "v", 50)]
    require(95 <= random <= 105, "VarRandom range")
    require(all(w[2] == "set" for w in writes), "assignment type")
    yes = [str(i) for i, g in enumerate(group, 1) if g[3] == "yes"]
    slots = [f"{n}.{i}={kind}{key}" for n, i, _, kind, key, _ in writes]
    return (case, row["t"], " ".join(yes), " ".join(slots), random, writes)


def inspect(sample, folder, case, side, source):
    seat = side-1
    spec = probe.plan(case, side)
    hits = case in real_duel.CASES
    rows, origins, choices = [], [], []
    count = 0
    previous = None

    def stream():
        nonlocal previous, count
        for meta, r in sample.frames(folder / "trace.gz"):
            t = r["t"]
            ev = r["events"]
            if t < 0:
                require(not select(ev, "source") and not r["detail"][21], "unexpected intro reversal")
                previous = r["detail"][19:]
                continue
            if t == 0:
                orders = real_trace.headers(meta, seat, spec.get("pal", 12))
                require(all(orders[n] == source[n] for n in (-3, -2, -1)), "native vs ZIP source order")
            require(t == count and r["round"] == 1 and r["pre"][0][1] == 2, "missing active frame")
            count += 1
            expected = ["".join(k["Keys"] for k in spec["moves"]
                                if k["Side"] == s and k["From"] <= t <= k["To"]) for s in (1, 2)]
            require(r["input"] == expected, "input mismatch")
            enter = one(r["pre"], "M", "enter")
            require(enter[5:8] == (previous or [0, 0, 0]) and not select(ev, "M", "modify"),
                    "unaccounted incoming history")
            previous = r["detail"][19:]
            require(len(select(ev, "source")) == len(select(ev, "M", "assigned")), "assignment provenance")
            origins.extend(t for _ in select(ev, "source"))
            choices.extend(t for _ in select(ev, "S", -2, SITE))
            if hits:
                require(not any(previous) and not select(ev, "M", "assigned") and
                        all(e[7] == 0 for e in select(ev, "M", "read")), "reversal on D6 path")
                reads = select(ev, "M", "read", -2)
                if 465 <= t <= 489:
                    require(r["pre"][0][2:4] == [0, 490-t] and r["pre"][-1][1][3] and
                            not reads and not select(ev, "P", -2) and not select(ev, "G", -2),
                            "D6 super pause")
                else:
                    require([e[3] for e in reads] == ([NEXT] if case == "palette11" else [SITE, NEXT])
                            and one(ev, "G", -2, SITE)[3] == "no", "D6 site 8")
                if t in real_trace.WINDOW:
                    rows.append(hit_prefix(case, r, seat, *prefix(r, orders, seat)))
            else:
                contact, strike, thaw = WINDOWS[case]
                button, index = {200: (8, 37), 400: (8, 45), 620: (38, 53)}[strike]
                if t == button:
                    cmd = one(ev, "S", -1)
                    require(cmd[2:4] == [orders[-1][index-1], who(seat)] and
                            cmd[6:8] == [strike, seat] and one(ev, "G", -1, cmd[2])[3] == "yes",
                            "unverified attacking command")
                    ordered(ev, one(ev, "G", -1, cmd[2]), cmd, one(ev, "I", strike))
                if contact-1 <= t <= thaw+3:
                    rows.append(cycle(case, r, seat, *prefix(r, orders, seat)))
            yield meta, r

    if hits:
        legacy = real_trace.project(stream(), case, side, spec["moves"])
        require(not origins and not choices, "D6 reversal")
    else:
        for _ in stream():
            pass
        legacy = []
        contact, _, thaw = WINDOWS[case]
        require(origins == ([] if case == "late" else [contact]) and
                choices == ([] if case in ("late", "p11") else [contact+1, thaw]), "unexplained history")
    require(count == spec["stop"] + 1, "truncated trace")
    return legacy, rows


def compare_seats(case, first, second):
    legacy, a = first
    mirrored, b = second
    require(legacy == mirrored and len(a) == len(b), "mirror coverage")
    if not legacy:
        require(a == b, f"seat mismatch in {case}")
        return
    for x, y in zip(a, b, strict=True):
        require(x[:2] == y[:2] and x[3:] == y[3:], "prefix assignments or random sequence")
        left, right = (set(map(int, r[2].split())) for r in (x, y))
        diff1, diff2 = {87, 96}, {88, 97}
        if case != "palette11":
            if x[1] == 562:
                diff1.update((56, 72))
                diff2.update((60, 77))
            elif x[1] > 562:
                diff1.add(71)
        require(left-right == diff1 and right-left == diff2, "unexpected seat-dependent effect")


def summarize(rows):
    groups = {}
    for side, (case, t, yes, slots, _, _) in rows:
        groups.setdefault((yes, slots), {}).setdefault(f"{case}/P{side}", []).append(t)
    patterns = []
    for (yes, slots), per_case in groups.items():
        patterns.append(dict(frames="|".join(k + "=" + " ".join(map(str, v)) for k, v in per_case.items()),
                             yes=yes, rootAssignments=slots))
    return table(patterns)


def publish(out, sample, proof, paths, check):
    from reversal_source import review
    source = review(paths)
    orders = source.pop("orders")
    d5 = json.loads((real_trace.DOC / "receipt.json").read_bytes())
    require(proof["pin"] == PIN and proof["fallback"] == d5["common"] and
            sorted(proof["dll"].values()) == d5["dllSha256"], "engine or common dependencies")
    cycles, hit_rows, legacy = [], [], []
    for case in probe.CASES:
        first, second = [inspect(sample, out / (case + str(side)), case, side, orders) for side in (1, 2)]
        compare_seats(case, first, second)
        old, current = first
        legacy.extend(old)
        if old:
            for side, (_, group) in enumerate((first, second), 1):
                hit_rows.extend((side, r) for r in group)
        else:
            cycles.extend(current)
    require(table(legacy) == (real_trace.DOC / "frames.csv").read_text("ascii"), "D5 frame mismatch")
    outputs = {"cycles.csv": table(cycles), "prefix.csv": summarize(hit_rows)}
    receipt = dict(pin=PIN, audit=AUDIT, go=proof["go"], observer=proof["observedSources"],
                   common=proof["fallback"], dll=sorted(proof["dll"].values()), source=source,
                   physicalSeats=[1, 2], cases=probe.CASES, cyclesPerSeat=len(cycles),
                   hitWindowPerSeat=len(hit_rows)//2, rootPrefixWriteCounts=Counter(len(r[-1]) for _, r in hit_rows),
                   allPrefixValues=digest(json.dumps(hit_rows, separators=(",", ":"))),
                   d5Projection=digest(table(legacy)), tables={k: digest(v) for k, v in outputs.items()})
    outputs["receipt.json"] = json.dumps(receipt, sort_keys=True, indent=2) + "\n"
    for name, text in outputs.items():
        (out / name).write_text(text, encoding="ascii", newline="\n")
        if check:
            require((DOC / name).read_text("ascii") == text, f"changed D7 projection {name}")
    print(f"D7 verified {len(cycles)} cycle frames and {len(hit_rows)//2} hit prefixes per seat. No installation.")
