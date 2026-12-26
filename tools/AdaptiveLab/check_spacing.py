"""Recompute M4 comparisons from the public tables. Python 3.11+, no models or logs."""
import csv
from collections import defaultdict
from pathlib import Path
from statistics import mean


def read(name):
    folder = Path(__file__).resolve().parents[2] / "docs" / "adaptive-m4"
    with (folder / (name + ".csv")).open(encoding="utf-8", newline="") as source:
        return list(csv.DictReader(source))


def check(ok, why):
    if not ok:
        raise ValueError(why)


def summarize(rows):
    def total(key):
        return sum(int(row[key]) for row in rows)
    games = total("games")
    net = sum(round(float(r["net"]) * int(r["games"])) for r in rows) / games
    def ratio(a, b):
        return f"{total(a)}/{total(b)}"
    return (f'{total("wins")}/{total("draws")}/{total("losses")} {net:+.2f} '
            f'{ratio("timeouts", "games")} {ratio("unusedPressEdges", "pressEdges")} '
            f'{ratio("effective", "attacks")} {total("whiffs")} {ratio("starts", "commands")} '
            f'{total("blocks")} {ratio("antiAirs", "jumps")} {ratio("repeatJumpIns", "jumpIns")}')


def main():
    key = lambda row: (row["trainSeries"], row["subject"], row["opponent"])
    pairs = defaultdict(dict)
    for row in read("pairs"):
        block = pairs[key(row)]
        seed = int(row["seed"])
        check(seed not in block, "Duplicate seed")
        block[seed] = row
    check(len(pairs) == 3 * 32, "Missing matchups")
    summaries = defaultdict(list)
    for r in read("matches"):
        group, subject, rival = r["group"], r["subject"], r["opponent"]
        if group not in ("known", "novel", "duel"):
            continue
        block = pairs[key(r)]
        start = int(r["firstSeed"])
        check(set(block) == set(range(start, start + 24)) and int(r["games"]) == 48, "Seat sample")
        for field in ("result", "net", "timeout", "attacks", "effective", "whiffs", "blocks", "commands", "starts"):
            values = [int(p[f"p{s}_{field}"]) for p in block.values() for s in (1, 2)]
            if field == "result":
                for outcome, column in ((1, "wins"), (0, "draws"), (-1, "losses")):
                    check(values.count(outcome) == int(r[column]), column)
            elif field == "net":
                check(round(mean(values), 6) == float(r[field]), field)
            else:
                check(sum(values) == int(r["timeouts" if field == "timeout" else field]), field)
        summaries[(rival, subject)].append(r)
        if group != "duel":
            summaries[(group, subject)].append(r)
            summaries[("external", subject)].append(r)
    print("rival policy W/D/L net timeout/games unused/edges effective/attacks whiffs starts/commands blocks AA/jumps repeat/ins")
    for (rival, subject), rows in sorted(summaries.items()):
        print(rival, subject, summarize(rows))
    # Seat results share a seed. Keep them together and compare the same rival, seed
    # and training series. Repeated training series reuse the external test stream.
    for rival in ("hard-guard", "expert-guard", "hard-jump", "low-counter", "bait-rush", "candidate"):
        def score(policy):
            return {(t, seed): (int(p["p1_result"]) + int(p["p2_result"]),
                                int(p["p1_timeout"]) + int(p["p2_timeout"]))
                    for (t, model, opponent), block in pairs.items() if model == policy and opponent == rival
                    for seed, p in block.items()}
        new, reference = score("spacing"), score("clone")
        check(len(new) == 72 and new.keys() == reference.keys(), "Paired comparison")
        def delta(i):
            changes = [new[k][i] - reference[k][i] for k in new]
            return (sum(v > 0 for v in changes), changes.count(0), sum(v < 0 for v in changes))
        print(rival, "M4 vs clone, higher/equal/lower paired score", delta(0), "timeouts", delta(1))


if __name__ == "__main__":
    main()
