"""Verify observed dynamic births and post-action clocks; never feed traces to the game."""
import argparse
import hashlib
import json
from pathlib import Path
import re

import command_birth_probe as capture
import command_helper_projection as d9
import reversal_prefix as d8
import reversal_trace as d7
from hit_observer import one, ordered
from native import PIN, ROOT, require
from reversal_trace import select, who

DOC = ROOT / "docs/r19-root-command-helper-source-birth"


def check_site(events, actor, site, value, live):
    """Require two distinct expression evaluations only on the creation path."""
    hid = 10000 + (value or 0)
    count = live.count(hid)
    read = ["V", -2, site, actor, actor, "read", "v", 27, value or 0, value is not None]
    expected = [
        ["V", -2, site, actor, actor, "read", "v", 59, 0, False],
        read, ["dep", -2, site, actor, "helper", actor, hid, count],
        ["G", -2, site, "no" if count else "yes"],
    ]
    actual = [e for e in events if e[0] in ("G", "V", "dep", "born") and e[1:3] == [-2, site]]
    require(count <= 1 and actual[:4] == expected, "missing or misordered helper query")
    if count:
        require(len(actual) == 4, "duplicate creation")
        return hid, count, None
    require(len(actual) == 6 and actual[4] == read, "no observed creation or second ID read")
    born = actual[5]
    seat = 1 if actor == "r" else 2
    require(len(born) == 10 and born[:4] == ["born", -2, site, actor] and
            re.fullmatch(rf"{seat}h{hid}#\d+", born[4]) and born[5:7] == [hid, 12000] and
            born[7] == born[8] and born[9] == 0, "birth identity, state, owner or initial age")
    return hid, count, born[4]


def verify_time(previous, before, after, paused, hit_pause):
    require(previous == before and after == before + int(not paused and not hit_pause),
            "child time continuity or local pause")


def phases(events, orders, frozen, hp, actor):
    """Validate all three native global streams, including legitimate early exits."""
    expected = [-4, -10] if frozen else [-4, -3, -2, -1, -10]
    require([e[1] for e in select(events, "P") if e[1] < 0] == expected, "global passes")
    root_start = one(events, "action", "enter", actor)
    root_end = one(events, "action", "exit", actor)
    ordered(events, root_start, one(events, "P", -4), one(events, "P", -10), root_end)
    for n in (-3, -2, -1):
        gates = select(events, "G", n)
        changes = select(events, "S", n)
        sites = orders[n] if not frozen else []
        if changes:
            change, = changes
            require(change[3] == actor and gates and gates[-1][2:4] == [change[2], "yes"],
                    "unexplained early return")
            sites = sites[:sites.index(change[2])+1]
        if hp:
            if n == -2:
                sites = sites[7:]  # first seven are direct assignments omitted by the engine
            if n == -1:
                sites = []
        require([e[2] for e in gates] == sites, f"skipped or reordered {n} prefix")
        if gates:
            ordered(events, one(events, "P", n), gates[0])
            following = one(events, "P", n+1 if n < -1 else -10)
            ordered(events, gates[-1], following)
    bodies = [e for e in select(events, "P") if e[1] >= 0]
    if bodies:
        command_gates = select(events, "G", -1)
        ordered(events, one(events, "P", -1), *command_gates[-1:], bodies[0], one(events, "P", -10))
    return root_start, root_end


