"""Reuse the complete t0 native state for identical initial setups, with an independent reference."""
import argparse
import json
import os
from pathlib import Path
import shutil
from capture import pad_tape, run_match, scenario
from verify import normalize


def run(work, names, trial, restore=False):
    base = work / "batch"
    room = base / trial
    if room.parent != base or trial in (".","..") or len(set(names)) != len(names):
        raise ValueError("expected a fresh private trial and unique tapes")
    room.mkdir()
    shutil.copytree(work / "match", room, dirs_exist_ok=True)
    specs = [scenario(key[:-1], int(key[-1])) for key in names]
    if any("life" in spec or key[:-1] in ("wide","clock") for key,spec in zip(names,specs)):
        raise ValueError("shared snapshot requires identical time, life and screen geometry")
    inputs = list(map(pad_tape,specs))
    if any(t["inputs"][0] != [0,0] for t in inputs):
        raise ValueError("the initial snapshot must precede all active input")
    inputs[0]["restore"] = restore
    (room/"input.json").write_bytes(json.dumps(inputs[0]).encode())
    if len(inputs)>1:
        if restore:
            raise ValueError("restore only on isolated tapes")
        (room/"sequence.json").write_bytes(json.dumps(inputs[1:]).encode())
    exe = base / "engine/Ikemen_GO.exe"
    os.environ["GOMAXPROCS"] = "2"
    run_match(exe, room, specs[0], timeout=2700)
    samples = []
    for line in (room / "trace.jsonl").read_bytes().splitlines():
        r = json.loads(line)
        if r[:3] == [0,"end",0]:
            samples.append([])
        samples[-1].append(r)
    if len(samples) != len(specs):
        raise ValueError("incomplete sequence")
    for key, spec, rows in zip(names, specs, samples):
        if [(r[0],r[2]) for r in rows if r[1]=="end"] != [(t,i) for t in range(spec["frames"]) for i in (0,1)]:
            raise ValueError("missing frame: "+key)
        payload = dict(scenario=spec, rows=rows)
        (room/(key+".json")).write_bytes(json.dumps(payload,separators=(",",":")).encode())
        # The same neutral match must agree with the independently launched trial.
        reference = work/f"{key}-0.json"
        if reference.exists() and not restore:
            ref = json.loads(reference.read_bytes())
            if ref["scenario"] != spec or list(map(normalize,ref["rows"])) != list(map(normalize,rows)):
                raise ValueError("independent projection changed: "+key)
        print(key,len(rows),[(r[0],r[2],r[10]) for r in rows if r[1]=="paid"],flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("work", type=Path)
    parser.add_argument("trial")
    parser.add_argument("names", nargs="+")
    parser.add_argument("--restore", action="store_true")
    args = parser.parse_args()
    run(args.work.resolve(), args.names, args.trial, args.restore)
