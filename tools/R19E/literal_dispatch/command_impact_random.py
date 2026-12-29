"""D12. Audit the two parent shared streams and produce post-Step witnesses only."""
import argparse
from collections import Counter
import json
from pathlib import Path

import command_birth_probe as birth
import command_shot_prefix as prefix
import command_shot_source as source
from command_helper_birth import verify_common
from hit_observer import one
from native import PIN, ROOT, require
from reversal_prefix import bounded
from reversal_source import ALWAYS, NORMAL, contains, parsed, rows, tree, triggers, unique
from reversal_trace import who

DOC = ROOT / "docs/r19-root-command-impact"


def check_source(ir, actor, fallback, pins, peer):
    source.generate(ir, actor, fallback, pins, peer)
    controls = rows(ir, -2)
    roll, sound, other, clear, timer, end = [controls[i-1] for i in (33, 52, 53, 198, 199, 200)]
    require([r["semantics"] for r in (roll, sound, other, end)] == [ALWAYS]*4 and
            [c["line"] for c in (roll, sound, other, clear, timer, end)] ==
            [485, 642, 658, 2475, 2480, 2506] and
            end["type"] == "varrandom" and tree(end["condition"]) == 1 and
            parsed(end, "v") == 35 and parsed(end, "range") == ("", 1, 10), "late AI roll")
    chance = ("=", ("%", "random", 2), 1)
    hit = (">", ("gethitvar", "damage"), 0)
    living = (">", "life", 0)
    posture = ("!=[]", "stateno", 120, 154)
    require(triggers(sound, "triggerall") == [living, chance, posture, hit] and
            triggers(other, "triggerall") == [living, hit, posture, chance] and
            tree(clear["condition"]) == ("!=", "roundstate", 2) and parsed(clear, "var(30)") == 0 and
            tree(timer["condition"]) == ("&&", ("!", ("var", 30)), "ctrl") and
            parsed(timer, "var(30)") == "gametime", "negative gate order")

    declared = {dict(c["entries"])["name"].strip('"'): dict(c["entries"]) for c in ir["commands"]}
    require(all(len(declared[f"AI{i}"]["command"].split(",")) == 19 for i in range(51)) and
            declared["x"]["command"] == "x" and declared["x"]["time"] == "1",
            "activation inputs outside the checked human sequence")
    creator = rows(ir, 192)[0]
    require(triggers(creator, "trigger1") == [
        ("!", ("numhelper", ("var", 27))), ("!", ("var", 59)), ("=", "roundsexisted", 0),
        ("!", ("var", 30))] and parsed(creator, "keyctrl") == 1 and
        creator["semantics"] == dict(NORMAL, persistent="0"), "AI creator")
    skip, local, destroy, flag = rows(ir, 20000)
    x = ("&&", ("=", "command", ("x",)), ("=", ("", "root", "command"), ("x",)))
    require(tree(skip["condition"]) == ("!", "ishelper") and triggers(local, "trigger8") == [x] and
            parsed(local, "var(59)") == ("-", 1) and destroy["type"] == "destroyself" and
            triggers(destroy, "triggerall") == ["ishelper"] and
            triggers(destroy, "trigger1") == [("||", ("", "root", ("var", 59)),
                                             ("=", ("var", 59), ("-", 1)))] and
            triggers(flag, "triggerall") == [("!=", ("var", 59), ("-", 1)), ("", "root", ("var", 30))],
            "local AI write, destruction or cutoff")

    voice, _, strike, leave = rows(ir, 200)
    times = [f["time"] for f in source.action(ir, 200)["frames"]]
    require(times == [1, 2, 2, 4, 3, 4, 4] and sum(times[:3])+1 == 6 and sum(times) == 20 and
            all(c["semantics"] == NORMAL for c in rows(ir, 200)) and
            tree(voice["condition"]) == ("&&", chance, ("=", "time", 0)) and
            tree(strike["condition"]) == ("&&", ("!", ("var", 9)), ("=", 4, 1)) and
            parsed(strike, "hitsound") == ("", "s5", ("ifelse", chance, 0, 10)) and
            parsed(strike, "pausetime") == ("", 11, 11) and parsed(strike, "ground.hittime") == 9 and
            tree(leave["condition"]) == ("=", "animtime", 0) and parsed(leave, "value") == 0, "jab")
    intro = rows(peer, 194)[-1]
    require(actor["name"].lower() == "rugal" and parsed(rows(peer, 190)[-2], "value") == 194 and
            tree(intro["condition"]) == ("=", "animtime", 0) and parsed(intro, "value") == 0 and
            sum(f["time"] for f in source.action(peer, 194)["frames"]) == 191 and
            dict(unique(peer, 194)["entries"])["anim"] == "194", "peer intro")
    a, b, c = rows(peer, -3)[17:20]
    require(all(r["semantics"] == NORMAL and r["type"] == "playsnd" for r in (a, b, c)) and
            all(triggers(r, "triggerall") == [("=", "time", 1), ("<", ("%", "random", 10), 7)]
                for r in (a, b)) and
            triggers(c, "triggerall") == [("<", "random", 700), ("=", "time", 0)] and
            contains(tree(c["condition"]), ("=", "stateno", 5000)) and
            parsed(c, "value") == ("", "s10", ("+", 0, ("%", "random", 2))),
            "peer voice short-circuit or payload")


