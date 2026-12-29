"""Verify D13's six paired D12 openings. Private arrays are post-Step assertions only."""
import argparse
from collections import Counter
from itertools import islice
import json
from pathlib import Path

import command_birth_probe as birth
import command_birth_projection as helpers
import command_impact_native as impact
import command_shot_prefix as prefix
import command_shot_projection as shot
from command_helper_birth import verify_common
from hit_observer import one, ordered
from native import PIN, ROOT, require
from real_trace import headers
from reversal_prefix import bounded, verify_draws
from reversal_trace import select, who

DOC = ROOT / "docs/r19-root-command-first-hit"
END = dict(near=36, nearGuard=36, control=54, pause=61, super=61, miss=60)
TRAINING = {"control", "pause", "super"}
OPEN = 385


def consumers(events, rng, actor, peer, seat, case, frozen, previous):
    """Match all consumers in order. Count a gate's draw even if the gate fails."""
    own = one(events, "action", "enter", actor)
    before = one(events, "action", "enter", peer)
    if frozen:
        require(not rng and own[3:7] == [1100, 13, True, 0] and before[5:7] == [True, 0] and
                not select(events, "P", -2), "roll or root progress under host stop")
        return [], previous[3], previous[4]
    first = seat == 2 and own[3] not in (200, 205, 1100)
    require((events.index(before) < events.index(own)) == first and before[6] == 0,
            "root priority or peer hitpause")

    local = [(name, -2, site, actor) for name, site in
             zip(("ratio", "voice", "ai"), prefix.ROOT_ROLLS, strict=True)]
    require([one(events, "G", -2, site)[3] for site in ("ST1@642", "ST1@658")] == ["no", "no"],
            "unexpected incoming damage")
    rolls = []
    for site, slot, lo, hi in (("ST1@485", 50, 95, 105), ("ST1@2506", 35, 1, 10)):
        draw = one(events, "dep", -2, site, actor, "rng")
        write = one(events, "V", -2, site, actor, actor, "set", "v", slot)
        require(write[8:] == [bounded(draw[-1], lo, hi), True], "VarRandom value or presence")
        ordered(events, one(events, "P", -2), draw, write, one(events, "P", -1))
        rolls.append(write[8])

    # A cancelled 205 never runs its body on the selection tick. An ordinary
    # 200 that returns to neutral does run #1 before its exit controller.
    number, voice, hit, active = ((205, "ST@284", "ST@295", 3) if case in impact.NEAR
                                  else (200, "ST@224", "ST@235", 6))
    entries = select(events, "P", number)
    if entries and not own[6]:
        entry, = entries
        local.append(("jab", number, voice, actor))
        require(one(events, "V", number, hit, actor, actor, "read", "v", 9)[8:] == [0, True] and
                one(events, "G", number, hit)[3] == ("yes" if entry[3] == active else "no"),
                "jab suppression or active element")
        if entry[3] == active:
            local.append(("hitsound", number, hit, actor))
            require(one(events, "V", number, hit, actor, actor, "read", "v", 50)[8:] == [rolls[0], True],
                    "jab did not read the live ratio")
    remote = []
    if not before[5] and case not in TRAINING:
        if before[4] == 1:
            remote.extend(("peerTimeOne", -3, f"krizalid_n0.cns@{n}", peer) for n in (3143, 3160))
        site = "krizalid_n0.cns@3177"
        remote.append(("peerVoice", -3, site, peer))
        draw = next(e[-1] for e in rng if e[2:4] == [site, peer])
        if before[3:5] == [5000, 0] and bounded(draw, 0, 999) < 700:
            remote.append(("peerValue", -3, site, peer))
    expected = remote + local if first else local + remote
    require([tuple(e[1:4]) for e in rng] == [c[1:] for c in expected], "RNG site, owner or order")
    return [c[0] for c in expected], *rolls


