"""Reject unaccounted pre-190 dependencies in the witnessed D6 scenarios.

This is a verifier of private native captures. Nothing here supplies inputs
to BattleSimulation or authorizes the importer to omit a controller.
"""
from collections import Counter
import json

import real_duel
import real_trace
import reversal_trace as d7
from hit_observer import digest, one, ordered, table
from native import AUDIT, PIN, ROOT, require

DOC = ROOT / "docs/r19-root-reversal-state-runtime"
MAX = (1 << 31) - 1


def bounded(draw, lo, hi):
    """The pinned engine's Rand for short inclusive integer ranges only."""
    require(0 < draw < MAX and 1 < hi - lo + 1 <= MAX, "unsupported Rand domain")
    return lo + draw // (MAX // (hi - lo + 1) + 1)


def verify_draws(incoming, draws, outgoing):
    """Check every shared stream advance, including unowned system draws."""
    require(0 < incoming < MAX, "seed outside observed domain")
    for draw in draws:
        require(draw == (incoming * 16807) % MAX, "missing or reordered shared random draw")
        incoming = draw
    require(incoming == outgoing, "unobserved random consumer")


def sound_gates(draws, damage, assignment, verdicts):
    # Life > 0, no guard posture, and the observed peer's attribute group.
    # 52 rolls *before* the damage gate, 53 only after it.
    require([i for i, _ in draws] == ([33, 52, 53] if damage > 0 else [33, 52]), "RNG sites")
    require(assignment == bounded(draws[0][1], 95, 105), "VarRandom mapping")
    sound = damage > 0 and bounded(draws[-1][1], 0, 999) % 2 == 1
    require(verdicts == ["no", "yes" if sound else "no"], "sound trigger outcome")


def effect_pair(side, power, counts, verdicts):
    # In this single-player window fvar(30)=1, v57=3000, power is below 2000.
    require(side in (1, 2) and 0 <= power < 2000, "meter domain")
    require([key for key, _ in counts] == [4530, 4531] and
            all(n in (0, 1) for _, n in counts), "meter effect reads")
    selected = [counts[0][1] == 0 and (side == 1 or power < 1000),
                counts[1][1] == 0 and power >= 1000]
    require(verdicts == ["yes" if b else "no" for b in selected], "side-specific meter")


def check_vars(access, palette, high):
    # Read tuples are (site, operation, index, value, key-present).
    require([a[0] for a in access] == sorted(a[0] for a in access), "reordered variable access")
    required = [i for i, op, k, _, _ in access if k == 53 and i <= 15 and op == "read"]
    require(required == ([13, 14, 15] if palette == 12 else []), "previous v53 visibility")
    seen = set()
    writes = []
    for i, op, k, value, present in access:
        if op != "read":
            writes.append((i, op, k, value, present))
        elif k in (51, 52, 53):
            require(value == 0 and present == (k == 53), "missing slot vs present zero")
            seen.add((i, k))
        elif i == 172:
            require((k, value, present) == (45, 1, True), "wrong target gate")
            seen.add((i, k))
    require({(165, 52), (166, 51), (167, 51), (172, 45)} <= seen, "missing command or target read")
    require(writes == [(154, "set", 53, 0, True), (156 + high, "set", 58, int(high), True),
                       (170, "set", 45, 1, True)], "prefix variable order")


