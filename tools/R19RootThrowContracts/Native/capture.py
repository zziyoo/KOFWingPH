"""Real pad probes for the pinned F3 observer, in private one-vs-one match rooms."""
import argparse
import subprocess
import json
import os
import re
from pathlib import Path
import shutil
import sys

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19RootThrow"))


FRAMES = dict(swap=810, triple=1230, wide=445, follow=445, away=445, shiftko=315, near=385, far=385, edge=385, walk=385, recast=395,
              clock=385, close=385, outer=385, beyond=161, spare=385, lethal=315, chase=725)


def scenario(name, a):
    b = 1 - a
    f, back = (4, 8) if a else (8, 4)
    pads = []

    def cast(seat, start, away):
        for i, key in enumerate([2, 2 | away, away, 16]):
            pads.append([seat, start+i, start+i, key])

    if name in ("away","wide","follow"):
        pads.extend([[a, 4, 67, back], [b, 4, 103, back]])
        cast(a, 111, back)
        if name == "follow":
            pads.append([a, 352, 409, f])
    else:
        duration = {"far": 14, "edge": 12, "near": 15, "close": 24, "outer": 11, "beyond": 10}.get(name, 40)
        pads.append([a, 4, 3+duration, f])
        cast(a, 52 if name == "shiftko" else 51, back)
        if name == "walk":
            pads.append([a, 292, 313, f])
        elif name == "recast":
            cast(a, 293, back)
        elif name == "chase":
            pads.append([a, 292, 381, f])
            cast(a, 389, back)
        elif name == "swap":
            pads.append([b, 376, 465, back])
            cast(b, 473, f)
        elif name in ("triple","long"):
            for start in ([376,798] if name == "triple" else [376+422*i for i in range(8)]):
                pads.append([a, start, start+89, f])
                cast(a, start+97, back)
    life = {"shiftko": 1, "spare": 116, "lethal": 115}.get(name)
    return dict(seat=a, frames=3691 if name == "long" else FRAMES[name], opponent="mirror", pads=pads,
                **({"life": life} if life else {}))


def run_match(exe, room, spec, timeout=1800):
    fighter = (room / "definition").read_text()
    cmd = [exe, "-p1", fighter, "-p2", fighter, "-s", "stages/kfm.def",
           "-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound"]
    if spec.get("speedtest"):
        cmd.append("-speedtest")
    if "life" in spec:
        cmd += [f"-p{2-spec['seat']}.life", str(spec["life"])]
    with (room / "match.log").open("wb") as log:
        subprocess.run(cmd, cwd=room, stdout=log, stderr=log, timeout=timeout,
                       env=dict(os.environ, PATH=str(exe.parent/"lib")+os.pathsep+os.environ["PATH"]),
                       check=True)


def pad_tape(spec, restore=False):
    tape = [[0, 0] for _ in range(spec["frames"])]
    for seat, first, last, mask in spec["pads"]:
        for t in range(first,last+1):
            tape[t][seat] |= mask
    return dict(frames=len(tape), inputs=tape, restore=restore)


def replay(work, spec, restore):
    # Preserve a finished raw trace if a launcher was interrupted after recording.
    room = work / spec["room"]
    exe = work / "engine/Ikemen_GO.exe"
    config = pad_tape(spec, restore)
    src = room / "input.json"
    trace = room / "trace.jsonl"

    def completed():
        if not src.exists() or not trace.exists() or json.loads(src.read_bytes()) != config:
            return None
        data = [json.loads(line) for line in trace.read_bytes().splitlines()]
        expected = [(t, i) for t in range(spec["frames"]) for i in (0,1)]
        if [(r[0],r[2]) for r in data if r[1]=="end"] == expected:
            return data
        return None

    saved = completed()
    if saved:
        return saved
    src.write_bytes(json.dumps(config).encode())
    trace.write_bytes(b"")
    run_match(exe, room, spec)
    result = completed()
    if not result:
        raise ValueError("incomplete ticks")
    return result


def capture(work, name, seat, mode):
    key = name + str(seat)
    room = f"run-{key}"
    if not (work / room).is_dir():
        shutil.copytree(work / "match", work / room)
        if name == "wide":
            stage = work / room / "stages/kfm.def"
            text = stage.read_text(encoding="utf-8")
            for field, value in [("zoomout", "0.4"), ("zoomin", "0.4")]:
                text, count = re.subn(r"(?m)^"+field+r" = 1\b", field+" = "+value, text)
                if count != 1:
                    raise ValueError(field)
            stage.write_text(text.replace("[Camera]", "[Camera]\nstartzoom = 0.4"), encoding="utf-8")
        if name == "clock":
            fight = work / room / "data/fight.def"
            text, count = re.subn(r"(?m)^ctrl\.time = 3\b", "ctrl.time = 4", fight.read_text(encoding="utf-8"))
            if count != 1:
                raise ValueError("wrong control time")
            fight.write_text(text, encoding="utf-8")
    dest = work/f"{key}-{mode}.json"
    spec = scenario(name, seat)
    if dest.exists() and json.loads(dest.read_bytes())["scenario"] == spec:
        return
    rows = replay(work, dict(spec, room=room), bool(mode))
    dest.write_bytes(json.dumps(dict(scenario=spec, rows=rows), separators=(",", ":")).encode())
    print(key, mode, [(r[0], r[1], r[2], r[4], r[10]) for r in rows
                      if r[1] in ("acquire", "paid", "self", "active", "send")], flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("work", type=Path)
    parser.add_argument("mode", type=int, choices=(0,1))
    parser.add_argument("names", nargs="*")
    parser.add_argument("--seat", type=int, choices=(0,1))
    args = parser.parse_args()
    os.environ.setdefault("GOMAXPROCS", "2")
    if any(name not in FRAMES for name in args.names):
        parser.error("use batch.py for the long trial")
    for seat in ([args.seat] if args.seat is not None else (0,1)):
        for name in args.names or FRAMES:
            capture(args.work.resolve(), name, seat, args.mode)