def birth_step(row, actor, orders, live, previous):
    events = row["events"]
    a, b = row["pre"][-1], row["pre"][0]
    frozen, hp = a[1][3:5]
    root, end = phases(events, orders, frozen, hp, actor)
    set_site, spawn_site = orders[-2][20], orders[-2][152]
    before = a[2].get("27")
    value = row["vars"][0].get("27")
    require(before == previous, "missing v27 carry")
    assigns = [e for e in events if e[0] == "V" and e[4] == actor and
               e[5] != "read" and e[6:8] == ["v", 27]]
    writes = select(events, "G", -2, set_site)
    reads = select(events, "G", -2, spawn_site)
    expected = before
    if writes:
        eligible = b[1] in (1, 2) and not hp
        should_set = eligible and not before
        require(writes[0][3] == ("hitpause" if hp else "yes" if should_set else "no"),
                "round gate or HitPause policy")
        ctx = select(events, "ctx")
        require(select(ctx, "ctx", "round") == ([] if hp else [["ctx", "round", actor, b[1]]]),
                "round trigger mismatch")
        expected_read = [["V", -2, set_site, actor, actor, "read", "v", 27,
                          before or 0, before is not None]] if eligible else []
        require(select(events, "V", -2, set_site, actor, actor, "read") == expected_read,
                "round short circuit or missing-key mismatch")
        if should_set:
            expected = 21250
            peer = who(1 if actor == "r" else 0)
            require([e[1:] for e in ctx[1:]] == [
                ["partners", actor, 0], ["equal", actor, True],
                ["enemies", actor, 1], ["equal", actor, True],
                ["author", peer, None], ["equal", actor, False],
                ["name", peer, None], ["equal", actor, False]], "unsupported team or peer")
            ordered(events, expected_read[0], writes[0],
                    one(events, "V", -2, set_site, actor, actor, "set", "v", 27, expected, True))
        else:
            require(not any(e[1] in ("partners", "enemies", "author", "name") for e in ctx),
                    "unexpected team lookup")
    require(value == expected and len(assigns) == int(expected != before), "v27 changed externally")
    if not reads:
        require(not select(events, "born", -2, spawn_site) and not select(events, "dep", -2, spawn_site),
                "creation past cutoff")
        return None, None, None
    hid, count, child = check_site(events, actor, spawn_site, value, [x["id"] for x in live.values()])
    if child:
        born = one(events, "born", -2, spawn_site)
        require(root[7] == born[7] and child not in live, "birth actor identity")
        first_read = one(events, "V", -2, spawn_site, actor, actor, "read", "v", 59)
        ordered(events, writes[0], *assigns, first_read, reads[0], born, one(events, "P", -1), end,
                one(events, "action", "enter", child))
        live[child] = dict(id=hid, born=row["begin"], time=0, v1=None, v2=None,
                           pauseRemaining=d8.MAX, superRemaining=d8.MAX)
    return hid, count, child


def local_values(action):
    return (action[9] if action[10] else None, action[11] if action[12] else None)


def children_step(row, actor, live, sites, previous):
    events = row["events"]
    prior = one(events, "action", "exit", actor)
    require(previous == row["pre"][-1][2].get("12"), "parent carry")
    writes = []
    for e in row["pre"] + events:
        if e[0] == "V" and e[4] == actor and e[6:8] == ["v", 12] and e[5] != "read":
            require(e[1] == 12000 and e[3] in live and e[5] == "set" and e[9],
                    "non-child parent write")
            writes.append([live[e[3]]["id"], sites.index(e[2])+1, e[8]])
    result = writes[-1][-1] if writes else previous
    require(result == row["vars"][0].get("12"), "parent reset or missed write")
    actions = [e[2] for e in select(events, "action", "enter") if e[3] == 12000]
    require(actions == list(live), "command objects missing or reordered")
    for name, obj in live.items():
        enter, leave = [one(events, "action", phase, name) for phase in ("enter", "exit")]
        require(enter[3] == leave[3] == 12000 and enter[7:9] == leave[7:9] and
                enter[7] == int(name.split("#")[1]) and enter[8] == one(events, "action", "enter", actor)[7],
                "object identity changed")
        require(local_values(enter) == (obj["v1"], obj["v2"]), "register presence or value changed")
        verify_time(obj["time"], enter[4], leave[4], enter[5], enter[6])
        gates = select(events, "child", name)
        require([e[2] for e in gates] == ([] if enter[5] else sites), "missing command-helper prefix")
        ordered(events, prior, enter, *gates, leave)
        for e in select(events, "V", 12000):
            if e[3] == name and e[5] != "read":
                ordered(events, enter, one(events, "child", name, e[2], "yes"), e, leave)
        pause, super_pause = row["pre"][0][2:4]
        obj["pauseRemaining"] -= int(pause > 0)
        obj["superRemaining"] -= int(super_pause > 0)
        require(enter[13:] == leave[13:] == [obj["pauseRemaining"], obj["superRemaining"]],
                "incorrect remaining helper grants")
        obj["time"] = leave[4]
        obj["v1"], obj["v2"] = local_values(leave)
        prior = leave
    return writes, result


