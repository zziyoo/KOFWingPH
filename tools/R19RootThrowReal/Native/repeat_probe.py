"""Physical repeat throws with the final F7 slot observer, one process per tape."""
import argparse
import json
import os
from pathlib import Path
import subprocess

from audit_wakeup import pad_tape, read_room, require
from probe800 import check_exe, pair, plans
from wakeup_probe import private_room


def trials(seat):
    f, b = (4, 8) if seat else (8, 4)
    base = dict(plans(seat))
    pads = base["pursue"]["pads"]
    # In the two-round no-input calibration, roundstate returned to 2 at 709.
    yield "rematch", dict(base["pursue"], life=187, frames=1095,
                          pads=pads+[[i, u+709, v+709, key] for i, u, v, key in pads])
    for name, life in (("exact", 187), ("low", 200), ("spare", 188)):
        yield name, dict(base["pursue"], life=life, frames=354 if name == "exact" else 386)
    for name in ("early", "pursue"):
        yield name, base[name]
    for name, edge, last in (("late", 217, 217), ("hold", 216, 225), ("triple", 216, 216)):
        pads = base["pursue"]["pads"][:2] + [[seat, 130, edge-1, b], [seat, edge, last, b | 256]]
        if name == "triple":
            pads += [[seat, 295, 380, f], [seat, 381, 381, f | 256]]
            yield "lowko", dict(base["pursue"], pads=pads, frames=519, life=200)
        yield name, dict(base["pursue"], pads=pads, frames=551 if name == "triple" else edge + 170)
    pads = base["early"]["pads"][:-1]+[[seat, 215, 225, b | 256]]
    yield "earlyhold", dict(base["early"], pads=pads)
    pads = base["pursue"]["pads"] + [[seat, t, t, b | 256] for t in (218, 220, 266, 268)]
    yield "repress", dict(base["pursue"], pads=pads)


def second_round(work, spec, source):
    # The F4 launcher always requests one round. Only extend that match limit.
    for mode in (0, 1):
        room = work / f"rematch-{spec['seat']}-{mode}"
        if room.exists() and read_room(room, spec, bool(mode)):
            continue
        if not room.exists():
            private_room(source, room)
        (room / "input.json").write_bytes(json.dumps(pad_tape(spec, bool(mode))).encode())
        fighter = (room / "definition").read_text()
        with (room / "match.log").open("wb") as log:
            subprocess.run([work / "engine/Ikemen_GO.exe", "-p1", fighter, "-p2", fighter, "-s",
                            "stages/kfm.def", "-time", "99", "-rounds", "2", "-windowed", "-nojoy",
                            "-nosound", "-speedtest", f"-p{2-spec['seat']}.life", str(spec["life"])],
                           cwd=room, stdout=log, stderr=log, timeout=1800, check=True)
        require(read_room(room, spec, bool(mode)), "incomplete two-round match")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("--match", required=True, type=Path)
    parser.add_argument("--only", nargs="+", choices=[name for name, _ in trials(0)])
    args = parser.parse_args()
    os.environ.setdefault("GOMAXPROCS", "2")
    work = args.work.resolve()
    check_exe(work)
    for name, _ in trials(0):
        if args.only and name not in args.only:
            continue
        for seat in (0, 1):
            spec = dict(trials(seat))[name]
            if name == "rematch":
                second_round(work, spec, args.match.resolve())
            pair(work, name, spec, args.match.resolve())


if __name__ == "__main__":
    main()
