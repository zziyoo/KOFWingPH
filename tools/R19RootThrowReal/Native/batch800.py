"""Reuse a real t0 GameState for equal-life full-health inputs on a busy machine.

Each subsequent tape starts with a private engine LoadState, including pad
history and clocks. For t>0 compare all loaded roots and every event. The
observer labels epoch t=0 loads as end, not loaded. Keep those separate.
"""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path

from probe800 import plans, private_room, require
from capture import pad_tape, run_match


LONG = "7509324d577353d48e5042d4f7118f72bd2d5411340b3d56d376a6701e6e8823"


def cases():
    for name, _ in plans(0):
        for seat in (0, 1):
            spec = dict(plans(seat))[name]
            if "life" not in spec:
                yield f"{name}-{seat}", spec


def play(work, source, cases=cases):
    exe = work / "engine/Ikemen_GO.exe"
    require(sha256(exe.read_bytes()).hexdigest() == LONG, "wrong F4 long observer")
    room = work / "batch"
    entries = list(cases())
    require(entries and len({name for name, _ in entries}) == len(entries), "duplicate or empty trials")
    require(all("life" not in spec and spec["opponent"] == "mirror" and
                spec.get("speedtest") == entries[0][1].get("speedtest") for _, spec in entries),
            "different opening setup in batch")
    inputs = [pad_tape(spec, mode) for mode in (False, True) for _, spec in entries]
    require(all(t["inputs"][0] == [0, 0] for t in inputs), "input at t0")
    private_room(source, room)
    (room / "input.json").write_bytes(json.dumps(inputs[0]).encode())
    (room / "sequence.json").write_bytes(json.dumps(inputs[1:]).encode())
    os.environ.setdefault("GOMAXPROCS", "2")
    run_match(exe, room, entries[0][1], timeout=3600)


def read(work, cases=cases):
    room = work / "batch"
    inputs = [json.loads((room / "input.json").read_bytes())]
    inputs.extend(json.loads((room / "sequence.json").read_bytes()))
    expected = [(f"{name}-{mode}", pad_tape(spec, bool(mode))) for mode in (0, 1) for name, spec in cases()]
    require(inputs == [t for _, t in expected], "wrong batch pads")
    groups = []
    for line in (room / "trace.jsonl").read_bytes().splitlines(keepends=True):
        row = json.loads(line)
        if row[:3] == [0, "end", 0]:
            groups.append([])
        require(len(row) == 29 and groups, "bad long observer schema")
        groups[-1].append((line, row))
    require(len(groups) == len(expected), "missing tapes")
    data = {}
    for (key, tape), group in zip(expected, groups):
        rows = [r for _, r in group]
        checkpoints = [(t, tag, seat) for t in range(tape["frames"])
                       for tag in (["end", "loaded"] if t and tape["restore"] else ["end"])
                       for seat in (0, 1)]
        require([tuple(r[:3]) for r in rows if r[1] in ("end", "loaded")] == checkpoints, key)
        data[key] = (b"".join(line for line, _ in group), rows)
    return data


def check(data, cases=cases):
    for name, _ in cases():
        streams = [data[f"{name}-{mode}"][1] for mode in (0, 1)]
        for rows in streams:
            for row in rows:
                for index in (16, 26):
                    if row[index] is None:
                        row[index] = []
        plain, restored = streams
        require(plain == [r for r in restored if r[1] != "loaded"], name+" event divergence")
        require([[r[0], "loaded", *r[2:]] for r in plain if r[0] and r[1] == "end"]
                == [r for r in restored if r[1] == "loaded"], name+" restored state")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("work", type=Path)
    p.add_argument("--match", type=Path, help="launch F4 long observer in a fresh private directory")
    p.add_argument("--extract", action="store_true")
    args = p.parse_args()
    work = args.work.resolve()
    if args.match:
        play(work, args.match.resolve())
    data = read(work)
    check(data)
    for key, (raw, rows) in data.items():
        if args.extract:
            path = work / key
            path.mkdir()
            (path / "trace.jsonl").write_bytes(raw)
            scenario, mode = key.rsplit("-", 1)
            tape = pad_tape(dict(cases())[scenario], bool(int(mode)))
            (path / "input.json").write_bytes(json.dumps(tape).encode())
        print(key, [(r[0], r[1], r[2], r[4], r[10]) for r in rows
                    if r[1] in ("acquire", "paid", "self", "immune")])


if __name__ == "__main__":
    main()