def body_step(row, sites, route, actor):
    events = row["events"]
    passed = []
    calls = select(events, "P", 1100)
    if calls:
        run, = calls
        gates = select(events, "G", 1100)
        require([e[2] for e in gates] == sites and len(sites) == 5, "body prefix")
        ordered(events, one(events, "P", -1), run, *gates, one(events, "P", -10),
                one(events, "action", "exit", actor))
        passed = [i for i, gate in enumerate(gates, 1) if gate[3] == "yes"]
        require(passed == ({0: [1], 13: [2, 3, 4]}.get(run[3], [])), "body trigger drift")
        if run[3] == 0:
            sound = one(events, "soundCall", sites[0])
            require(sound[2:] == [1, 3, -1], "sound arguments")
            ordered(events, one(events, "S", -1, route), one(events, "I", 1100), run,
                    gates[0], sound, one(events, "soundMuted", sites[0]), gates[1])
    return passed


def check_trial(sample, out, case, side, orders, dest):
    actor = who(side-1)
    folder = out / f"{case}{side}"
    live, rows, births, streams = {}, [], [], []
    last = 191702
    value = parent = None
    active = 0
    spec = capture.d8.control(side) if case in ("parent", "shift") else capture.probe.plan(case, side)
    for tick, (meta, row) in enumerate(sample.frames(folder / "trace.gz")):
        if not tick:
            require(meta["seed"] == last, "unexpected seed")
            child, = [e[4] for e in meta["loads"] if e[0] == "def" and e[2] == 12000]
            body, = [e[4] for e in meta["loads"] if e[0] == "def" and e[2] == 1100]
            compiled = d8.real_trace.headers(meta, side-1, spec.get("pal", 12))
            require(all(compiled[n] == orders[n] for n in orders), "native source order")
        t = row["t"]
        pre, events = row["pre"], row["events"]
        b, a = pre[0], pre[-1]
        intro, ctrl, wait = one(pre, "intro")[1:]
        require(row["begin"] == tick and b[4] == last and row["round"] == 1, "clock or seed gap")
        require(ctrl == 4 and wait == (35 if case == "shift" else 30) and
                b[1] == (0 if intro > ctrl+1 else 1 if intro > 0 else 2), "round HUD")
        if not tick:
            require(intro == wait+ctrl, "initial intro phase")
            if case in ("parent", "shift", "late"):
                intro_sites, = [e[4] for e in meta["loads"] if e[0] == "def" and e[2] == 192]
                opening = one(events, "P", 192)
                finish = one(events, "P", -10)
                require(opening[3] == 0 and opening[-1][0][19] == 0 and finish[-1][0][19] == 120,
                        "intro Pause issuer or grant")
                ordered(events, one(events, "P", 5900),
                        one(events, "R", 5900, "STCOMMON@2493", actor, actor, "v", 0, 59, 0),
                        one(events, "S", 5900, "STCOMMON@2503"), one(events, "P", 190),
                        one(events, "S", 190, "STCOMMON@1277"), opening,
                        one(events, "G", 192, intro_sites[3], "yes"), finish)
        elif rows[-1]["intro"] > ctrl+1:
            require(intro == rows[-1]["intro"]-1, "pre-intro countdown")
        if case in ("parent", "late", "shift") and t < 0:
            require(b[2:4] == [121-tick if 1 <= tick <= 120 else 0, 0] and not a[1][3],
                    "opening pause duration or root movement")
        if b[1] == 2:
            require(t == active and row["input"] == [
                "".join(m["Keys"] for m in spec["moves"] if m["Side"] == s and m["From"] <= t <= m["To"])
                for s in (1, 2)], "input or active tick mismatch")
            active += 1
        else:
            require(t == -1, "unexpected active tick")
        rng = [e for e in pre + events if e[0] == "dep" and e[4] == "rng"]
        end = one(events, "endSeed")[1]
        d8.verify_draws(last, [e[-1] for e in rng], end)
        streams.append([last, end, [e[1:4] + [e[-1]] for e in rng]])
        last = end
        hid, count, new = birth_step(row, actor, orders, live, value)
        if new:
            births.append([tick, hid])
        if new and len(live) == 2 and case in ("parent", "shift", "late"):
            ai = one(events, "born", 192, "STCOMMON@1347", actor)
            require(ai[5:7] == [row["vars"][0]["27"], 20000], "incorrect sibling identity")
            ordered(events, one(events, "born", -2, orders[-2][152]), one(events, "P", -1),
                    one(events, "P", 192), ai, one(events, "action", "exit", new),
                    one(events, "action", "enter", ai[4]))
        if case in ("parent", "shift") and t >= 0:
            d8.parent_control(row, actor, list(live), child, orders)
        value = row["vars"][0].get("27")
        writes, parent = children_step(row, actor, live, child, parent)
        route = orders[-1][18]
        query = select(events, "V", -1, route, actor, actor, "read", "v", 12)
        if query:
            read, = query
            carried = a[2].get("12")
            require(read[8:] == [carried or 0, carried is not None], "route read stale or foreign parent")
            ordered(events, one(events, "P", -1), read, one(events, "G", -1, route))
        selected = bool(select(events, "S", -1, route))
        passed = body_step(row, body, route, actor)
        command, = [e[-1].get("reppux", 0) for e in select(pre, "C")]
        rows.append(dict(abs=tick, t=t, roundState=b[1], intro=intro, pause=b[2], super=b[3],
                         hpIn=a[1][4], hpOut=row["p1"][4], v27=value, id=hid, count=count,
                         routeRead=query[0][8] if query else None, selected=selected,
                         command=command, v12=parent, children=[obj.copy() for obj in live.values()],
                         writes=writes, body=passed))
    require(active == spec["stop"]+1 and births == [[0, 10000], [wait-1, 31250]], "incomplete births")
    positive = case in ("parent", "shift")
    require([r["t"] for r in rows if r["selected"]] == ([39] if positive else []), "unexpected route")
    if positive:
        require([(r["t"], r["body"]) for r in rows if r["body"]] == [(39, [1]), (52, [2, 3, 4])],
                "incomplete body window")
    payload = json.dumps(rows, separators=(",", ":")).encode("ascii")
    (dest / f"{case}{side}.json").write_bytes(payload)
    core = [{k: v for k, v in r.items() if k != "intro"} for r in rows if r["t"] <= 51]
    return dict(case=case, seat=side, frames=len(rows), activeStart=len(rows)-active,
                coreSha256=hashlib.sha256(json.dumps(core, separators=(",", ":")).encode("ascii")).hexdigest(),
                births=births, frameSha256=hashlib.sha256(payload).hexdigest(),
                stream=d8.digest(json.dumps(streams, separators=(",", ":"))),
                gates153=sum(r["id"] is not None for r in rows),
                pausedActions=sum(r["pause"] > 0 or r["super"] > 0 for r in rows),
                hitPause=sum(r["hpIn"] > 0 for r in rows),
                endTimes=[c["time"] for c in rows[-1]["children"]])