def projection(sample, capture, seat):
    path = capture / f"parent{seat}" / "trace.gz"
    refs = json.loads((prefix.DOC.parent / "r19-root-command-helper-source-birth/native.json").read_bytes())
    ref, = [x for x in refs["results"] if x["seat"] == seat and x["case"] == "parent"]
    receipt = prefix.verify(sample, path, "parent", seat, ref)
    require(receipt in json.loads((prefix.DOC / "prefix.json").read_bytes()), "D11 prefix drift")
    actor, peer = who(seat-1), who(2-seat)
    result = []
    age = -1
    counts = Counter()
    for i, (_, row) in enumerate(sample.frames(path)):
        if i == 446:
            break
        ev = row["pre"] + row["events"]
        own = one(ev, "action", "enter", actor)
        before = one(ev, "action", "enter", peer)
        after = one(ev, "action", "exit", peer)
        peer_first = seat == 2 and own[3] not in (200, 1100)
        require((ev.index(before) < ev.index(own)) == peer_first and before[6] == 0 and
                before[5] == (1 <= i <= 120), "action priority or opening grant")
        rng = [e for e in ev if e[0] == "dep" and e[4] == "rng"]
        start = [("ratio", actor, "ST1@485"), ("voice", actor, "ST1@642"),
                 ("ai", actor, "ST1@2506")]
        gates = [one(ev, "G", -2, site)[3] for site in ("ST1@642", "ST1@658")]
        require(gates == ["no", "no"], "incoming damage outside human domain")
        # Include the final jab body which returns to 0 in the same tick.
        jab = [e for e in ev if e[:2] == ["P", 200]]
        if jab and not own[6]:
            entry, = jab
            start.append(("jab", actor, "ST@224"))
            require(one(ev, "V", 200, "ST@235", actor, actor, "read", "v", 9)[8:] == [0, True],
                    "jab suppression")
            active = entry[3] == 6
            require(one(ev, "G", 200, "ST@235")[3] == ("yes" if active else "no"), "jab hitdef")
            if active:
                start.append(("hitsound", actor, "ST@235"))
        remote = []
        if not before[5]:
            if before[4] == 1:
                remote.extend(("peerTimeOne", peer, f"krizalid_n0.cns@{n}") for n in (3143, 3160))
            voice = "krizalid_n0.cns@3177"
            remote.append(("peerVoice", peer, voice))
            draw = next(e[-1] for e in rng if e[2:4] == [voice, peer])
            if before[3:5] == [5000, 0] and bounded(draw, 0, 999) < 700:
                remote.append(("peerValue", peer, voice))
        ordered = remote + start if peer_first else start + remote
        require([(e[3], e[2]) for e in rng] == [(a, k) for _, a, k in ordered],
                f"consumer order at {i}")
        counts.update(kind for kind, _, _ in ordered)
        ratio = one(ev, "V", -2, "ST1@485", actor, actor, "set", "v", 50)[8]
        var = one(ev, "V", -2, "ST1@2506", actor, actor, "set", "v", 35)[8]
        require(var == bounded(one(ev, "dep", -2, "ST1@2506", actor, "rng")[-1], 1, 10) and
                "59" not in row["vars"][0], "late roll or accidental root activation")
        exits = [x[4] for x in ev if x[:2] == ["action", "exit"] and x[3] == 20000]
        if exits:
            age, = exits
        if any(x[:3] == ["V", 20000, "ST0@243"] for x in ev):
            require(row["input"][seat-1] == "x" and age == 365, "retirement without x or local time")
            age = -2
        result.append([i, one(ev, "endSeed")[1], sum(counts.values()), ratio, var, *after[3:5],
                       age, row["vars"][0].get("30", 0)])
    require(len(result) == 446 and sum(counts.values()) == receipt["rngDraws"], "partial projection")
    return result, dict(seat=seat, frames=len(result), draws=sum(counts.values()),
                        consumers=dict(sorted(counts.items())), stream=receipt["stream"],
                        coreSha256=prefix.digest(result))


def main(args):
    capture, dest = args.capture.resolve(), args.dest.resolve()
    require(dest != ROOT and (ROOT not in dest.parents or (ROOT / "build").resolve() in dest.parents),
            "save private records outside the source tree")
    check_source(*source.load(args.archives))
    verify_common(capture)
    sample, _ = birth.modules(capture)
    engine = capture / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"] and
            all(sample.sha(engine / "src" / k) == v for k, v in proof["observedSources"].items()),
            "engine or observer drift")
    dest.mkdir(parents=True, exist_ok=True)
    receipts = []
    for side in (1, 2):
        data, receipt = projection(sample, capture, side)
        receipts.append(receipt)
        (dest / f"parent{side}.json").write_text(json.dumps(data, separators=(",", ":")), encoding="ascii")
    text = json.dumps(receipts, indent=2) + "\n"
    if args.check:
        require(text == (DOC / "random.json").read_text("ascii"), "shared stream receipt drift")
    (dest / "random.json").write_text(text, encoding="ascii", newline="\n")
    print("D11 parent roots, AI lifecycle and all consumers to t60 verified for both seats.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", type=Path, nargs=5, required=True)
    parser.add_argument("--capture", type=Path, required=True)
    parser.add_argument("--dest", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    main(parser.parse_args())
