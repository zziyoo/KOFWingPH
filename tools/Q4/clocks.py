"""Reproduce Q3 release differences from both untouched collections of private traces."""
import argparse
import gzip
import hashlib
import json
from pathlib import Path

DOCS = Path(__file__).resolve().parents[2] / "docs"


def read(path):
    return json.loads(path.read_bytes())


def require(ok, message):
    if not ok:
        raise ValueError(message)


def observe(folder, key, expected):
    run = key if "extra" not in expected else f"{key[:-1]}-tail{expected['extra']}-{key[-1]}"
    trace = folder.parent / run / "trace.gz"
    retired = released = previous = None
    draws = []
    with gzip.open(trace) as stream:
        next(stream)
        for i, (_, end) in enumerate(zip(stream, stream)):
            if b'"projectile"' not in end:
                continue
            row = json.loads(end)
            require(row["end"] == i, f"{run} discontinuity at {i}")
            tick = i - 385
            events = row["events"]
            phases = [e for e in events if e[0] == "projectile"]
            if any(e[0] == "spent" for e in events):
                require(retired is None and phases[-1][9][0] == 0, f"{run} invalid retirement")
                retired, previous = tick, 0
                continue
            if retired is None:
                continue
            require(released is None and phases[0][1] == "initial", f"{run} second slot at {tick}")
            cursor = phases[0][9][0]
            require(cursor - previous in (0, 1), f"{run} invalid Draw count at {tick}")
            draws.append(cursor - previous)
            if any(e[0] == "free" for e in events):
                require(len(phases) == 2 and phases[1][4] == -(2**31) and phases[1][9] is None,
                        f"{run} slot tick after free")
                released = tick
            else:
                require(cursor == phases[-1][9][0] < 28, f"{run} update consumed Draw time")
                previous = cursor
    require((retired, released) == (expected["retire"], expected["free"]), f"{run} schedule drift")
    require(sum(draws) == 28 and draws[-1] == 1 and len(draws) == released-retired, f"{run} release clock")
    with trace.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    return dict(retire=retired, free=released, draws=sum(draws), skipped=draws.count(0),
                intervals="".join(map(str, draws)), traceSHA256=digest)


def compare(original, fresh):
    frozen = read(DOCS / "integration-q3/d-native.json")
    native = read(DOCS / "r19-root-command-impact/native.json")
    a, b = (read(p / "release.json") for p in (original, fresh))
    require(b == frozen["release"] and a.keys() == b.keys(), "Q3 collection changed")
    delta = {k: dict(prior=a[k], current=b[k]) for k in a if a[k] != b[k]}
    require(delta == frozen["releaseDelta"], "D12/Q3 schedules differ from Q3 evidence")
    evidence = {}
    for row in native["results"]:
        name = row["case"]
        if name not in {"parent", "near", "nearGuard", "control", "pause", "super", "miss"}:
            continue
        key = name + str(row["seat"])
        prior, current = observe(original, key, a[key]), observe(fresh, key, b[key])
        require(prior["retire"] == current["retire"] == row["retirement"], key + " retirement drift")
        require(prior["draws"] == current["draws"] == row["releasedAtCursor"], key + " duration drift")
        start = 60 if name == "miss" else row["retirement"]
        evidence[key] = dict(start=start, prior=prior, current=current)
    totals = {}
    for clock in ("prior", "current"):
        def rows(key):
            return evidence[key][clock]["free"] - evidence[key]["start"] + 1
        totals[clock] = dict(branchRows=sum(rows(k) for k in evidence if not k.startswith("parent")),
                             ordinaryRows=rows("parent1") + rows("parent2"))
    require(len(evidence) == 14 and totals["prior"]["branchRows"] == 460, "incomplete D13 evidence")
    changed = [k for k, v in evidence.items() if v["prior"]["free"] != v["current"]["free"]]
    require(len(changed) == 4, "unexpected release difference set")
    for key in changed:
        x, y = evidence[key]["prior"], evidence[key]["current"]
        print(key, "retired", x["retire"], "free", x["free"], "->", y["free"],
              "skipped", x["skipped"], "->", y["skipped"])
    return dict(totals=totals, changed=changed, slots=evidence)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("original", type=Path)
    parser.add_argument("q3", type=Path)
    parser.add_argument("--require-identical-free", action="store_true", help="reproduce the failing physics-only assumption")
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    result = compare(args.original, args.q3)
    print(result["totals"])
    if args.require_identical_free and result["changed"]:
        raise SystemExit(2)
    if args.out:
        args.out.write_text(json.dumps(result, indent=2) + "\n", encoding="utf8")
