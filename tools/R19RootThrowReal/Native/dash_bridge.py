"""Validate and split the pinned private F8 batch for the dash Core verifier."""
import argparse
from decimal import Decimal
from hashlib import sha256
import json
from pathlib import Path
import re

import batch800
from dash_boundary import ROOT, cases, originals, require


def source(room):
    def lines(name):
        text = (room / "chars" / "cz" / name).read_bytes().decode("latin1")
        return [re.sub(r"\s+", "", s.partition(";")[0].lower()) for s in text.splitlines()]

    cns = lines("Zero2k0.cns")
    speed, = [row.split("=")[1].partition(",")[0] for row in cns if row.startswith("run.fwd=")]
    require(Decimal(speed)*256 == 1621, "run speed")
    cmd = list(filter(None, lines("Zero2k0.cmd")))
    i = cmd.index('name="ff"')
    require(cmd[i+1:i+3] == ["command=f,f", "time=10"], "FF command")
    common = lines("Zero2k0_common.cns")
    start, brake, end = (common.index(f"[statedef{n}]") for n in (100, 101, 105))
    require({"trigger1=animelem=2,>=0", "x=const(velocity.run.fwd.x)",
             "triggerall=time>12", 'trigger1=command!="holdfwd"', "value=101"} <= set(common[start:brake]),
            "run operators")
    require({"velset=0,0", "trigger1=animtime=-1", "trigger1=animtime=0"} <= set(common[brake:end]),
            "stop operators")
    air = lines("Zero2k0.air")
    start, brake, end = (air.index(f"[beginaction{n}]") for n in (100, 101, 105))

    def timing(rows):
        return [None if line == "loopstart" else int(line.split(",")[4])
                for line in rows if line == "loopstart" or line.startswith("100,")]

    require(timing(air[start:brake]) == [3, None, 2, 2, 2] and timing(air[brake:end]) == [3], "run AIR")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("dash", type=Path, help="F8 private dash observation root")
    p.add_argument("archive", type=Path)
    p.add_argument("output", type=Path)
    args = p.parse_args()
    work = args.dash / "batch"
    room = work / "batch"
    out = args.output.resolve()
    require(out.drive.upper() == "D:" and not out.is_relative_to(ROOT), "private D output only")
    reference = json.loads((ROOT/"docs/r19-root-throw-real/dash.json").read_bytes())
    require(sha256((room/"trace.jsonl").read_bytes()).hexdigest() == reference["batchTraceSha256"],
            "F8 traces changed")
    originals(args.archive, room)
    source(room)
    data = batch800.read(work, cases)
    batch800.check(data, cases)
    out.mkdir(parents=True)
    inputs = [json.loads((room/"input.json").read_bytes()), *json.loads((room/"sequence.json").read_bytes())]
    for (name, _), pads in zip(cases(), inputs[:8], strict=True):
        raw, _ = data[name+"-0"]
        (out/(name+".jsonl")).write_bytes(raw)
        (out/(name+".json")).write_bytes(json.dumps(pads).encode())
    print("8 native pairs verified, 8 ordinary tapes extracted")


if __name__ == "__main__":
    main()
