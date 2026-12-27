"""Recreate M6's public aggregates from local synthetic results or audit the CSVs alone."""
from collections import defaultdict
from itertools import product
import json
from pathlib import Path
from random import Random
import sys

from timing_report import FIELDS, ROOT, read, require, write

INITS = (901, 2901)
ARMS = ("spacing-fit", "timing-fit", "follow", "follow-old", "follow-new", "frozen-m4", "frozen-tim5")
TAGS = {901: ("BB5F21A4", "24FEDB75"), 2901: ("6EC96830", "AB028794")}
RIVALS = ("hard-guard", "low-counter", "hard-jump", "low-reversal", "stagger-jump")
STAGES = ("kfm", "wing-avant-village", "wing-ice-tomb", "wing-final-chamber", "wing-tunnel")
PROBES = ("AfterHit", "AfterBlock", "AfterWhiff")
TIMES = ("AirEarly", "AirOnTime", "AirLate", "AirNoPress")
PARTS = ("Opportunities", "Starts", "Hits", "CommandStarts", "CommandHits")
AIR = ("Opportunities", "Hits")
COUNTS = (*FIELDS[2:], "Attempts214A", "Starts214A",
          *(k + f for k in PROBES for f in PARTS), *(k + f for k in TIMES for f in AIR))


