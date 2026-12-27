"""Prove the observed human prefix and RNG provenance independently of Core.

Never load the consumer list, observed values or witnesses into BattleSimulation.
"""
import argparse
import hashlib
import json
from pathlib import Path

import command_birth_probe as birth
from hit_observer import one, ordered
from native import ROOT, require
from reversal_prefix import bounded, verify_draws
from reversal_trace import who

DOC = ROOT / "docs/r19-root-command-projectile"
ACTIVATION = [-3, "ST2@3"]
ROOT_ROLLS = ["ST1@485", "ST1@642", "ST1@2506"]


def check_activation(events, actor, prior, child, live, enabled):
    # On the transition tick v27 is still absent. Query 0 resolves the first
    # command child, before -2 creates its younger sibling and 192 creates AI.
    rows = [e for e in events if e[1:3] == ACTIVATION and e[0] in ("V", "dep", "G", "Q")]
    read = ["V", *ACTIVATION, actor]
    expected = [[*read, actor, "read", "v", 59, 0, False]]
    if enabled:
        expected.extend([["Q", *ACTIVATION, actor, f"AI{i}", False] for i in range(51)])
        var = [*read, actor, "read", "v", 27, prior or 0, prior is not None]
        target = child if prior is None else live
        expected += [var, ["dep", *ACTIVATION, actor, "helper", actor, prior or 0, int(bool(target))]]
        if target:
            expected += [var, [*read, target, "read", "v", 59, 0, False]]
    expected += [["G", *ACTIVATION, "no"]]
    require(rows == expected, "AI command, pre-write ID or redirected slot")
    ordered(events, one(events, "P", -3), rows[0], rows[-1], one(events, "P", -2))


def check_rng(row, seed, actor, peer):
    ev = row["events"]
    require(row["pre"][0][4] == seed, "unobserved advance before action")
    rng = [e for e in row["pre"] + ev if e[0] == "dep" and e[4] == "rng"]
    end = one(ev, "endSeed")[1]
    verify_draws(seed, [e[-1] for e in rng], end)
    own = [e for e in rng if e[3] == actor]
    require([e[1:3] for e in own[:3]] == [[-2, k] for k in ROOT_ROLLS] and
            all(e[1] == 200 and e[2] in ("ST@224", "ST@235") for e in own[3:]),
            "unexpected root RNG consumer or order")
    require(all(e[3] == actor or (e[3] == peer and e[1] == -3 and
                e[2] in [f"krizalid_n0.cns@{n}" for n in (3143, 3160, 3177)]) for e in rng),
            "unknown RNG owner")
    v50 = bounded(own[0][-1], 95, 105)
    assignment = one(ev, "V", -2, ROOT_ROLLS[0], actor, actor, "set", "v", 50)
    require(assignment[8:] == [v50, True], "VarRandom did not assign the observed roll")
    ordered(ev, one(ev, "P", -2), own[0], assignment, *own[1:3], one(ev, "P", -1))
    return [seed, end, [e[1:4] + [e[-1]] for e in rng]], v50


def shot_reads(events, actor, v50):
    # Source operands are evaluated at issue time, including both damage
    # expressions. A later v50 cannot be substituted at the collision tick.
    reads = [e for e in events if e[:2] == ["V", 1100]]
    expected = [["v", 52, 0, False]] * 2 + [
        ["v", 50, v50, True], ["f", 10, 1, True], ["f", 37, 100, True]] * 2
    require(reads == [["V", 1100, "ST@3501", actor, actor, "read", *x] for x in expected],
            "missing-key, attack power, live random or scaling operand")
    writes = [e for e in events if e[0] == "V" and e[4] == actor and e[5] != "read"
              and e[6:8] in (["v", 52], ["v", 50], ["f", 10], ["f", 37])]
    require([e[1:] for e in writes] == [
        [-2, site, actor, actor, "set", k, slot, value, True] for site, k, slot, value in
        [("ST1@40", "f", 37, 100), ("ST1@485", "v", 50, v50), ("ST1@2115", "f", 10, 1)]],
        "unexplained scale or power write")
    ordered(events, *writes, one(events, "P", -1), one(events, "P", 1100),
            one(events, "G", 1100, "ST@3501", "yes"), reads[0], reads[-1])


