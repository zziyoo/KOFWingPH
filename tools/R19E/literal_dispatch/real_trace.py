"""Validate native events, then export only numeric observations and fixed labels."""
import csv
import hashlib
import io
import json

from native import ROOT, PIN, AUDIT, require

DOC = ROOT / "docs/r19-global-literal-real-source"
SITE = "ST1@2398"
WINDOW = range(493, 574)
EXPECTED = {"chain": [551, 553, 555], "palette11": [], "recover": [551, 552, 553, 555]}


def headers(meta, seat, palette):
    require(meta["seed"] == 191702 and meta["controller"] == seat and meta["pal"] == palette and
            meta["ver"] == [0, 5], "legacy root metadata")
    orders = {}
    for number, size in ((-3, 166), (-2, 249), (-1, 57), (5050, 7)):
        row, = [e for e in meta["loads"] if e[0] == "def" and e[2] == number]
        require(len(row[4]) == size, "unexpected native order")
        orders[number] = row[4]
    require(orders[-2][189:192] == ["ST1@2379", "ST1@2388", SITE] and
            orders[5050] == [f"STCOMMON@{n}" for n in (1830, 1836, 1846, 1854, 1859, 1871, 1884)],
            "physical sites")
    return orders


def timeline(events):
    path = []
    for e in events:
        if e[0] == "P":
            path.append(str(e[1]))
        elif e[0] == "I":
            path.append(f"I{e[1]}")
        elif e[0] == "S":
            label = "engine" if e[3] == "-" and not e[2] else f"S{e[1]}"
            path.append(f"{label}>{e[6]}")
    return "|".join(path)