def hit_frame(row, seat, index, actor, case):
    ev = row["events"]
    cut = one(ev, "G", -2, "ST1@2379")
    before, _, maximum, damage, _, owner, palette = cut[-1][:7]
    power = before[12]
    require(owner == seat and before[11]*100 > 25*maximum and not 120 <= before[0] <= 154 and
            cut[-1][12] == "A", "outside hit window")
    prefix = ev[:ev.index(cut)]
    require(not any(e[0] == "dep" and e[1] == -3 and e[4] == "rng" and e[3] == actor
                    for e in prefix), "AI consumed RNG")
    activate = one(prefix, "dep", -3, "ST2@3", actor, "helper", actor)
    dependent = [e for e in prefix if e[:4] == ["V", -3, "ST2@3", actor] and e[4] != actor]
    present = case != "recover" or row["t"] <= 551
    require(activate[-2:] == [21250, int(present)] and len(dependent) == int(present), "AI helper count")
    if present:
        read, = dependent
        require(read[4].startswith(f"{seat+1}h21250#") and read[5:] == ["read", "v", 59, 0, False],
                "AI helper dependency")
        ordered(prefix, activate, read, one(prefix, "G", -3, "ST2@3"))
        if case == "recover" and row["t"] == 551:
            local = one(ev, "V", 20000, "ST0@243", read[4], read[4], "set", "v", 59, -1)
            ordered(ev, read, one(ev, "S", 5050), local,
                    one(ev, "V", 20000, "ST0@258", read[4], actor, "read", "v", 59, 0, False))
    gates = {index[e[2]]: e[3] for e in prefix if e[:2] == ["G", -2]}
    require(list(gates) == list(range(1, 190)), "partial -2 prefix")
    reads = [(index[e[2]], e[4], *e[6:]) for e in prefix if e[:2] == ["dep", -2] and e[3] == actor]
    require(all(e[5] == actor for e in prefix if e[:2] == ["dep", -2] and e[3] == actor
                and e[4] != "rng"), "redirected count")
    access = [(index[e[2]], e[5], *e[7:]) for e in prefix if e[:2] == ["V", -2] and
              e[3:5] == [actor, actor] and e[6] == "v"]
    check_vars([a for a in access if a[2] in (45, 51, 52, 53, 58)], palette, power >= 1000)
    assignment, = [a[3] for a in access if a[:3] == (33, "set", 50)]
    draws = [(i, n) for i, k, _, n in reads if k == "rng"]
    sound_gates(draws, damage, assignment, [gates[52], gates[53]])
    # 192's early return prevents the post-cut VarRandom, shifting the next tick.
    stream = [e for e in row["pre"] + ev if e[0] == "dep" and e[4] == "rng"]
    expected = [i for i, _ in draws] + ([] if d7.select(ev, "S", -2) else [200])
    require(stream and stream[0][1] == -2 and stream[0][3] == d7.who(1-seat) and
            [(e[1], e[3], index.get(e[2])) for e in stream[1:]] == [(-2, actor, i) for i in expected],
            "other seat, root, or post-cut RNG order")
    write = one(prefix, "V", -2, stream[1][2], actor, actor, "set", "v", 50)
    first_sound = one(prefix, "G", -2, stream[2][2])
    ordered(prefix, stream[1], write, stream[2], first_sound)
    if damage > 0:
        ordered(prefix, first_sound, stream[3], one(prefix, "G", -2, stream[3][2]))
    require(row["pre"][-1][2]["57"] == 3000, "meter limit")
    pair = (71, 72) if seat == 0 else (76, 77)
    counts = [(id_, n) for i, k, id_, n in reads if k == "effect" and i in pair]
    effect_pair(seat+1, power, counts, [gates[i] for i in pair])
    require([(i, id_, n) for i, k, id_, n in reads if k == "helper"] == [(153, 31250, 1)] and
            gates[153] == "no", "wrong helper instance")
    targets = [(i, id_, n) for i, k, id_, n in reads if k == "target"]
    relation = one(prefix, "relation")
    require(gates[172] == "no" and relation[1] == 1 and not relation[2] and
            (172, -1, 0) in targets and all(n == 0 for _, _, n in targets), "target direction")
    require((relation[3] or []) == ([relation[4]] if row["t"] >= 495 else []), "peer target timeline")
    ordered(ev, relation, one(ev, "G", -2, "ST1@2187"), cut)
    return reads, relation[4] in (relation[3] or []), 200 in expected, present


def spawn(row, actor, orders, children):
    """Bind both native instances. The id expression changes during the intro."""
    ev = row["events"]
    gates = d7.select(ev, "G", -2, orders[-2][152])
    if not gates or gates[0][3] != "yes":
        return
    tick = row["begin"]
    expected = {0: 10000, 29: 31250}
    require(tick in expected and row["t"] < 0, "unexpected command helper")
    hid = expected[tick]
    require(row["vars"][0].get("27", 0) == hid-10000 and "27" not in row["pre"][-1][2],
            "pre-helper ID")
    read = one(ev, "dep", -2, orders[-2][152], actor, "helper", actor)
    require(read[-2:] == [hid, 0], "missing helper check")
    if tick:
        assign = one(ev, "V", -2, orders[-2][20], actor, actor, "set", "v", 27)
        require(assign[8] == 21250, "helper ID source")
        ordered(ev, assign, read, gates[0])
    new, = {e[1] for e in d7.select(ev, "child")} - set(children)
    require(new.startswith(f"{1 if actor == 'r' else 2}h{hid}#"), "child owner")
    children.append(new)


def child_frame(events, children, sites):
    require(len(children) == 2, "both helpers must exist")
    checks = d7.select(events, "child")
    require([(e[1], e[2]) for e in checks] == [(c, s) for c in children for s in sites],
            "missing or reordered child gates")
    require(all(e[3] == "no" for e in checks), "non-inert command helper")


