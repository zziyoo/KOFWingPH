"""Check the reduced R19S evidence used by the next scheduler stage.

This cross-checks committed reduced records and aggregates, not raw replay or
controller-level trigger instrumentation. It needs no archive or asset.
"""
import argparse
import hashlib
import json
from pathlib import Path

SHA256 = "603cae3344967da1cef5b76fdb1b8a40668147401bd0106ad6755c62891e3dda"
PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"

def require(ok, detail):
    if not ok:
        raise ValueError(detail)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("evidence", type=Path)
    args = parser.parse_args()
    data = args.evidence.read_bytes()
    require(hashlib.sha256(data).hexdigest() == SHA256, "unexpected R19S evidence blob")
    d = json.loads(data)
    require(d["referenceEngineCommit"] == PIN, "unexpected engine reference")
    scenarios = d["scenarios"]
    require(len(scenarios) == 8, "unexpected scenario population")
    births, ghosts, frames, root_writes, primary_writes = 0, 0, 0, 0, 0
    for name, v in scenarios.items():
        frames += v["doneFrame"] + 1
        root_writes += v["var59WriteCounts"]["root"]
        primary_writes += v["var59WriteCounts"]["primary30000"]
        require(v["var59WriteCounts"]["ghost30000"] == 0, name + ": ghost write")
        for seat in (1, 2):
            h = sorted((x for x in v["helperInstances"] if
                        x["p"] == seat and x["createdFrame"] == 0 and
                        x["createdByRole"] == "root"), key=lambda x: x["idx"])
            if not h:
                continue
            require([x["h"] for x in h[:4]] == [40000, 7600, 99999, 30000],
                    name + ": source creation order")
            require([x["idx"] for x in h[:4]] == [1, 2, 3, 4],
                    name + ": birth slots")
            require([x["kc"] for x in h[:4]] == [8, 9, 9, 9],
                    name + ": keyctrl masks")
            require([x["cmdInitOwnValues"] for x in h[:4]] ==
                    [[False], [True], [True], [True]], name + ": own commands")
            births += 1
        total = 0
        for seat, cycle in v["ghostCycles"]["bySeat"].items():
            n = cycle["total"]
            require(cycle["sameFrameDestroyCount"] == cycle["sameFrameRemoveCount"] == n,
                    name + seat + ": removal")
            require(cycle["cmdInitCount"] == 0 and cycle["maxPerFrame"] == 1,
                    name + seat + ": ghost command clock or duplicate")
            require(sum(cycle["byParentHId"].values()) == n ==
                    sum(r["count"] for r in cycle["parentRanges"]),
                    name + seat + ": parent count")
            require(all(r["count"] == r["last"] - r["first"] + 1
                        for r in cycle["parentRanges"]), name + seat + ": parent range")
            for sample in cycle["ghostSamples"]:
                require(sample["sameFrameDestroy"] and sample["sameFrameRemove"]
                        and sample["cmdInitCount"] == 0, name + seat + ": ghost sample")
            total += n
        require(total == v["ghostCycles"]["total"], name + ": scenario count")
        ghosts += total
    for scene, seat in (("prehold_c_f0_p1_long", "p1"),
                        ("prehold_z_f0_p2_long", "p2")):
        cycle = scenarios[scene]["ghostCycles"]["bySeat"][seat]
        require([(r["parentHId"], r["first"], r["last"], r["count"])
                 for r in cycle["parentRanges"]] ==
                [(7600, 2, 303, 302), (99999, 304, 344, 41)], scene + ": parent switch")
    require((frames, births, ghosts, root_writes, primary_writes) ==
            (2046, 13, 1258, 8, 8), "aggregate counts")
    print(f"{len(scenarios)} scenarios, {frames} frames; {births} primary births; "
          f"{ghosts} ghost births/removals; no ghost command initialization or writes; "
          f"{root_writes}/{primary_writes} root/primary writes")

if __name__ == "__main__":
    main()
