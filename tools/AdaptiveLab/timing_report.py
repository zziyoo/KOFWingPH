"""Aggregate synthetic TimingLab JSON, or recheck public evidence without any package or logs."""
import csv
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
ARMS = ("active", "m1-fit", "m2", "m3", "m3-rl", "m3-mean", "m4", "timing", "timing-old", "timing-rl")
RIVALS = ("hard-guard", "expert-guard", "hard-jump", "low-counter", "breakout", "feint", "duel-m4")
SERIES = (25, 26)
FIELDS = ("Outcome", "Timeout", "Frames", "Damage", "Taken", "Attacks", "EffectiveAttacks", "Whiffs",
          "GroundAttacks", "GroundWhiffs", "AntiAirs", "AntiAirOpportunities", "CommandStarts", "CommandAttempts",
          "Blocks", "ThrowHits", "UnusedPressEdges", "PressEdges", "PendingPressEdges")


def require(value, message="Evidence mismatch"):
    if not value:
        raise ValueError(message)


def write(folder, stem, rows):
    with (folder / (stem + ".csv")).open("w", encoding="utf-8", newline="") as file:
        writer = csv.DictWriter(file, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def read(folder, stem):
    with (folder / (stem + ".csv")).open(encoding="utf-8", newline="") as file:
        return list(csv.DictReader(file))


def collect(logs, out):
    games, imitation, gates, budget, commands = [], [], [], [], []
    for series in SERIES:
        def run(task, offset):
            path = logs / f"{task}-{series}.json"
            log = json.loads(path.read_bytes())
            require(log["offset"] == offset and log["seconds"] == 30 and log["mode"] == "Default"
                    and log["fighter"] == "TerryStrongRisingTackle", str(path))
            return log

        train = run("timing", series * 200000)
        data = train["data"]
        require(data["games"] == [108, 36, 36] and data["epochs"] == 18)
        updates = (data["train"] + 127) // 128 * 18
        require(data["visits"] == data["train"] * 18)
        budget.append(dict(series=series, frames=train["frames"], fps=round(train["fps"]),
                           train=data["train"], valid=data["valid"], test=data["test"],
                           visits=data["visits"], updates=updates, oldReturn=data["oldMean"],
                           contactReturn=data["contactMean"]))
        models = {r["name"]: r for r in data["rows"]}
        require(len(data["rows"]) == 9 and all(r["Updates"] == updates for r in data["rows"]))
        models["active"] = models["m1-fit"]["frozen"]
        for arm in ARMS:
            model = models[arm]
            for split in ("validation", "test"):
                score = model[split]
                n = data["valid" if split == "validation" else split]
                legacy = arm in ARMS[:2]
                require(score["Frames" if legacy else "Decisions"] == n)
                imitation.append(dict(series=series, arm=arm, tag=model["Checksum"][:8], split=split,
                                      count=n, first=round(score["Exact"] * n) if legacy else score["FirstChord"],
                                      plan="" if legacy else round(score["Exact"] * n),
                                      macro="" if legacy else round(score["MacroRecall"], 7),
                                      cover="" if legacy else round(score["Recall"]["cover"], 7),
                                      edges=score.get("MatchedEdges", ""), predicted=score.get("PredictedEdges", ""),
                                      targets=score.get("RisingEdges", ""), motions=score.get("ExactMotions", ""),
                                      gestures=score.get("Motions", "")))
        matches = run("trial", 6400000)["data"]
        diagnostics = run("trial-detail", 6400000)["data"]
        if (logs / f"trial-reference-{series}.json").exists():
            historical = run("trial-reference", 6400000)["data"]
            tag = {25: "BB5F21A4", 26: "6EC96830"}[series]
            require(historical[0]["name"] == "frozen-m4" and historical[0]["Checksum"].startswith(tag))
            models["frozen-m4"] = historical[0]
            matches += historical
            diagnostics += run("trial-archive", 6400000)["data"]
        expected = {(r["name"], r["rival"]): r for r in matches}
        for r in diagnostics:
            base = expected[r["name"], r["rival"]]
            require(r["games"] == base["games"] and r["Checksum"] == base["Checksum"], "Rerun changed")
            for cmd in sorted(set(r["attempts"]) | set(r["started"]) | set(r["misses"])):
                commands.append(dict(series=series, arm=r["name"], rival=r["rival"], command=cmd,
                                     whiffs=r["misses"].get(cmd, 0), attempts=r["attempts"].get(cmd, 0),
                                     started=r["started"].get(cmd, 0)))
        for row in matches:
            arm, rival = row["name"], row["rival"]
            require(models[arm]["Checksum"] == row["Checksum"])
            for g in row["games"]:
                games.append(dict(series=series, arm=arm, rival=rival, seed=g["seed"], seat=g["seat"],
                                  **{key: int(g[key]) for key in FIELDS}))
        for arm in ARMS[-3:]:
            gate = run("gate-" + arm, 200000)["data"]
            require(not gate["activated"] and gate["previous"] == models["active"]["Checksum"]
                    and gate["candidate"] == models[arm]["Checksum"])
            for source in ("original", "before", "after"):
                s = gate[source]
                gates.append(dict(series=series, arm=arm, source=source, games=s["games"], wins=s["wins"],
                                  draws=s["draws"], net=s["net"], timeouts=s["timeouts"],
                                  passed=int(gate["passed"]), activated=int(gate["activated"])))
        duel = run("league", 6400000)["data"]
        replay = run("replay", 6400000)["data"]
        require(duel["a"] == models["timing"]["Checksum"] and duel["b"] == models["timing-rl"]["Checksum"]
                and replay["verified"] and replay["Seed"] == 6520000)
        info = duel["statsA"]
        budget[-1].update(duelGames=info["games"], duelWins=info["wins"], duelDraws=info["draws"],
                          duelNet=info["net"], duelTimeouts=info["timeouts"], replayFrame=replay["Frame"],
                          hp1=replay["P1Health"], hp2=replay["P2Health"])
    out.mkdir(parents=True, exist_ok=True)
    write(out, "commands", commands)
    for table, records in (("games", games), ("imitation", imitation), ("gates", gates), ("budget", budget)):
        write(out, table, records)


def totals(rows):
    def total(key):
        return sum(int(r[key]) for r in rows)
    w = sum(int(r["Outcome"]) > 0 for r in rows)
    d = sum(int(r["Outcome"]) == 0 for r in rows)
    return dict(games=len(rows), wins=w, draws=d, losses=len(rows)-w-d, timeout=total("Timeout"),
                net=round((total("Damage") - total("Taken")) / len(rows), 3),
                **{key: total(key) for key in FIELDS[2:]})


def paired(folder):
    # Keep both seats and both training replicates together. Stratify by rival
    # so a jump-heavy opponent is never accidentally counted twice as often.
    from random import Random
    from collections import defaultdict
    index = defaultdict(lambda: [0, 0, 0, 0])
    for row in read(folder, "games"):
        key = (row["arm"], row["rival"], int(row["seed"]))
        v = index[key]
        v[0] += int(row["Outcome"]) / 2
        v[1] += int(row["Damage"]) - int(row["Taken"])
        v[2] += int(row["GroundWhiffs"])
        v[3] += int(row["Timeout"])
    result = []
    for left, right in (("timing", "m4"), ("timing-rl", "timing-old"), ("timing-rl", "timing")):
        for metric, label in enumerate(("points", "net", "groundWhiffs", "timeout")):
            diffs = []
            for i, rival in enumerate(RIVALS[:-1]):
                base = 6490000 + i * 1000
                diffs.append([(index[left, rival, seed][metric] - index[right, rival, seed][metric])/4
                              for seed in range(base, base+12)])
            rng = Random(3037)
            means = sorted(sum(sum(rng.choices(group, k=12)) for group in diffs)/72 for _ in range(4000))
            result.append(dict(left=left, right=right, metric=label,
                               delta=round(sum(map(sum, diffs))/72, 5),
                               lo=round(means[99], 5), hi=round(means[3899], 5)))
    return result


def verify(folder):
    games = read(folder, "games")
    participants = (*ARMS, "frozen-m4") if any(r["arm"] == "frozen-m4" for r in games) else ARMS
    index = {}
    for row in games:
        s, a, r, seed, seat = (int(row["series"]), row["arm"], row["rival"], int(row["seed"]), int(row["seat"]))
        offset = 6490000 + 1000 * RIVALS.index(r)
        key = (s, a, r, seed, seat)
        require(s in SERIES and a in participants and seat in (0, 1) and 0 <= seed-offset < 12 and key not in index)
        v = {k: int(row[k]) for k in FIELDS}
        require(v["Outcome"] in (-1, 0, 1) and v["Timeout"] in (0, 1) and min(v[k] for k in FIELDS[2:]) >= 0)
        require(v["GroundWhiffs"] <= v["GroundAttacks"] <= v["Attacks"]
                and v["GroundWhiffs"] <= v["Whiffs"] <= v["Attacks"] - v["EffectiveAttacks"]
                and v["CommandStarts"] <= v["CommandAttempts"] and v["AntiAirs"] <= v["AntiAirOpportunities"]
                and v["UnusedPressEdges"] + v["PendingPressEdges"] <= v["PressEdges"], str(row))
        if s == 26 and a == "active" and r != "duel-m4":
            require(v == index[(25, a, r, seed, seat)], "Changed frozen policy result")
        index[key] = v
    require(len(index) == len(participants) * 2 * len(RIVALS) * 24)
    detail = read(folder, "commands")
    for arm in ("m4", "timing", "timing-rl", "frozen-m4"):
        if arm not in participants:
            continue
        for rival in ("hard-guard", "low-counter", "hard-jump"):
            for s in SERIES:
                group = [r for r in detail if r["arm"] == arm and r["rival"] == rival and int(r["series"]) == s]
                rerun = [v for (i, a, r, _, _), v in index.items() if (i, a, r) == (s, arm, rival)]
                for small, big in (("whiffs", "Whiffs"), ("attempts", "CommandAttempts"), ("started", "CommandStarts")):
                    require(sum(int(r[small]) for r in group) == sum(v[big] for v in rerun), "Bad diagnostic counts")
    budgets = {int(r["series"]): r for r in read(folder, "budget")}
    for s in SERIES:
        b = budgets[s]
        require(int(b["visits"]) == 18 * int(b["train"]) and int(b["updates"]) == (int(b["train"])+127)//128*18)
    scores = read(folder, "imitation")
    require(len(scores) == len({(r["series"], r["arm"], r["split"]) for r in scores}) == 40)
    for r in scores:
        n = int(r["count"])
        require(r["arm"] in ARMS and r["split"] in ("test", "validation"))
        require(int(budgets[int(r["series"])]["valid" if r["split"] == "validation" else "test"]) == n)
        require(0 <= int(r["first"]) <= n)
        if r["arm"] not in ARMS[:2]:
            require(0 <= int(r["plan"]) <= n and int(r["edges"]) <= min(int(r["predicted"]), int(r["targets"]))
                    and int(r["motions"]) <= int(r["gestures"]))
    gate = read(folder, "gates")
    require(len(gate) == 18)
    for s in SERIES:
        for a in ARMS[-3:]:
            rows = {r["source"]: r for r in gate if int(r["series"]) == s and r["arm"] == a}
            after = rows["after"]
            def points(x):
                return int(x["wins"]) * 2 + int(x["draws"])
            passed = all(points(after) >= points(rows[k]) + 2 and float(after["net"]) >= float(rows[k]["net"])
                         for k in ("original", "before"))
            require(all(int(x["passed"]) == passed and int(x["activated"]) == 0 and int(x["games"]) == 20
                        for x in rows.values()))
    results = []
    for a in participants:
        for opponent in (*RIVALS, "external"):
            subset = [r for r in games if r["arm"] == a and (r["rival"] == opponent or
                      opponent == "external" and r["rival"] != "duel-m4")]
            # M1 frozen external games are repeated exactly. Report them only once.
            if a == "active" and opponent != "duel-m4":
                subset = [r for r in subset if r["series"] == "25"]
            results.append(dict(arm=a, rival=opponent, **totals(subset)))
    return results


if __name__ == "__main__":
    if len(sys.argv) == 3:
        folder = Path(sys.argv[2])
        collect(Path(sys.argv[1]), folder)
        write(folder, "summary", verify(folder))
        write(folder, "paired", paired(folder))
    elif len(sys.argv) == 1:
        folder = ROOT / "docs/adaptive-timing"
    else:
        raise SystemExit("timing_report.py [logs summary]")
    summary = verify(folder)
    require([{k: str(v) for k, v in r.items()} for r in summary] == read(folder, "summary"))
    require([{k: str(v) for k, v in r.items()} for r in paired(folder)] == read(folder, "paired"))
    for row in summary:
        if row["rival"] == "external":
            print(row["arm"], *(row[k] for k in ("wins", "draws", "losses", "net", "GroundWhiffs", "timeout")))
    print("Verified all seat pairs, decision counts, budgets, gates and summaries.")