def compare_parent(sample, old, fresh, side):
    """Match the complete pre/post payloads, dropping just the six new tap types."""
    path = Path(f"parent{side}/trace.gz")
    original = sample.frames(old / path)
    current = sample.frames(fresh / path)
    taps = {"intro", "action", "born", "ctx", "soundCall", "soundMuted"}
    for i, ((m, a), (n, b)) in enumerate(zip(original, current, strict=True)):
        if not i:
            # Go may enumerate independent files in a different order. Never
            # sort the controller stream of any definition.
            for meta in (m, n):
                meta["loads"] = sorted(meta["loads"], key=lambda e: e[1])
            require(m == n, "changed source definitions, input metadata or seed")
        for key in ("pre", "events"):
            b[key] = [e for e in b[key] if e[0] not in taps]
        require(a == b, f"D8 native drift at seat {side}, tick {i}")


def verify_legacy(sample, out, old, archives, proof, orders):
    from command_helper_birth import verify_common

    verify_common(out)
    d8.publish(out, sample, proof, archives, False)
    prefix = json.loads((d8.DOC / "prefix.json").read_bytes())
    rerun = json.loads((out / "prefix.json").read_bytes())
    # Only these observer sources changed. Every result and RNG fingerprint
    # must remain identical under the new read-only taps.
    changed = {k for k in rerun["observer"] if rerun["observer"][k] != prefix["observer"][k]}
    require(changed == {"char.go", "bytecode.go", "root_probe.go"} and
            dict(rerun, observer=prefix["observer"]) == prefix, "D8 receipt drift")
    d9doc = json.loads((ROOT / "docs/r19-root-command-helper-runtime/native.json").read_bytes())
    for side in (1, 2):
        compare_parent(sample, old, out, side)
        expected = d9doc["samples"][side-1]
        item = d9.receipt(out, side, prefix)
        require(dict(item, rawSha256=expected["rawSha256"]) == expected, "D9 row or write drift")
    for case in ("late", "pause", "super"):
        pair = [d7.inspect(sample, out / f"{case}{side}", case, side, orders) for side in (1, 2)]
        d7.compare_seats(case, *pair)