def check_ai(events, actor, live, born, age, sites, commands, parent_time):
    runs = [e for e in events if e[0] == "action" and e[3] == 20000]
    accesses = [e for e in events if e[:2] == ["V", 20000]]
    calls = [e for e in events if e[0] == "ai"]
    prefix = [["ai", live, -1, site, "no"] for site in commands] if live else []
    gates = [e for e in calls if e[2] == 20000]
    require(calls == prefix + gates, "missing, successful or reordered AI command gate")
    if not live:
        require(not runs and not gates and not accesses, "unexpected AI instance")
        return False
    enter, leave = runs
    require(enter[1:7] == ["enter", live, 20000, age, False, 0] and
            leave[1:7] == ["exit", live, 20000, age+1, False, 0] and
            enter[7] == leave[7] == int(live.split("#")[-1]) and
            enter[8] == leave[8] == one(events, "action", "enter", actor)[7],
            "AI instance, owner or clock")
    if born:
        ordered(events, one(events, "P", 192), born, one(events, "action", "exit", actor), enter)
    last = [e for e in events if e[:2] == ["action", "exit"] and e[3] == 12000][-1]
    # The local -1 changes #3's result. DestroySelf cuts off #4.
    retired = any(e[5] == "set" for e in accesses)
    verdicts = ["no", "yes", "yes"] if retired else ["no"] * 4
    require(gates == [["ai", live, 20000, site, verdict] for site, verdict in
                      zip(sites[:len(verdicts)], verdicts, strict=True)], "AI body order or cutoff")
    ordered(events, last, enter, *calls, leave)
    local = ["V", 20000, "ST0@243", live, live, "set", "v", 59, -1, True]
    parent = ["V", 20000, "ST0@258", live, actor, "read", "v", 59, 0, False]
    removed = local in accesses
    require(accesses == ([local, parent] if removed else
            [parent, ["V", 20000, "ST0@274", live, actor, "read", "v", 30, parent_time, True]]),
            "AI wrote parent or consumed unexpected inputs")
    if removed:
        ordered(events, gates[1], local, parent, gates[2], leave)
    else:
        ordered(events, enter, parent, gates[2], accesses[-1], gates[3], leave)
    return removed


def digest(rows):
    return hashlib.sha256(json.dumps(rows, separators=(",", ":")).encode("ascii")).hexdigest()


def verify(sample, path, case, side, reference):
    actor, peer = who(side-1), who(2-side)
    seed = 191702
    child = live = prior = None
    age = 0
    streams, prefix, issued, retired = [], [], [], []
    for i, (meta, row) in enumerate(sample.frames(path)):
        if i == 446:
            break  # Through t60. Only the first 441 frames overlap D10.
        if i == 0:
            require(meta["seed"] == seed, "seed")
            sites, = [e[4] for e in meta["loads"] if e[0] == "def" and e[2] == 20000]
            commands, = [e[4] for e in meta["loads"] if e[:3] == ["def", "CMD", -1]]
            require(len(commands) == 57 and len(sites) == 4, "unknown AI prefix")
        require(row["begin"] == row["end"] == i and row["t"] == max(i - 385, -1), "tick gap")
        e = row["events"]
        require(row["pre"][-1][2].get("27") == prior, "v27 discontinuity")
        check_activation(e, actor, prior, child, live, row["pre"][0][1] != 0)
        prior = row["vars"][0].get("27")
        if not i:
            child = one(e, "born", -2)[4]
        births = [x for x in e if x[0] == "born" and x[5] == 21250]
        require(len(births) == int(i == 29), "AI creation")
        if births:
            birth_event, = births
            require(birth_event[1:4] == [192, "STCOMMON@1347", actor] and
                    birth_event[6] == 20000, "AI creator")
            live = birth_event[4]
        # The initial AI timer is not a perpetually zero root cell.
        timer = row["pre"][-1][2].get("30")
        updates = [x for x in e if x[0] == "V" and x[4] == actor and
                   x[6:8] == ["v", 30] and x[5] != "read"]
        if live:
            if i <= 385:
                write, = updates
                site = "ST1@2475" if i < 385 else "ST1@2480"
                timer = 0 if i < 385 else i + 2
                require(write == ["V", -2, site, actor, actor, "set", "v", 30, timer, True], "AI timer")
                ordered(e, write, one(e, "action", "enter", live))
            else:
                require(not updates and timer == 387, "AI timer carry")
        if check_ai(e, actor, live, births[0] if births else None, age, sites, commands, timer):
            retired.append(row["t"])
            live = None
        if live:
            age += 1
        stream, v50 = check_rng(row, seed, actor, peer)
        streams.append(stream)
        seed = stream[1]
        prefix.append([i, v50, bool(live), [x[-1] for x in e if x[0] == "ai" and x[2] == 20000]])
        if [x for x in e if x[:2] == ["V", 1100]]:
            shot_reads(e, actor, v50)
            issued.append(dict(t=row["t"], incoming=stream[0], draws=[x[-1] for x in stream[2]], v50=v50))
    require(retired == [8] and [x["t"] for x in issued] == ([52] if case == "parent" else []),
            "AI lifetime or projectile activation")
    require(len(streams) == 446 and digest(streams[:441]) == reference["stream"], "D10 consumer stream drift")
    return dict(case=case, seat=side, frames=len(prefix), rngDraws=sum(len(x[2]) for x in streams),
                stream=digest(streams), prefix=digest(prefix), aiLocalClear=retired, reads=issued,
                rolls52to60=[row[1] for row in prefix[-9:]])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    folder = args.capture.resolve()
    require((ROOT / "build").resolve() in folder.parents, "use a private build")
    sample, _ = birth.modules(folder)
    refs = json.loads((DOC.parent / "r19-root-command-helper-source-birth/native.json").read_bytes())
    result = [verify(sample, folder / (r["case"] + str(r["seat"])) / "trace.gz", r["case"], r["seat"], r)
              for r in refs["results"] if r["case"] in ("parent", "late")]
    require(len(result) == 4, "paired observations missing")
    report = json.dumps(result, indent=2) + "\n"
    if args.check:
        require((DOC / "prefix.json").read_text("ascii") == report, "RNG / AI prefix changed")
    else:
        (folder / "prefix.json").write_text(report, encoding="ascii", newline="\n")
    print("D10 full overlap, mirrored AI lifetime and shot reads verified")