def parent_control(row, actor, children, sites, source):
    ev, t = row["events"], row["t"]
    first, second = children
    has_target = 15 <= t <= 36
    relation = one(ev, "relation")
    count = one(ev, "dep", -2, source[-2][38], actor, "target", actor)
    require(len(relation[2] or []) == int(has_target) and count[-2:] == [-1, int(has_target)],
            "target lifespan")
    if t == 14:
        require(one(ev, "M", "hit")[5:9] == [0, -1, 0, 1], "ordinary contact")
    if t in (18, 28, 29):
        writer = second if t == 28 else first
        passed = one(ev, "childCommand", writer, sites[19])
        write = one(ev, "V", 12000, sites[19], writer, actor, "set", "v", 12, 30)
        ordered(ev, one(ev, "P", -1), passed, one(ev, "child", writer, sites[19], "yes"), write)
        if t == 28:
            ordered(ev, one(ev, "V", 12000, sites[25], first, actor, "set", "v", 12, 0),
                    one(ev, "V", 12000, sites[19], second, actor, "read", "v", 12, 0, True),
                    write, one(ev, "V", 12000, sites[25], second, actor, "set", "v", 12, 0))
        else:
            ordered(ev, write, one(ev, "V", 12000, sites[19], second, actor, "read", "v", 12, 30, True))
    if t in (25, 28, 29, 39):
        site = source[-1][18]
        prior = one(ev, "V", -1, site, actor, actor, "read", "v", 12)
        require(prior[8:] == [0 if t == 29 else 30, True], "next -1 visibility")
        if t == 39:
            query = one(ev, "Q", -1, site, actor)
            change = one(ev, "S", -1)
            require(not query[5] and change[2] == site and change[6] == 1100, "buffered route")
            ordered(ev, query, prior, one(ev, "G", -1, site, "yes"), change, one(ev, "I", 1100),
                    one(ev, "V", 12000, sites[25], first, actor, "set", "v", 12, 0))
    return has_target


def observe(sample, folder, case, side, orders):
    from reversal_prefix_probe import control

    actor = d7.who(side-1)
    source = orders[-2]
    index = {site: i for i, site in enumerate(source, 1)}
    parent = case == "parent"
    spec = control(side) if parent else d7.probe.plan(case, side)
    children, writes, targets, clocks, evidence = [], [], [], [], []
    last, active = 191702, 0
    totals, by_actor = Counter(), Counter()
    for frame, (meta, row) in enumerate(sample.frames(folder / "trace.gz")):
        if frame == 0:
            child, = [e[4] for e in meta["loads"] if e[0] == "def" and e[2] == 12000]
            compiled = real_trace.headers(meta, side - 1, spec.get("pal", 12))
            require(len(child) == 27 and all(compiled[n] == orders[n] for n in orders),
                    "native source mismatch")
        t = row["t"]
        require(row["begin"] == frame and row["pre"][0][4] == last, "shared frame seed")
        if t >= 0:
            require(t == active and row["round"] == 1, "nonconsecutive active ticks")
            active += 1
        ev = row["pre"] + row["events"]
        rng = [e for e in ev if e[0] == "dep" and e[4] == "rng"]
        end = one(ev, "endSeed")[1]
        verify_draws(last, [e[-1] for e in rng], end)
        roles = ["watched" if e[3] == actor else "peer" if e[3] == d7.who(2-side)
                 else "unscoped" if e[3] == "-" else "helper" for e in rng]
        by_actor.update(roles)
        clocks.append([last, end, roles])
        last = end
        spawn(row, actor, orders, children)
        for e in ev:
            if e[0] == "V" and e[4] == actor and e[5] != "read" and e[3] != actor:
                require(parent and e[1] == 12000 and e[5:8] == ["set", "v", 12], "foreign write")
                writes.append([t, children.index(e[3]), child.index(e[2])+1, e[8]])
        if parent:
            if t >= 0:
                expected = ["".join(k["Keys"] for k in spec["moves"] if k["Side"] == s and
                                    k["From"] <= t <= k["To"]) for s in (1, 2)]
                require(row["input"] == expected, "parent control input")
                if parent_control(row, actor, children, child, orders):
                    targets.append(t)
            continue
        if t not in real_trace.WINDOW:
            continue
        child_frame(ev, children, child)
        reads, incoming, after, ai = hit_frame(row, side-1, index, actor, case)
        totals.update(k for _, k, _, _ in reads)
        totals["effectNonZero"] += sum(k == "effect" and n > 0 for _, k, _, n in reads)
        totals["soundDraws53"] += sum(k == "rng" and i == 53 for i, k, _, _ in reads)
        totals["peerTargetsRoot"] += incoming
        totals["postCutDraws200"] += after
        totals["aiHelperPresent"] += ai
        totals["outsideRng"] += sum(e[3] != actor for e in rng)
        evidence.append([t, reads, incoming])
    require(active == spec["stop"]+1 and len(children) == 2, "incomplete observation")
    summary = dict(case=case, side=side, frames=len(clocks), draws=dict(by_actor),
                   stream=digest(json.dumps(clocks)), parentWrites=writes)
    if parent:
        require(writes == [[18, 0, 20, 30], [28, 0, 26, 0], [28, 1, 20, 30],
                           [28, 1, 26, 0], [29, 0, 20, 30], [39, 0, 26, 0]], "parent write sequence")
        summary.update(targetWindow=[targets[0], targets[-1]], bufferedChoice=[39, 19, 1100])
    else:
        require(len(evidence) == len(real_trace.WINDOW), "hit observations")
        summary.update(reads=dict(totals), hitWindow=digest(json.dumps(evidence)))
    return summary