def tick(r, case, seat, orders):
    t = r["t"]
    start, prepared = r["pre"][0], r["pre"][-1]
    state, end, events = prepared[1], r["p1"], r["events"]
    require(start[0] == "B" and start[1:4] == [2, 0, 0] and prepared[0] == "A" and
            state[3:5] == [False, 0] and end[11] > 0 and prepared[6:] == [seat, [True]*4, True],
            "outside owned live window")
    phases = [e[1] for e in events if e[0] == "P" and e[1] < 0]
    require(phases == [-4, -3, -2, -1, -10], "negative phases")
    gates = {n: [e for e in events if e[0] == "G" and e[1] == n] for n in orders}
    chosen = [e for e in events if e[0] == "S" and e[1] == -2]
    hit = bool(chosen)
    for n in (-3, -2, -1):
        count = 192 if n == -2 and hit else len(orders[n])
        require([e[2] for e in gates[n]] == orders[n][:count], "unexpected source order or cutoff")
    require(gates[-2][7][3] == "no" and all(e[3] == "no" for e in gates[-1]) and
            not any(e[0] == "S" and e[1] in (-3, -1) for e in events), "other global choice")
    add, clear, select = gates[-2][189:192]
    x, y, z = (g[-1] for g in (add, clear, select))
    before, value, maximum, damage, hits, owner, pal = z[:7]
    require(owner == seat and z[13] == 1-seat and z[14] == 0 and maximum == 1000 and
            pal == (11 if case == "palette11" else 12), "ownership or input mode")
    # Evaluate only the three witnessed predicates, at their execution point.
    live_hurt = before[18] == "H"
    guard = 120 <= before[0] <= 159
    plus = pal == 12 and before[11] > 0 and live_hurt and not guard and z[12] == "A" and damage != 0
    reset = pal == 12 and (not live_hurt or guard or before[11] == 0 or before[2] or before[17] == "L")
    condition = (pal == 12 and before[0] != 5050 and live_hurt and before[17] != "L" and
                 (value >= (maximum+2)//3 or value >= (maximum+4)//5 and hits > 20))
    require([g[3] for g in (add, clear, select)] ==
            ["yes" if v else "no" for v in (plus, reset, condition)], "trigger verdict")
    require(x[1] == prepared[2].get("8", 0) and y[1] == x[1]+(damage if plus else 0) and
            value == (0 if reset else y[1]) and hit == condition, "v8 visibility")
    accesses = [e for e in events if e[0] == "V" and e[1] == -2 and e[6:8] == ["v", 8] and
                e[2] in orders[-2][189:192]]
    who = "r" if seat == 0 else "p2"  # Probe actor names follow physical slots.
    require(all(e[3:5] == [who, who] for e in accesses), "foreign v8 access")
    require([(e[5], e[8]) for e in accesses if e[5] != "read"] ==
            ([("add", y[1])] if plus else []) + ([("set", 0)] if reset else []), "writes")
    require(all(e[8] == value for e in accesses if e[5] == "read" and e[2] == SITE), "reads")
    minus, = [e for e in events if e[0:2] == ["P", -1]]
    inits = [e for e in events if e[0:2] == ["I", 5050]]
    body = gates[5050]
    if body:
        require([e[2] for e in body] == orders[5050][:len(body)], "5050 controller order")
    if hit:
        change, = chosen
        init, = inits
        entry, = [e for e in events if e[:2] == ["P", 5050]]
        require(change[2:4] == [SITE, who] and change[4:8] == [before[0], before[1], 5050, seat] and
                minus[2:8] == [5050, 0, False, 0, True, seat] and init[2] == seat and
                entry[2:8] == [5050, 0, False, 0, False, seat] and entry[-1][0][17:19] == ["A", "H"],
                "select, pending or initialized state")
        seq = [events.index(e) for e in (add, clear, select, change, minus, gates[-1][-1], init, entry, body[0])]
        require(seq == sorted(set(seq)) and not any(e[0] == "I" and e[1] == before[0] for e in events),
                "selection order or obsolete initialization")
        require(value < 334 and value >= 200 and hits > 20 and
                [e[8] for e in accesses if e[5] == "read" and e[2] == SITE] == [value, value],
                "second trigger group")
        for detail in (minus[-1], init[-1], entry[-1], body[1][-1]):
            require(detail[0][8:11] == before[8:11] and detail[10] == z[10], "inherited AIR clock")
        require(body[1][3] == "yes" and body[2][3] == "no" and body[3][3] == "direct" and
                body[2][-1][0][8:10] == [5050, 1] and body[2][-1][8:10] == [seat, seat] and
                body[2][-1][10] == [0, 0, 0, -1, 0] and r["detail"][10] == [1, 0, 1, -1, 0],
                "actual ChangeAnim restart")
        if t == 551:
            require(before[0:3] == [5000, 0, False] and before[16] and before[8:11] == [5002, 2, -4]
                    and z[10] == [1, 1, 0, 5, 0] and (x[1], damage, value, hits) == (203, 4, 207, 21),
                    "first eligible damage")
            query, = [e for e in events if e[:3] == ["Q", 5050, "STCOMMON@1859"]]
            require(query[3:] == [who, "recovery", case == "recover"], "actual recovery command")
            if case == "recover":
                target, = [e for e in events if e[:2] == ["S", 5050]]
                require(target[2:8] == ["STCOMMON@1859", who, 5050, 0, 5200, seat] and
                        events.index(query) < events.index(target), "recovery ownership")
    elif t <= 551:
        require(not inits, "misattributed 5050")
    if case == "chain" and t == 561:
        target, = [e for e in events if e[:2] == ["S", 5050]]
        require(target[2:8] == ["STCOMMON@1884", who, 5050, 6, 5100, seat], "landing ownership")
    return dict(case=case, t=t, input=r["input"][seat], state=before[0], time=before[1], ctrl=int(before[2]),
                pending=int(before[16]), anim=before[8], elem=before[9], animTime=before[10], clock=z[10][0],
                shake=before[21], hp=before[4], damage=damage, hits=hits, v8=x[1], after190=y[1], at192=value,
                gates="".join(g[3][0] for g in (add, clear, select)), visited=len(gates[-2]),
                minusOne=minus[2], mTime=minus[3], mCtrl=int(minus[4]), mPending=int(minus[6]),
                chain=timeline(events), body="".join(g[3][0] for g in body), end=end[0], endTime=end[1],
                endCtrl=int(end[2]), endPending=int(end[16]), endAnim=end[8], endElem=end[9],
                endAnimTime=end[10], endClock=r["detail"][10][0], life=end[11])


def project(frames, case, side, moves):
    seat = side-1
    rows, selected, frozen = [], [], []
    next_t = 0
    for meta, r in frames:
        t = r["t"]
        if t < 0:
            continue
        require(t == next_t and r["round"] == 1 and r["pre"][0][1] == 2, "frame continuity")
        next_t += 1
        if t == 0:
            orders = headers(meta, seat, 11 if case == "palette11" else 12)
            require(r["p2"][12] == 0 and r["p1"][11] == 1000, "initial power or life")
        applied = ["".join(k["Keys"] for k in moves if k["Side"] == s and k["From"] <= t <= k["To"])
                   for s in (1, 2)]
        require(r["input"] == applied, "actual human input")
        if t in (11, 96, 181, 266, 351):
            require(r["p2"][:2] == [1000, 1] and r["p2"][12] == 208*(1+(t-11)//85) and
                    r["p1"][11] == 1000, "whiff or power gain")
        if t == 462:
            require(r["p2"][:2] == [2000, 1] and r["p2"][12] == 40, "meter consumption")
        if r["pre"][0][3]:
            frozen.append(t)
            require(not any(e[:2] == ["P", -2] for e in r["events"]), "global active in super freeze")
        if any(e[:3] == ["S", -2, SITE] for e in r["events"]):
            selected.append(t)
        if t in WINDOW:
            rows.append(tick(r, case, seat, orders))
    require(next_t == 574 and frozen == list(range(465, 490)) and selected == EXPECTED[case],
            "capture window, freeze or selection drift")
    check_rows(rows, case)
    return rows


def check_rows(rows, case):
    require([r["t"] for r in rows] == list(WINDOW) and all(r["case"] == case for r in rows), "row set")
    at = {r["t"]: r for r in rows}
    for row in rows:
        t = row["t"]
        hit = t in EXPECTED[case]
        require(row["visited"] == (192 if hit else 249) and not row["hp"] and
                row["gates"].endswith("y" if hit else "n"), "cutoff")
        if hit:
            require((row["minusOne"], row["mTime"], row["mCtrl"], row["mPending"]) == (5050, 0, 0, 1)
                    and row["chain"].startswith("-4|-3|-2|S-2>5050|-1|I5050|5050|") and
                    row["chain"].count("|I5050|") == 1 and row["endAnim"] == 5050 and
                    row["endClock"] == 1 and row["endCtrl"] == 0, "pending, init or clock")
    if case == "palette11":
        require(at[551]["hits"] == 21 and at[551]["damage"] == 4 and at[551]["end"] == 5000 and
                all(not r["at192"] and "S-2>5050" not in r["chain"] for r in rows), "palette control")
        return
    require(at[549]["hits"] == 20 and at[549]["at192"] == 203 and at[549]["end"] == 5000 and
            at[551]["hits"] == 21 and at[551]["at192"] == 207, "hit threshold")
    if case == "recover":
        require(at[551]["input"] == "xa" and at[551]["chain"].endswith("5050|S5050>5200|I5200|5200|-10")
                and at[551]["body"] == "nyndy" and at[551]["end"] == 5200 and at[552]["damage"] == 0
                and at[552]["endPending"] == 1, "body recovery vs -1 override")
    else:
        require(at[551]["end"] == 5050 and at[551]["endTime"] == 1 and at[551]["body"] == "nyndnnn"
                and at[552]["state"] == 5050 and at[552]["visited"] == 249
                and at[561]["chain"].endswith("5050|S5050>5100|I5100|5100|-10")
                and at[561]["endAnim"] == 5100 and at[562]["at192"] == 0, "landing route")


def report(out, results, dependencies, proof, compare):
    rows = []
    for case in EXPECTED:
        require(results[case, 1] == results[case, 2], "mirrored projections differ")
        rows.extend(results[case, 1])
    buf = io.StringIO()
    writer = csv.DictWriter(buf, list(rows[0]), lineterminator="\n")
    writer.writeheader()
    writer.writerows(rows)
    csv_text = buf.getvalue()
    receipt = dict(audit=AUDIT, engine=PIN, binary=proof["binary"], go=proof["go"],
                   dllSha256=sorted(proof["dll"].values()), observer=proof["observedSources"], common=proof["fallback"],
                   selectionTicksPerSeat=EXPECTED, source=dependencies, version=[0, 5], seats=[1, 2],
                   inputFramesPerRun=574, projectionFramesPerRun=len(WINDOW),
                   projectionSha256=hashlib.sha256(csv_text.encode("ascii")).hexdigest())
    records = dict(frames=csv_text, receipt=json.dumps(receipt, sort_keys=True, indent=2)+"\n")
    for label, text in records.items():
        name = label + (".csv" if label == "frames" else ".json")
        (out / name).write_text(text, encoding="ascii", newline="\n")
        if compare:
            require((DOC / name).read_text("ascii") == text, "evidence changed")
    print("Six native matches, 486 projected ticks. No converted or installed root.")
