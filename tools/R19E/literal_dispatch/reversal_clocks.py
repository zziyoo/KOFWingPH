"""Verify D7 root animation ages without launching another match or staging any assets."""
import argparse
import csv
import gzip
import json
from pathlib import Path

import real_trace
from hit_observer import digest, table
from native import ROOT, require
from reversal_trace import DOC as D7, WINDOWS

REFERENCE = ROOT / "docs/r19-root-reversal-state-runtime/clocks.csv"


def clock(detail, seat):
    snap = detail[0]
    roles = detail[5], detail[8], detail[9]  # state program, animation, sprites
    require(set(roles) <= {0, 1} and detail[10] and len(detail[10]) == 5 and
            all(type(n) is int for n in (*roles, *snap[8:11], *detail[10])), "invalid clock")
    owners = "".join("O" if p == seat else "P" for p in roles)
    # Compare all counters and draw indices between physical seats. Publish just anim and curtime.
    return owners, snap[8], detail[10][0], snap[9], snap[10], *detail[10][1:]


def phases(row, seat):
    result = []
    for event in row["events"]:
        if event[0] not in ("P", "I", "S"):
            continue
        name = event[0] + str(event[1])
        if event[0] == "S":
            name += ">" + str(event[6])
        result.append((name, clock(event[-1], seat)))
    require(result and result[0][0] == "P-4", "missing root entry")
    result.append(("end", clock(row["detail"], seat)))
    return result


def project(folder, case, seat, refs):
    observed = {}
    with gzip.open(folder / "trace.gz") as lines:
        real_trace.headers(json.loads(next(lines)), seat, 11 if case == "p11" else 12)
        for before in lines:
            pre, row = json.loads(before), json.loads(next(lines))
            require(pre["begin"] == row["end"], "unpaired raw frames")
            t = pre["t"]
            if t not in refs:
                continue
            ref = refs[t]
            entry, end = pre["events"][-1], row["p1"]
            require(t not in observed and pre["round"] == 1 and entry[0] == "A" and
                    entry[1][:2] == [int(ref["state"]), int(ref["time"])] and
                    (entry[6] == seat) == (ref["owner"] == "own") and
                    end[0] == int(ref["end"]) and end[8] == int(ref["anim"]) and
                    int(end[16]) == int(ref["pending"]) and end == row["detail"][0] and
                    real_trace.timeline(row["events"]) == ref["path"], "changed D7 root path")
            seq = phases(row, seat)
            owners, anim, *_ = seq[0][1]
            require(owners[0] == ("O" if entry[6] == seat else "P") and anim == entry[1][8], "changed owner or animation before -4")
            observed[t] = seq
    require(list(observed) == list(refs), "incomplete D7 window")
    return observed


def paired(native):
    refs = {}
    with (D7 / "cycles.csv").open(encoding="ascii", newline="") as stream:
        for row in csv.DictReader(stream):
            refs.setdefault(row["case"], {})[int(row["t"])] = row
    require(refs.keys() == WINDOWS.keys(), "unexpected cycle cases")
    for case, frames in refs.items():
        first, second = [project(native / f"{case}{s+1}", case, s, frames) for s in (0, 1)]
        require(first == second, f"clock mirror mismatch in {case}")
        for t, seq in first.items():
            before, entry, age = seq[0][1][:3]
            after, end, final = seq[-1][1][:3]
            path = "|".join(f"{tag}@{snap[1]}/{snap[2]}" for tag, snap in seq[1:-1]
                            if not tag.startswith("P-"))
            yield dict(case=case, t=t, entryOwner=before, entryAnim=entry, entryClock=age,
                       path=path, endOwner=after, endAnim=end, endClock=final)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--native", type=Path, required=True, help="local D7 --check output")
    parser.add_argument("--check", action="store_true", help="compare against the D8 clock table")
    args = parser.parse_args()
    native = args.native.resolve()
    require((ROOT / "build").resolve() in native.parents, "use a private D7 build")
    for name in ("receipt.json", "cycles.csv", "prefix.csv"):
        require((native / name).read_text("ascii") == (D7 / name).read_text("ascii"),
                "run D7 --check first")
    rows = list(paired(native))
    require(len(rows) == 122, "incomplete D7 coverage")
    data = table(rows)
    if args.check:
        require(data == REFERENCE.read_text("ascii"), "changed D8 animation clocks")
    else:
        (native / "clocks.csv").write_text(data, encoding="ascii", newline="\n")
    print(f"Verified {len(rows)} animation clocks per seat. SHA-256 {digest(data)}")


if __name__ == "__main__":
    main()