def helper_source(archives):
    # Check the witness and its ten-tick release against the actual command
    # declaration without publishing command names or source lines.
    from reversal_source import ACTOR, contains, d, rows, tree, parsed, triggers

    pin = d.references()["standard"][ACTOR]
    path, = [p for p in archives if d.batch.digest(p) == pin["archiveSha256"]]
    sources, air, _, _ = d.batch.archive_inputs(path)
    ir = d.build_ir(sources, air)
    ai = rows(ir, 20000)
    require(ai[2]["type"] == "destroyself" and contains(tree(ai[2]["condition"]),
            ("=", ("var", 59), ("-", 1))), "AI helper retirement")
    child = rows(ir, 12000)
    node = tree(child[19]["condition"])
    key, = node[2][2]
    declaration, = [dict(c["entries"]) for c in ir["commands"]
                    if dict(c["entries"])["name"].strip('"') == key]
    root = ("", "root", ("var", 12))
    route = rows(ir, -1)[18]
    require(triggers(route, "triggerall")[0] == ("||", ("=", "command", (key,)), ("=", ("var", 12), 30))
            and parsed(route, "value") == 1100 and rows(ir, -2)[199]["type"] == "varrandom",
            "nonlocal dependencies")
    require(node == ("&&", ("&&", ("!", ("", "root", "ctrl")), ("!", root)),
                     ("=", ("", "root", "command"), (key,))) and
            declaration["command"].replace(" ", "") == "~D,DF,F,x" and
            [child[i]["type"] for i in (19, 25)] == ["parentvarset"]*2 and
            [parsed(child[i], "var(12)") for i in (19, 25)] == [30, 0], "parent command")
    require(tree(child[22]["condition"]) == ("!=", ("var", 1), root) and
            parsed(child[22], "var(1)") == root and child[23]["type"] == "varadd" and
            parsed(child[23], "var(2)") == 1 and tree(child[23]["condition"]) == ("var", 1) and
            all(tree(c["condition"]) == (">", ("var", 2), 10) for c in child[24:27]),
            "child timer")


def publish(out, sample, proof, archives, check):
    from reversal_source import review

    old = json.loads((d7.DOC / "receipt.json").read_bytes())
    source = review(archives)
    helper_source(archives)
    orders = source.pop("orders")
    require(proof["pin"] == old["pin"] == PIN and proof["fallback"] == old["common"] and
            sorted(proof["dll"].values()) == old["dll"] and source == old["source"], "D7 anchors")
    results, legacy, hits = [], [], []
    for case in ("parent", *real_duel.CASES):
        pair = []
        for side in (1, 2):
            folder = out / f"{case}{side}"
            results.append(observe(sample, folder, case, side, orders))
            if case != "parent":
                original = d7.inspect(sample, folder, case, side, orders)
                hits.extend((side, row) for row in original[1])
                pair.append(original)
        if pair:
            d7.compare_seats(case, *pair)
            legacy.extend(pair[0][0])
    require(digest(table(legacy)) == old["d5Projection"] and
            digest(json.dumps(hits, separators=(",", ":"))) == old["allPrefixValues"],
            "extra probes changed D7 observations")
    receipt = dict(pin=PIN, audit=AUDIT, observer=proof["observedSources"], go=proof["go"],
                   prior=digest(json.dumps(old, sort_keys=True)), results=results, admitted=False)
    text = json.dumps(receipt, sort_keys=True, indent=2) + "\n"
    (out / "prefix.json").write_text(text, encoding="ascii", newline="\n")
    if check:
        require((DOC / "prefix.json").read_text("ascii") == text, "changed dependency receipt")
    print("D8 pre-190 observations verified. No imported route admitted.")
