"""Recheck D8 private trace pairs and extract numeric command helper observations.

No trace drives the runtime. Run only against the intact private D8 capture.
"""
import argparse
import gzip
import hashlib
import json
import re
from pathlib import Path

import reversal_prefix as prior
from native import ROOT, require
from reversal_trace import who

def receipt(folder, side, source):
    path = folder / f"parent{side}" / "trace.gz"
    actor = who(side - 1)
    rows = []
    clocks = []
    local = {10000: [0, 0], 31250: [0, 0]}
    parent = 0
    writes = []
    pre = None
    for line in gzip.open(path, "rt", encoding="utf-8"):
        row = json.loads(line)
        if "begin" in row:
            pre = row
            continue
        if "end" not in row:
            continue
        require(pre is not None and pre["begin"] == row["end"], "missing frame")
        t = pre["t"]
        ev = pre["events"] + row["events"]
        rng = [e for e in ev if e[0] == "dep" and e[4] == "rng"]
        start = pre["events"][0][4]
        end, = [e[1] for e in ev if e[0] == "endSeed"]
        prior.verify_draws(start, [e[-1] for e in rng], end)
        require(not clocks or clocks[-1][1] == start, "nonconsecutive RNG stream")
        clocks.append([start, end, ["watched" if e[3] == actor else "peer" if e[3] == who(2-side)
                                   else "unscoped" if e[3] == "-" else "helper" for e in rng]])
        for e in row["events"]:
            if e[0] != "V" or e[1] != 12000 or e[5] == "read":
                continue
            match = re.fullmatch(rf"{side}h(10000|31250)#\d+", e[3])
            require(match is not None, "unknown writer")
            child = int(match[1])
            if e[4] == actor:
                require(e[5:8] == ["set","v",12], "unexpected parent write")
                parent = e[8]
                writes.append([t, child, parent])
            elif e[3] == e[4] and e[6] == "v" and e[7] in (1,2):
                local[child][e[7]-1] = e[8]
        if 14 <= t <= 40:
            command, = [e[-1].get("reppux",0) for e in pre["events"] if e[0] == "C"]
            require(row["vars"][0].get("12",0) == parent, "parent observation")
            rows.append([t, command, parent, *local[10000], *local[31250]])
        pre = None
    expected = next(r for r in source["results"] if r["case"] == "parent" and r["side"] == side)
    require(len(clocks) == expected["frames"] and
            prior.digest(json.dumps(clocks)) == expected["stream"] and len(rows) == 27,
            "D8 stream receipt mismatch")
    require(writes == [[t, (10000,31250)[i], v] for t,i,_,v in expected["parentWrites"]],
            "D8 ordered parent writes mismatch")
    return {"seat":side,"rawSha256":hashlib.sha256(path.read_bytes()).hexdigest(),
            "stream":expected["stream"],"rows":rows,"writes":writes}

def main():
    p = argparse.ArgumentParser()
    p.add_argument("capture",type=Path)
    p.add_argument("archives",type=Path,nargs="+")
    p.add_argument("--out",type=Path,required=True)
    args = p.parse_args()
    prior.helper_source(args.archives)
    source = json.loads((ROOT / "docs/r19-root-reversal-state-runtime/prefix.json").read_bytes())
    samples = [receipt(args.capture, side, source) for side in (1,2)]
    require(samples[0]["rows"] == samples[1]["rows"] and samples[0]["writes"] == samples[1]["writes"],"mirror divergence")
    result = {"nativeRerun":False,"source":"D8 parent traces",
              "columns":["t","commandRemaining","parentValue","local1","timer1","local2","timer2"],
              "samples":samples}
    args.out.write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")

if __name__ == "__main__":
    main()
