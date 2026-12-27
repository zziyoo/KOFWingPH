"""Read-only cross-check against H. Neither the importer nor the S0 runner reads these frames."""

import argparse
from collections import Counter
import csv
from functools import cache
from hashlib import sha256
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
H = "fd902324d49f0dffdced7578800fca804f4efe2c"
DIR = "docs/r19-root-scheduling/evidence"
RUNS = ("Z-foreign", "Z-start", "Z-round")
PRE = ("state", "time", "ctrl", "anim", "elem", "animTime")
AFTER = ("end", "endTime", "endCtrl", "face")
MANIFEST = "319e04ab832c4c729f819a6d5254302f5312bdccd5b38818608a39c47ee09216"
TABLES = ("sources", "runs", "intro-Z", "frames-Z", "changes", "ranges", "reset")


def require(ok, where):
    if not ok:
        raise ValueError(f"H evidence mismatch at {where}")


def read(name, digest):
    data = subprocess.check_output(
        ["git", "--no-replace-objects", "--no-lazy-fetch", "show", f"{H}:{DIR}/{name}"], cwd=ROOT)
    require(sha256(data).hexdigest() == digest, name)
    return data


@cache
def manifest():
    return json.loads(read("manifest.json", MANIFEST))


@cache
def table(name):
    info = manifest()["tables"][name]
    data = read(name + ".csv", info["sha256"])
    rows = list(csv.DictReader(data.decode("ascii").splitlines()))
    require(len(rows) == info["rows"], name)
    return rows


def for_run(name, run, round_no):
    return [r for r in table(name) if r["run"] == run and int(r["r"]) == round_no]


def metadata(run):
    matches = [r for r in table("runs") if r["run"] == run]
    require(run in RUNS and len(matches) == 1, run)
    return matches[0]


def numbers(row, *keys):
    return tuple(int(row[key]) for key in keys)


def opening(run="Z-foreign", round_no=1):
    """P1 from preparation through the first controllable action, inclusive.

    H deduplicated equal first intros. Frame-end facing and pre-action AIR
    are the only samples for those fields. No missing phase is synthesized.
    """
    meta = metadata(run)
    require(round_no == 1 or (round_no == 2 and run == "Z-round"), (run, round_no))
    rows = for_run("intro-Z", meta["intro"], 1) if round_no == 1 else []
    rows.extend(r for r in for_run("frames-Z", run, round_no) if int(r["t"]) <= 0)
    start = int(rows[0]["f"])
    fight = int(meta["t0"].split("|")[round_no - 1])
    require(fight - start + 1 == len(rows), (run, "opening length"))
    result = []
    for i, row in enumerate(rows):
        f = start + i
        ctrl = int(f == fight)
        require(numbers(row, "f", "t", "ctrl", "endCtrl", "face", "owner", "pending")
                == (f, ctrl - 1, ctrl, ctrl, 1, 0, 0) and not (row["k1"] or row["k2"]),
                (run, f, "control"))
        result.append(dict(f=f, frame=i, rs=int(row["rs"]), path=row["path"],
                           pre=dict(zip(PRE, numbers(row, *PRE))),
                           after=dict(zip(("state", "time", "ctrl", "face"), numbers(row, *AFTER)))))
    return result