def projection(sample, capture, case, seat, reference):
    folder = capture / f"{case}{seat}"
    spec = impact.inputs(sample, capture, case, seat, folder, 0)
    actor, peer = who(seat-1), who(2-seat)
    limit = OPEN + END[case] + 1
    entry = 22 if case in impact.NEAR else 39
    launch = entry + 13 + (7 if case in ("pause", "super") else 0)
    result, streams, live, counts = [], [], {}, Counter()
    seed, age = 191702, -1
    prior = parent = ai = None
    # D12 pinned the first 446 complete consumer lists for every case.
    # Match that hash even for the shorter windows, without exporting a tail.
    for i, (meta, row) in enumerate(islice(sample.frames(folder / "trace.gz"), max(limit, 446))):
        if not i:
            orders = headers(meta, seat-1, 12)
            child_sites, ai_sites, body = [
                one([e for e in meta["loads"] if e[0] == "def" and e[2] == number], "def")[4]
                for number in (12000, 20000, 1100)]
            route = orders[-1][18]
        t, pre, ev = row["t"], row["pre"], row["events"]
        require(i == row["begin"] == row["end"] and row["round"] == 1 and
                t == max(i-OPEN, -1) and pre[0][4] == seed, "unpaired frame, round or seed")
        if t >= 0:
            require(row["input"] == ["".join(m["Keys"] for m in spec["moves"]
                    if m["Side"] == s and m["From"] <= t <= m["To"]) for s in (1, 2)], "command input")
        rng = [e for e in pre+ev if e[0] == "dep" and e[4] == "rng"]
        end = one(ev, "endSeed")[1]
        verify_draws(seed, [e[-1] for e in rng], end)
        streams.append([seed, end, [e[1:4] + [e[-1]] for e in rng]])
        seed = end
        if i >= limit:
            continue

        frozen = case in ("pause", "super") and 52 <= t < 59
        pause = 121-i if 1 <= i <= 120 else 59-t if frozen and case == "pause" else 0
        super_pause = 59-t if frozen and case == "super" else 0
        jab = 11 if case in impact.NEAR else 14
        require(pre[0][2:4] == [pause, super_pause] and
                one(ev, "action", "enter", actor)[6] == (jab+11-t if jab < t <= jab+10 else 0) and
                one(pre+ev, "action", "enter", peer)[5] == (1 <= i <= 120 or frozen), "stop or hitpause")
        kinds, ratio, var = consumers(pre+ev, rng, actor, peer, seat, case, frozen, result[-1] if result else None)
        counts.update(kinds)

        # AI checks happen before the -2 assignment. An unset v27 selects
        # the sole pre-existing command child on the transition frame.
        if not frozen:
            prefix.check_activation(ev, actor, prior, next(iter(live), None), ai, pre[0][1] != 0)
        hid, _, new = helpers.birth_step(row, actor, orders, live, prior)
        require(bool(new) == (i in (0, 29)) and (not new or hid == (10000 if i == 0 else 31250)),
                "unexpected command birth")
        prior = row["vars"][0].get("27")
        changes, parent = helpers.children_step(row, actor, live, child_sites, parent)
        clocks = {obj["id"]: obj["v2"] or 0 for obj in live.values()}
        births = [e for e in select(ev, "born") if e[5] == 21250]
        require(len(births) == int(i == 29), "AI birth")
        if births:
            ai, age = births[0][4], 0
            require(births[0][1:4] == [192, "STCOMMON@1347", actor] and births[0][6] == 20000,
                    "unexpected AI owner or code")
        timer = row["vars"][0].get("30", 0)
        require(timer == (0 if i < OPEN else OPEN+2) and "59" not in row["vars"][0],
                "root activation or parent timer")
        retired = prefix.check_ai(ev, actor, ai, births[0] if births else None, age, ai_sites, orders[-1], timer)
        require(retired == (t == 8), "AI lifetime")
        if retired:
            require(row["input"][seat-1] == "x" and age == 364, "retirement without human key")
            ai, age = None, -2
        elif ai:
            age += 1

        require(bool(select(ev, "S", -1, route)) == (t == entry), "selection time")
        if t == entry:
            shot.verify_route(row, actor, route, "near" if case in impact.NEAR else case, changes)
        passed = helpers.body_step(row, body, route, actor)
        require(passed == {entry: [1], launch: [2, 3, 4]}.get(t, []) and
                bool(select(ev, "shotBorn")) == (t == launch), "launch body")
        if t == launch:
            prefix.shot_reads(ev, actor, ratio)
            shot.verify_transaction(ev, body, actor, seat)

        # Exit precedes collision and the deferred receiver selection.
        after = one(pre+ev, "action", "exit", peer)
        result.append([i, seed, sum(counts.values()), ratio, var, *after[3:5], age, timer,
                       parent or 0, clocks[10000], clocks.get(31250, 0)])

    require(len(result) == limit and len(streams) >= 446 and shot.digest(streams[:446]) == reference["prefix"]
            and counts["jab"] == (4 if case in impact.NEAR else 21) and counts["hitsound"] == 1,
            "short witness, D12 consumer drift or wrong jab lifetime")
    return result, dict(case=case, seat=seat, frames=limit, draws=sum(counts.values()),
                        consumers=dict(sorted(counts.items())), stream=shot.digest(streams[:limit]),
                        coreSha256=shot.digest(result))


def main(args):
    capture, dest = args.capture.resolve(), args.dest.resolve()
    require(dest != ROOT and (ROOT not in dest.parents or (ROOT / "build").resolve() in dest.parents),
            "keep private witnesses outside tracked paths")
    sample, _ = birth.modules(capture)
    engine = capture / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    receipt = json.loads((impact.DOC / "native.json").read_bytes())
    require(proof["pin"] == receipt["pin"] == PIN and proof["observedSources"] == receipt["observer"] and
            sample.sha(engine / sample.BINARY) == proof["binary"] and
            all(sample.sha(engine / "src" / k) == v for k, v in proof["observedSources"].items()),
            "D12 engine or observer drift")
    verify_common(capture)
    dest.mkdir(parents=True, exist_ok=True)
    receipts = []
    for case in END:
        for seat in (1, 2):
            ref, = [r for r in receipt["results"] if (r["case"], r["seat"]) == (case, seat)]
            rows, summary = projection(sample, capture, case, seat, ref)
            receipts.append(summary)
            (dest / f"{case}{seat}.json").write_bytes(shot.encode(rows))
            print(case, seat, summary["frames"], summary["draws"], flush=True)
    text = json.dumps(receipts, indent=2) + "\n"
    if args.check:
        require(text == (DOC / "random.json").read_text("ascii"), "D13 random receipt drift")
    (dest / "random.json").write_text(text, encoding="ascii", newline="\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", type=Path, required=True)
    parser.add_argument("--dest", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    main(parser.parse_args())