"""Validate the frozen trial schedule and reduce local reports to synthetic counters."""
import argparse
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path


def require(value, label):
    if not value:
        raise ValueError(label)


def digest(item):
    # Hash a normalized report, including every individual duel digest and outcome.
    data = json.dumps(item, sort_keys=True, separators=(",", ":")).encode()
    return sha256(data).hexdigest()


def reduce_study(report, dev, model_hash, *, v3=False):
    trials = report["fixtures"]
    if v3:
        modes = ["temporal", "commands", "adaptive", "curriculum"]
        seeds = {53101, 53102} if dev else {54101, 54102}
    else:
        modes = ["imitation", "temporal", "reinforcement", "adaptive"]
        seeds = {31001, 31002} if dev else {41001, 41002}
    require(report["development"] is dev and report["sha256"] == model_hash, "split or model")
    require([x["mode"] for x in report["reports"]] == modes, "incomplete controls")
    require(len(trials) == (16 if dev else 32), "missing fixtures")
    require({r["seed"] for r in trials} == seeds, "seeds")
    require(len({digest(t) for t in trials}) == len(trials), "duplicate")
    for t in trials:
        require(t["seconds"] == (5 if dev else 15), "timer")
        require({**t, "seat": 3 - t["seat"]} in trials, "unpaired seat")
    output = {"reportSha256": digest(report), "agreement": report["agreement"], "modes": {}}
    for entry in report["reports"]:
        results = entry["results"]
        require(len(results) == len(trials), "dropped match")
        groups = defaultdict(lambda: [0] * 5)
        for t, result in zip(trials, results):
            require(result["outcome"] in (-1, 0, 1), "outcome")
            profile = t["difficulty"] + "/" + t["tactic"]
            labels = ["all", profile, "mirror" if t["player"] == t["rival"] else "cross",
                      "P" + str(t["seat"]), t["player"], str(t["seed"])]
            if v3:
                labels.append(t["player"] + "/" + profile)
            for group in labels:
                values = groups[group]
                values[1 - result["outcome"]] += 1
                values[3] += result["dealt"]
                values[4] += result["taken"]
        scores = entry["scores"]
        require(groups["all"] == [scores[k] for k in ("wins", "draws", "losses", "dealt", "taken")],
                "score mismatch")
        for field in ("rounds", "frames"):
            require(sum(r[field] for r in results) == scores[field], field)
        output["modes"][entry["mode"]] = {
            "scores": scores, "diagnostics": entry["diagnostics"], "groups": dict(groups),
            "unique": len({r["sha256"] for r in results})}
        if v3:
            require(entry["presses"]["frames"] == scores["frames"], "incomplete input audit")
            require(entry["presses"]["attackFrames"] == scores["attackFrames"], "attack audit")
            for field in ("presses", "coverage", "support"):
                output["modes"][entry["mode"]][field] = entry[field]
            if entry["mode"] in ("adaptive", "curriculum"):
                audit = entry["support"]
                choices = entry["coverage"]["chosen"] if entry["coverage"] else entry["diagnostics"]["choices"]
                require(sum(choices) == audit["decisions"], "decision audit")
                require(0 <= audit["coveredCells"] <= audit["availableCells"], "coverage")
                require(0 <= audit["unseenStateDecisions"] <= audit["unseenChoiceDecisions"]
                        <= audit["decisions"], "unseen decisions")
    return output


def summarize(train, development, final, *, v3=False):
    if v3:
        require([b["seed"] for b in train["batches"]] == list(range(52101, 52109)), "curriculum")
        for i, b in enumerate(train["batches"]):
            require(b["stats"]["matches"] == 4 and b["epsilon"] == 45 - 5 * i, "batch")
            a = b["audit"]
            require(len(a["offered"]) == len(a["chosen"]) == len(train["actions"]), "actions")
            require(all(0 <= x <= y for x, y in zip(a["chosen"], a["offered"])), "illegal choice")
            require(2 * a["transferred"] <= a["acrossBlocks"]
                    <= a["projectileDamage"] - a["unlinkedDamage"], "delayed credit")
        teaching = train["training"]
        require(sum(teaching["labels"]) + teaching["unconfirmed"] + teaching["unavailable"]
                == teaching["edges"], "lost labels")
    require(train["sha256"] == development["sha256"] == final["sha256"], "weights changed")
    require(development["baseline"] == final["baseline"], "different controls")
    return {"baseline": final["baseline"], "training": train,
            "groupsOrder": ["wins", "draws", "losses", "dealt", "taken"],
            "development": reduce_study(development, True, train["sha256"], v3=v3),
            "final": reduce_study(final, False, train["sha256"], v3=v3)}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("train", "development", "final"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--v3", action="store_true", help="Validate the command and curriculum experiment")
    args = parser.parse_args()
    observed = summarize(*(json.loads(p.read_bytes()) for p in (args.train, args.development, args.final)), v3=args.v3)
    subdir = "ai-policy-edges" if args.v3 else "ai-policy-generalization"
    ref = Path(__file__).resolve().parents[3] / "docs" / subdir / "summary.json"
    require(observed == json.loads(ref.read_bytes()), "training, development or final results changed")
    print("Matched the frozen reports including all paired duel digests.")