def verify_opening(run, round_no):
    rows = opening(run, round_no)
    first = round_no == 1
    start, fight = rows[0]["f"], rows[-1]["f"]
    require((start, fight) == ((0, 123) if first else (537, 572)), (run, "round"))
    # Independently check the archived clocks, including the loop at AnimTime=0.
    for row in rows:
        i = row["frame"]
        before, after = row["pre"], row["after"]
        if first:
            pre_state = 5900 if i == 0 else (190 if i <= 116 else 0)
            post_state = 190 if i < 116 else 0
            age = i if pre_state else i - 116
        else:
            pre_state = post_state = 5900 if row["f"] < fight else 0
            age = i if pre_state else 0
        require((before["state"], before["time"], after["state"], after["time"])
                == (pre_state, age, post_state, age + 1 if pre_state == post_state else 1),
                (run, row["f"], "transition"))
        require(row["rs"] == (2 if row["f"] == fight else int(i >= 29)), (run, row["f"], "phase"))
        if pre_state == 190:
            elem = 1 if i == 116 else sum(i >= edge for edge in (0, 5, 12, 19, 37, 46, 55, 64, 93, 102, 110))
            air = (190, elem, i - 116)
        else:
            tick = i - 116 if first and i else i
            air = (0, 1 + tick // 5, tick - 103)
        require(tuple(before[k] for k in PRE[3:]) == air, (run, row["f"], "pre AIR"))
    changes = [(int(r["f"]), r["site"], *numbers(r, "old", "to", "animTime"))
               for r in for_run("changes", run, round_no) if int(r["f"]) <= fight]
    expected = [(0, "STCOMMON@2484", 5900, 190, -103), (116, "ST@193", 190, 0, 0)]
    require(changes == (expected if first else []), (run, "authored state changes"))
    sites = [(r["site"], r["kind"]) for r in for_run("ranges", run, round_no) if int(r["f"]) == start]
    required = [("ST1@743", "s"), ("ST1@743", "g")]
    if first:
        required += [("STCOMMON@2459", "s"), ("STCOMMON@2459", "g"),
                     ("STCOMMON@2474", "v"), ("STCOMMON@2479", "f")]
    require(sites == required, (run, "initial range writes"))
    return dict(start=start, firstCtrl=fight, frames=len(rows), atControl=rows[-1]["pre"],
                firstRoundState1=next(r["f"] for r in rows if r["rs"] == 1),
                faceAfter=rows[-1]["after"]["face"],
                selected=[dict(f=f, site=site, old=a, target=b, animTime=air)
                          for f, site, a, b, air in changes],
                projectionSha256=sha256(json.dumps(rows, sort_keys=True, separators=(",", ":")).encode()).hexdigest())


def controls():
    """Post-control boundaries only. These tests do not extend the S0 runner."""
    active = {run: {int(r["t"]): r for r in for_run("frames-Z", run, 1)} for run in RUNS}
    start, foreign = active["Z-start"], active["Z-foreign"]
    require(start[8]["k1"] == "s" and start[8]["buf"] == "start=1" and
            [i for i, r in start.items() if r["end"] == "195"] == list(range(8, 35)) and
            numbers(start[35], "state", "time", "animTime", "end", "endCtrl") == (195, 27, 0, 0, 1),
            "Start window")
    require(foreign[8]["k2"] == "y" and numbers(foreign[8], "end", "pending") == (780, 1) and
            [i for i, r in foreign.items() if r["owner"] == "1"] == list(range(9, 18)), "borrowed window")
    for t in range(9, 18):
        r = foreign[t]
        path = r["path"].replace("?", "").split("|")
        require(numbers(r, "state", "time", "end") == (780, t - 9, 780 if t < 17 else 0)
                and "-3" not in path and "-2" in path and ("-1" in path) == (t == 17)
                and f"v10={t - 7}" in r["atEnd"].split("|"), ("foreign", t))
    require(foreign[17]["path"].endswith("s0|i0|0|-10|-1"), "return and re-entry")
    result = {}
    for run, expected in (("Z-start", [(8, "CMD@1086", 195), (35, "ST@287", 0)]),
                          ("Z-foreign", [(8, "engine", 780), (17, "PEER@140", 0)])):
        found = [(int(r["t"]), r["site"], int(r["to"])) for r in for_run("changes", run, 1)
                 if 0 <= int(r["t"]) <= expected[-1][0]]
        require(found == expected, (run, "post-control"))
        result[run] = [dict(t=t, site=site, target=target) for t, site, target in found]
    result["foreignOwner"] = dict(fromT=9, throughT=17, state=780, v10AtT9=2, v10AtT17=10,
                                  pathAtReturn=foreign[17]["path"])
    return result


def audit():
    source, = [r for r in table("sources") if r["case"] == "Z"]
    trials = [r for r in table("runs") if r["case"] == "Z"]
    orders = Counter(r["load"] for r in trials)
    suffix = "|ST1|ST2|CMD|STCOMMON|FUNC|ACTION|DEMO|DIZZY|GUARD|SCORE|SYSTEM|TAG|TRAIN"
    require(orders == {"ST|ST0" + suffix: 13, "ST0|ST" + suffix: 15}, "actual load orders")
    compiled, = {r["compiled"] for r in trials}
    first = [verify_opening(run, 1) for run in RUNS]
    require(first[0] == first[1] == first[2], "same published opening")
    second = verify_opening("Z-round", 2)
    reset = {r["step"]: r["cells"] for r in for_run("reset", "Z-round", 2) if r["f"] == "537"}
    require(reset["before"] == reset["end"] == "f1=1|" + reset["cleared"]
            and reset["cleared"] == reset["prepared"] == reset["ready"], "round 2 persistence")
    return {
        "commit": H, "path": DIR, "manifestSha256": MANIFEST,
        "tablesSha256": {name: manifest()["tables"][name]["sha256"] for name in TABLES},
        "engine": manifest()["pin"], "binarySha256": manifest()["binary"],
        "archiveSha256": source["archive"], "definitionSha256": source["definition"],
        "orderCounts": dict(sorted(orders.items())), "acceptedDefinitionsSha256": compiled,
        "runs": {run: {k: metadata(run)[k] for k in ("intro", "load", "seed", "pal", "gap", "p1", "p2", "sha256")} for run in RUNS},
        "scope": "Archived P1 only. Round 1 pre-control rows share the Z-foreign intro. AIR sampled before action, facing after action.",
        "round1": first[0], "Z-round/2": {**second, "reset": reset},
        "postControlChecks": controls(),
    }


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", type=Path, help="compare against a saved summary")
    args = parser.parse_args()
    summary = audit()
    if args.check:
        require(json.loads(args.check.read_text(encoding="utf-8")) == summary, args.check)
        print("H opening and controls passed")
    else:
        print(json.dumps(summary, indent=2))