def publish(args):
    from reversal_source import review

    out = args.capture.resolve()
    dest = args.dest.resolve()
    require((ROOT / "build").resolve() in out.parents and
            dest != ROOT and (ROOT not in dest.parents or (ROOT / "build").resolve() in dest.parents),
            "keep raw traces and per-tick data private")
    dest.mkdir(parents=True, exist_ok=True)
    sample, _ = capture.modules(out)
    engine = out / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"] and
            all(sample.sha(engine / "src" / k) == v for k, v in proof["observedSources"].items()),
            "engine or observer drift")
    orders = review(args.archives)["orders"]
    results = []
    for case in capture.CASES:
        pair = [check_trial(sample, out, case, side, orders, dest) for side in (1, 2)]
        require(pair[0]["frameSha256"] == pair[1]["frameSha256"], f"physical seat drift in {case}")
        results.extend(pair)
        print(case, "both seats", pair[0]["frames"], pair[0]["coreSha256"], flush=True)
    for original, shifted in zip(results[:2], results[-2:], strict=True):
        require(original["activeStart"] == shifted["activeStart"] and
                original["stream"] == shifted["stream"], "HUD control changed active start or RNG context")
    verify_legacy(sample, out, args.d8, args.archives, proof, orders)
    receipt = dict(pin=PIN, go=proof["go"], observer=proof["observedSources"], seed=191702,
                   nativeRerun=True, d8Results=8, d9RowsPerSeat=27, results=results,
                   dependencyClosed=False, finalLinked=False)
    text = json.dumps(receipt, indent=2) + "\n"
    (dest / "native.json").write_text(text, encoding="ascii", newline="\n")
    if args.check:
        require(text == (DOC / "native.json").read_text("ascii"), "native receipt drift")
    print("Verified fresh D10 captures, D8 dependencies and D9 rows. No character admitted.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", type=Path, nargs=5, required=True)
    parser.add_argument("--capture", type=Path, required=True)
    parser.add_argument("--d8", type=Path, default=ROOT / "build/d8focus")
    parser.add_argument("--dest", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    publish(parser.parse_args())
