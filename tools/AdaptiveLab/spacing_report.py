"""Validate and summarize CompareSpacing.ps1. Never read weights, input logs or replays."""
import csv
import json
import sys
from pathlib import Path


def read(path):
    data = path.read_bytes()
    return json.loads(data.decode("utf-16" if data.startswith(b"\xff\xfe") else "utf-8-sig"))


def check(ok, message):
    if not ok:
        raise ValueError(message)


def save(directory, name, rows):
    with (directory / (name + ".csv")).open("w", encoding="utf-8", newline="") as out:
        writer = csv.DictWriter(out, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def totals(stats):
    columns = """
        games frames wins draws net dealt taken timeouts attacks effective connected damagingAttacks
        blockedAttacks whiffs commands starts commandFailures pressEdges unusedPressEdges pendingPressEdges
        blocks lowBlocks lowGuardFrames lowGuardRuns longLowGuards maxLowGuardFrames antiAirs jumps
        ownJumps jumpIns repeatJumpIns quickRepeatJumpIns airWhiffs landings landingRecoveries
        landingRecoveryFrames landingPunishes shortWalks walkFrames pokes stops throwAttempts
        throwHits throwDamage hitDamage chipDamage normalCombos cancels effectiveMoveKinds
    """.split()
    row = {key: round(stats[key], 6) for key in columns}
    row["losses"] = stats["games"] - stats["wins"] - stats["draws"]
    for key, counts in stats["takeoffs"].items():
        for event, count in counts.items():
            row[key + "_" + event] = count
    for key in ("failureContexts", "failedCommands"):
        check(sum(stats[key].values()) == stats["commandFailures"], key)
        row[key] = "|".join(f"{k}={v}" for k, v in sorted(stats[key].items()))
    check(stats["commands"] - stats["starts"] == stats["commandFailures"], "Command accounting")
    check(stats["chipDamage"] + stats["hitDamage"] == round(stats["dealt"] * row["games"]), "HP")
    check(sum(s["jumps"] for s in stats["takeoffs"].values()) == stats["ownJumps"], "Takeoff accounting")
    return row


def report(logs, directory):
    directory.mkdir(parents=True, exist_ok=True)
    learning, contexts, matches, pairs = [], [], [], []
    frozen, diagnostics = [], []
    fields = ("result", "net", "timeout", "attacks", "effective", "whiffs", "blocks", "commands", "starts")
    opponents = ("hard-guard", "expert-guard", "hard-jump", "low-counter", "bait-rush", "candidate")
    for trial in (14, 15, 16):
        def run(command, series):
            obj = read(logs / f"{command}-{trial}.json")
            check(obj["command"] == command and obj["offset"] == series * 200000 and obj["seconds"] == 30,
                  f"Unexpected {command} series")
            return obj["data"]

        fit = run("spacing", trial)
        check(fit["games"] == [144, 48, 48] and fit["epochs"] == 18 and fit["batchSize"] == 128, "Budget")
        check(fit["visits"] == 18 * fit["train"], "Sample count")
        models = {Path(a["output"]).stem: a["Checksum"] for a in fit["results"]}
        check(set(models) == {"control", "clone", "candidate", "average", "spacing"}, "Missing control")
        for arm in fit["results"]:
            check(arm["Updates"] == 18 * ((fit["train"] + 127) // 128), "Unequal updates")
            for split in ("validation", "test"):
                s = arm[split]
                check(s["Decisions"] == fit["test" if split == "test" else "valid"], "Different split")
                learning.append(dict(trainSeries=trial, subject=Path(arm["output"]).stem,
                    digest=arm["Checksum"][:8], visits=fit["visits"], updates=arm["Updates"],
                    selected=arm.get("SelectedEpoch", "mean13-18"), split=split, decisions=s["Decisions"],
                    macro=round(s["MacroRecall"], 6), cover=round(s["Recall"].get("cover", 0), 6),
                    jump=round(s["Recall"].get("jump", 0), 6), jumps=s["Support"].get("jump", 0),
                    falsePress=s["PredictedPlans"] - s["TruePositivePlans"],
                    missedPress=s["AttackEdges"] - s["TruePositivePlans"], edges=s["RisingEdges"],
                    predicted=s["PredictedEdges"], matched=s["MatchedEdges"], motions=s["Motions"],
                    exactMotion=s["ExactMotions"], presses=s["PrimitivePresses"], exactHold=s["ExactWithDuration"]))
        for c in fit["contexts"]:
            contexts.append(dict(trainSeries=trial, lowerBound=c["range"], pose=c["pose"],
                                 **{k: c["labels"].get(k, 0) for k in
                                    ("walk", "release", "probe", "grabChord", "intercept", "other")}))

        def record(group, subject, opponent, arena, start, stats, gate=""):
            matches.append(dict(trainSeries=trial, group=group, subject=subject, opponent=opponent,
                                arena=arena, firstSeed=start, gate=gate, **totals(stats)))

        record("train", "teacher", "mixed", "wing-galaxy", "", fit["trainStats"])
        gate = run("gate", 1)
        check(not gate["activated"] and gate["candidate"] == models["spacing"] and
              gate["previous"].startswith("D6CFEAFD"), "Unexpected gate or activation")
        for k, name in (("original", "m1"), ("before", "retimed"), ("after", "spacing")):
            record("gate", name, "normal-guard", "wing-twin-dragon-tower", 280000, gate[k],
                   gate["passed"] if k == "after" else "")
        check(run("replay", 21)["verified"], "Replay")
        league = run("league", 21)
        check(league["a"] == models["spacing"] and league["b"] == models["candidate"], "League")
        record("replay", "spacing", "candidate", "wing-galaxy", 4320000, league["statsA"])

        expected = {(m, o) for m in models for o in opponents} | {("clone", "clone"), ("spacing", "spacing")}
        for entry in run("audit", 21):
            subject, rival = entry["subject"], entry["opponent"]
            expected.remove((subject, rival))
            check(models[subject] == entry["Checksum"], "Changed model")
            group = "known" if rival in opponents[:3] else "novel" if rival in opponents[3:5] else "duel"
            index = opponents.index(rival) if rival in opponents else 5
            seed, stats, outcomes = entry["seed"], entry["stats"], entry["outcomes"]
            check(seed == 4290000 + 1000 * index and stats["games"] == len(outcomes) == 48, "Holdout")
            record(group, subject, rival, entry["arena"], seed, stats)
            check(sum(r[0] == 1 for r in outcomes) == stats["wins"] and
                  sum(r[0] == 0 for r in outcomes) == stats["draws"], "Outcome mismatch")
            for k, field in enumerate(fields[1:], 1):
                total = round(stats["net"] * 48) if k == 1 else stats["timeouts" if k == 2 else field]
                check(sum(r[k] for r in outcomes) == total, field)
            for i in range(0, len(outcomes), 2):
                row = dict(trainSeries=trial, group=group, subject=subject, opponent=rival, seed=seed+i//2)
                for seat in (0, 1):
                    row.update({f"p{seat+1}_{k}": v for k, v in zip(fields, outcomes[i+seat], strict=True)})
                pairs.append(row)
        check(not expected, "Incomplete opponent set")
        inspected = run("diagnose", 21)
        for d in inspected:
            check(models[d["subject"]] == d["Checksum"], "Diagnostics model")
            check(sum(d["missed"].values()) == d["whiffs"], "Miss attribution")
            diagnostics.append(dict(trainSeries=trial, **{k: v for k, v in d.items()
                                    if k not in ("Checksum", "missed")},
                                    missed="|".join(f"{k}={v}" for k, v in sorted(d["missed"].items()))))
        for r in matches:
            if r["trainSeries"] != trial or r["group"] not in ("known", "novel", "duel"):
                continue
            if r["subject"] not in ("clone", "spacing") or r["opponent"] not in (
                    "hard-guard", "hard-jump", "low-counter", "candidate"):
                continue
            group = [d for d in inspected if d["subject"] == r["subject"] and d["opponent"] == r["opponent"]
                     and d["seed"] == r["firstSeed"]]
            for k in ("games", "frames", "wins", "draws", "whiffs"):
                check(sum(d[k] for d in group) == r[k], "Diagnostics changed " + k)
            check(sum(d["games"] for d in group if d["timeout"]) == r["timeouts"], "Diagnostics timeout")
            check(sum(d["netTotal"] for d in group) == round(r["net"] * r["games"]), "Diagnostics HP")
    save(directory, "diagnostics", diagnostics)
    if (logs / "frozen-spacing-16.json").is_file():
        jobs = [("old5", "old", 4, 5), ("old21", "old", 4, 21)]
        jobs.extend((f"{arm}-{t}", arm, t, 21) for t in (14, 15, 16) for arm in ("clone", "spacing"))
        for name, arm, t, series in jobs:
            data = read(logs / f"frozen-{name}.json")
            d = data["data"]
            a = "BC19B795" if t == 4 else next(item["digest"] for item in learning
                                               if item["trainSeries"] == t and item["subject"] == arm)
            check(data["offset"] == series * 200000 and data["seconds"] == 30 and
                  d["statsA"]["games"] == 32 and d["a"].startswith(a) and d["b"].startswith("BCD54F45"),
                  "Historical packages or seeds changed")
            frozen.append(dict(trainSeries=t, subject=arm, digest=a, opponent=d["b"][:8],
                               firstSeed=data["offset"] + 120000, **totals(d["statsA"])))
        save(directory, "frozen", frozen)
    for name, rows in (("imitation", learning), ("contexts", contexts), ("matches", matches), ("pairs", pairs)):
        save(directory, name, rows)
    print(f"{len(pairs)} seat pairs checked. No input or parameter arrays exported.")


if __name__ == "__main__":
    report(*map(Path, sys.argv[1:]))
