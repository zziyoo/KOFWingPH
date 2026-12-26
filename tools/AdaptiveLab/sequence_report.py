"""Export only aggregate synthetic metrics and (outcome, HP margin) seat pairs. No paths or inputs."""
import csv
import json
from pathlib import Path
import sys


def read(logs, name):
    raw = (logs / (name + ".json")).read_bytes()
    return json.loads(raw.decode("utf-16" if raw.startswith(b"\xff\xfe") else "utf-8-sig"))["data"]


def write(directory, name, rows):
    with (directory / (name + ".csv")).open("w", newline="", encoding="utf-8") as output:
        writer = csv.DictWriter(output, fieldnames=rows[0], lineterminator="\n")
        writer.writeheader()
        for row in rows:
            writer.writerow({k: round(v, 6) if isinstance(v, float) else v for k, v in row.items()})


def summarize(logs, dest):
    dest.mkdir(parents=True, exist_ok=True)
    decisions, fights, pairs = [], [], []
    stats = ("games wins draws net dealt taken timeouts starts commands attacks effective whiffs blocks "
             "antiAirs jumps ownJumps shortHops pokes stops cancels presses releases shortHolds longHolds "
             "meanHoldFrames moveKinds effectiveMoveKinds moveEntropyBits topMoveShare attackRate guardRate frames").split()

    def add(group, series, model, digest, rival, stage, row):
        fights.append(dict(group=group, series=series, model=model, checksum=digest, opponent=rival, stage=stage,
                           losses=row["games"] - row["wins"] - row["draws"], **{k: row[k] for k in stats}))

    for series in [4, 6, 7]:
        run = read(logs, f"train-{series}")
        add("train", series, "teacher", "", "mixed", "wing-galaxy", run["trainStats"])
        for m in run["results"]:
            for split in ["validation", "test"]:
                s = m[split]
                decisions.append(dict(
                    series=series, split=split, model=m["output"], checksum=m["Checksum"],
                    updates=m["Updates"], visits=run["visits"], epoch=m.get("SelectedEpoch", "mean13-18"),
                    examples=s["Decisions"], exact=s["Exact"], macroRecall=s["MacroRecall"],
                    **{k: s["Recall"][k] for k in "jump cover wait approach normal link motion".split()},
                    jumpSupport=s["Support"]["jump"], matched=s["MatchedEdges"], predicted=s["PredictedEdges"],
                    rising=s["RisingEdges"], falsePressPlans=s["PredictedPlans"]-s["TruePositivePlans"],
                    missedPressPlans=s["AttackEdges"]-s["TruePositivePlans"], motions=s["Motions"],
                    exactMotions=s["ExactMotions"], holdMatches=s["ExactWithDuration"], holds=s["PrimitivePresses"],
                    **{f"hold{h}": f"{s['MatchedHolds'][i]}/{s['HoldSupport'][i]}" for i, h in enumerate([1, 2, 5])}
                ))
        known = {m["output"]: m["Checksum"] for m in run["results"]}
        groups = ["holdout"] if series == 4 else []
        for group in groups + [f"confirm-{series}", f"audit-{series}"]:
            for model in read(logs, group):
                name, digest = model["subject"], model["Checksum"]
                if group.startswith("audit-") and name == "previous":
                    name = "average.nkai"
                if name != "previous" and known[name] != digest:
                    raise ValueError(f"Unexpected checkpoint {group} {name}")
                for item in model["reports"]:
                    results, row = item["outcomes"], item["stats"]
                    if (len(results) != row["games"] or len(results) % 2 or
                            sum(r[0] == 1 for r in results) != row["wins"] or
                            sum(r[0] == 0 for r in results) != row["draws"] or
                            abs(sum(r[1] for r in results) / len(results) - row["net"]) > .00001):
                        raise ValueError(f"Seat summary mismatch {group} {name}")
                    add(group, series, name, digest, item["opponent"], item["arena"], row)
                    for i in range(0, len(results), 2):
                        a, b = results[i:i+2]
                        pairs.append(dict(group=group, model=name, opponent=item["opponent"], seed=item["seed"]+i//2,
                                          p1Result=a[0], p1Net=a[1], p2Result=b[0], p2Net=b[1]))
                add(group, series, name, digest, "aggregate", "mixed", model["aggregate"])
    gate = read(logs, "gate")
    if gate["activated"] or gate["candidate"] != read(logs, "train-4")["results"][2]["Checksum"]:
        raise ValueError("Expected the first offline candidate and a read-only gate.")
    for key in ["original", "before", "after"]:
        add("gate", 4, key, gate["candidate" if key == "after" else "previous"], "normal-guard",
            "wing-twin-dragon-tower", gate[key])
    league = read(logs, "league")
    add("league", 4, "clone.nkai", league["a"], "candidate.nkai", "wing-galaxy", league["statsA"])
    write(dest, "imitation", decisions)
    write(dest, "matches", fights)
    write(dest, "pairs", pairs)


if __name__ == "__main__":
    summarize(Path(sys.argv[1]), Path(sys.argv[2]))