def collect(logs, out):
    tables = defaultdict(list)
    reference = None
    for init in INITS:
        def load(task, offset):
            path = logs / f"{task}-{init}.json"
            raw = json.loads(path.read_bytes())
            require(raw["offset"] == offset and raw["seconds"] == 30 and raw["mode"] == "Default"
                    and raw["fighter"] == "TerryStrongRisingTackle", str(path))
            return raw

        fit = load("follow", 8000000)
        data = fit["data"]
        require(data["games"] == [144, 48, 48] and data["epochs"] == 18 and data["init"] == init)
        shared = {k: v for k, v in data.items() if k not in ("rows", "init", "shuffle")}
        if reference is None:
            reference = shared
            for split, results in data["samples"].items():
                for row in results:
                    if split == "train":
                        require(row["resolved"] == data["teacher"]["after" + row["result"]]["Opportunities"])
                    tables["samples"].append(dict(split=split, **row))
        require(reference == shared, "Different teacher, split, rule, sample or return")
        checksums = {}
        for model in data["rows"]:
            arm = model["name"]
            checksums[arm] = model["Checksum"]
            require(model["Updates"] == (data["train"] + 127) // 128 * 18 and model["AveragedEpochs"] == 6)
            for split in ("validation", "test", "Hit", "Block", "Whiff"):
                s = model[split] if split in model else model["probes"][split]
                tables["imitation"].append(dict(init=init, arm=arm, tag=model["Checksum"][:8], split=split,
                    n=s["Decisions"], exact=round(s["Exact"] * s["Decisions"]), macro=round(s["MacroRecall"], 7),
                    matched=s["MatchedEdges"], predicted=s["PredictedEdges"], edges=s["RisingEdges"],
                    exactMotions=s["ExactMotions"], motions=s["Motions"]))
        require(set(checksums) == set(ARMS[:5]))
        trial = load("pressure", 9000000)
        for group in trial["data"]:
            arm, rival = group["name"], group["rival"]
            require(group["arena"] == STAGES[RIVALS.index(rival)])
            if arm in ARMS[-2:]:
                require(group["Checksum"][:8] == TAGS[init][ARMS.index(arm) - 5])
            else:
                require(checksums[arm] == group["Checksum"])
            for g in group["games"]:
                row = dict(init=init, arm=arm, tag=group["Checksum"][:8], rival=rival,
                           seed=g["seed"], seat=g["seat"], **{k: int(g[k]) for k in FIELDS})
                for k in ("Attempts", "Starts"):
                    cmds = g[k + "ByCommand"]
                    require(sum(cmds.values()) == g["Command" + k])
                    row[k + "214A"] = cmds.get("TerryBurnKnuckle1100", 0)
                for k in (*PROBES, *TIMES):
                    for field in (PARTS if k in PROBES else AIR):
                        row[k + field] = g[k][field]
                tables["games"].append(row)
        for arm in ARMS[2:5]:
            gate = load("gate-" + arm, 200000)["data"]
            require(not gate["activated"] and gate["candidate"] == checksums[arm]
                    and gate["previous"].startswith("D6CFEAFD"))
            for source in ("original", "before", "after"):
                s = gate[source]
                tables["gates"].append(dict(init=init, arm=arm, source=source, games=s["games"], wins=s["wins"],
                    draws=s["draws"], net=s["net"], timeouts=s["timeouts"], passed=int(gate["passed"]),
                    activated=int(gate["activated"])))
        duel = load("league", 9000000)["data"]
        replay = load("replay", 9000000)["data"]
        require(duel["a"] == checksums["follow"] and duel["b"] == checksums["follow-new"]
                and replay["verified"] and replay["Seed"] == 9120000)
        d = duel["statsA"]
        tables["budget"].append(dict(init=init, shuffle=data["shuffle"], corpus=data["corpus"],
            frames=fit["frames"], fps=round(fit["fps"]),
            train=data["train"], valid=data["valid"], test=data["test"], visits=data["visits"],
            updates=data["rows"][0]["Updates"], oldReturn=data["oldMean"], newReturn=data["contactMean"],
            trialFrames=trial["frames"], trialFps=round(trial["fps"]), duelGames=d["games"],
            duelWins=d["wins"], duelDraws=d["draws"], duelNet=d["net"], duelTimeouts=d["timeouts"],
            replayFrame=replay["Frame"], hp1=replay["P1Health"], hp2=replay["P2Health"]))
    out.mkdir(parents=True, exist_ok=True)
    for name, rows in tables.items():
        write(out, name, rows)


def verify(folder):
    budgets = {int(r["init"]): r for r in read(folder, "budget")}
    require(set(budgets) == set(INITS))
    for i, b in budgets.items():
        require(int(b["shuffle"]) == i - 436 and int(b["visits"]) == 18 * int(b["train"])
                and int(b["updates"]) == (int(b["train"])+127)//128*18)
        require(len(bytes.fromhex(b["corpus"])) == 32)
        for key in ("corpus", "frames", "train", "valid", "test", "visits", "updates", "oldReturn", "newReturn"):
            require(b[key] == budgets[901][key])
    examples = read(folder, "samples")
    require(len(examples) == 9 and {(r["split"], r["result"]) for r in examples}
            == set(product(("train", "valid", "test"), ("Hit", "Block", "Whiff"))))
    for r in examples:
        n = int(r["sampled"])
        require(0 < n <= int(r["resolved"]) and 0 <= int(r["rush"]) <= int(r["attack"]))
        for fields in (("attack", "walk", "cover"), ("hit", "block", "quiet")):
            require(sum(int(r[k]) for k in fields) <= n)
    scores = read(folder, "imitation")
    probes = {r["result"]: int(r["sampled"]) for r in examples if r["split"] == "test"}
    require(len(scores) == 50 and {(int(s["init"]), s["arm"], s["split"]) for s in scores}
            == set(product(INITS, ARMS[:5], ("validation", "test", *probes))))
    tags = {(i, a): tag for i in INITS for a, tag in zip(ARMS[-2:], TAGS[i])}
    for r in scores:
        key, n = (int(r["init"]), r["arm"]), int(r["n"])
        require(tags.setdefault(key, r["tag"]) == r["tag"])
        if r["split"] in probes:
            require(probes[r["split"]] == n)
        else:
            require(n == int(budgets[key[0]]["test" if r["split"] == "test" else "valid"]))
        require(0 < n and 0 <= int(r["exact"]) <= n and 0 <= float(r["macro"]) <= 1
                and 0 <= int(r["matched"]) <= min(int(r["predicted"]), int(r["edges"]))
                and 0 <= int(r["exactMotions"]) <= int(r["motions"]) <= n)
    gate = read(folder, "gates")
    require(len(gate) == 18)
    for i, a in product(INITS, ARMS[2:5]):
        rows = {r["source"]: r for r in gate if int(r["init"]) == i and r["arm"] == a}
        require(set(rows) == {"original", "before", "after"})
        def points(x):
            return int(x["wins"]) * 2 + int(x["draws"])
        after = rows["after"]
        passed = all(points(after) >= points(rows[k]) + 2 and float(after["net"]) >= float(rows[k]["net"])
                     for k in ("original", "before"))
        require(all(int(x["passed"]) == passed and int(x["activated"]) == 0 and int(x["games"]) == 20
                    for x in rows.values()))
    games, index = [], set()
    for r in read(folder, "games"):
        x = {k: int(v) if k not in ("arm", "tag", "rival") else v for k, v in r.items()}
        i, a, rival, seed, seat = key = tuple(x[k] for k in ("init", "arm", "rival", "seed", "seat"))
        require(tags[i, a] == x["tag"] and key not in index and seat in (0, 1)
                and 0 <= seed - 9090000 - 1000 * RIVALS.index(rival) < 12)
        index.add(key)
        require(x["Outcome"] in (-1, 0, 1) and x["Timeout"] in (0, 1) and min(x[k] for k in COUNTS) >= 0)
        require(x["GroundWhiffs"] <= x["GroundAttacks"] <= x["Attacks"]
                and x["GroundWhiffs"] <= x["Whiffs"] <= x["Attacks"] - x["EffectiveAttacks"]
                and x["Starts214A"] <= x["Attempts214A"] <= x["CommandAttempts"]
                and x["Starts214A"] <= x["CommandStarts"] <= x["CommandAttempts"]
                and x["UnusedPressEdges"] + x["PendingPressEdges"] <= x["PressEdges"])
        for k in PROBES:
            require(x[k+"CommandHits"] <= x[k+"Hits"] <= x[k+"Starts"] <= x[k+"Opportunities"]
                    and x[k+"CommandHits"] <= x[k+"CommandStarts"] <= x[k+"Starts"])
        require(sum(x[k+"CommandStarts"] for k in PROBES) <= x["CommandStarts"])
        require(sum(x[k+"Opportunities"] for k in TIMES) == x["AntiAirOpportunities"]
                and sum(x[k+"Hits"] for k in TIMES) == x["AntiAirs"]
                and all(x[k+"Hits"] <= x[k+"Opportunities"] for k in TIMES))
        games.append(x)
    require(len(games) == len(INITS)*len(ARMS)*len(RIVALS)*24)
    for i in INITS:
        require(sum(x["Frames"] for x in games if x["init"] == i) == int(budgets[i]["trialFrames"]))
    return games


def summary(games):
    results = []
    for arm, opponent in product(ARMS, (*RIVALS, "new", "all")):
        rivals = (RIVALS if opponent == "all" else RIVALS[-2:] if opponent == "new" else (opponent,))
        rows = [g for g in games if g["arm"] == arm and g["rival"] in rivals]
        w, d = (sum(g["Outcome"] == outcome for g in rows) for outcome in (1, 0))
        totals = {k: sum(g[k] for g in rows) for k in COUNTS}
        results.append(dict(arm=arm, rival=opponent, games=len(rows), wins=w, draws=d, losses=len(rows)-w-d,
                            net=round((totals["Damage"]-totals["Taken"])/len(rows), 3),
                            timeout=sum(g["Timeout"] for g in rows),
                            commandGames=sum(g["CommandStarts"] > 0 for g in rows), **totals))
    return results


def paired(games):
    # Keep the two optimizer runs and both seats together. Each rival keeps 12 paired seeds.
    rows = []
    metrics = ("points", "net", "Timeout", "GroundWhiffs", "AfterHitHits", "CommandStarts")
    cells = defaultdict(lambda: [0] * len(metrics))
    for g in games:
        key = g["arm"], g["rival"], g["seed"]
        cells[key][0] += g["Outcome"] / 2
        cells[key][1] += g["Damage"] - g["Taken"]
        for j, label in enumerate(metrics[2:], 2):
            cells[key][j] += g[label]
    for a, b in (("follow", "timing-fit"), ("follow", "frozen-m4"), ("follow-new", "follow-old")):
        for j, metric in enumerate(metrics):
            diffs = []
            for i, rival in enumerate(RIVALS):
                seed = 9090000 + 1000*i
                diffs.append([(cells[a, rival, s][j]-cells[b, rival, s][j])/4 for s in range(seed, seed+12)])
            rng = Random(6037)
            means = sorted(sum(sum(rng.choices(group, k=12)) for group in diffs)/60 for _ in range(4000))
            rows.append(dict(left=a, right=b, metric=metric, delta=round(sum(map(sum, diffs))/60, 5),
                             lo=round(means[99], 5), hi=round(means[3899], 5)))
    return rows


if __name__ == "__main__":
    if len(sys.argv) == 3:
        folder = Path(sys.argv[2])
        collect(Path(sys.argv[1]), folder)
    elif len(sys.argv) == 1:
        folder = ROOT / "docs/adaptive-follow"
    else:
        raise SystemExit("follow_report.py [logs summary]")
    games = verify(folder)
    for table, rows in (("summary", summary(games)), ("paired", paired(games))):
        if len(sys.argv) == 3:
            write(folder, table, rows)
        require([{k: str(v) for k, v in r.items()} for r in rows] == read(folder, table))
    for row in summary(games):
        if row["rival"] == "all":
            print(row["arm"], *(row[k] for k in ("wins", "draws", "losses", "net", "GroundWhiffs", "timeout",
                                                   "AfterHitHits", "CommandStarts", "CommandAttempts")))
    print("Verified", len(games), "games, controls, samples, budgets, timing bins, gates and paired estimates.")
