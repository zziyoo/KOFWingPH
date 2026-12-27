"""Fresh, isolated physical-input 800 trials using the F7 slot observers."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path

from audit_wakeup import read_room, require
from wakeup_probe import private_room, replay, compare


PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
OBSERVER = "f8aa25bd8b41b09c9ab009f1ceed4eaf255b3b365ccdf4e5f71d9fbba7afc7bd"
CONTROL = "580e984c868185261ecdce505bea1117baee21c1cdd8628c3b675902f4f86e00"


def plans(seat):
    other = 1 - seat
    forward, back = (4, 8) if seat else (8, 4)

    def spec(frames=230, end=43, tick=51, extra=(), **params):
        return dict(seat=seat, frames=frames, opponent="mirror", speedtest=True,
                    pads=[[seat, 4, end, forward], [seat, tick, tick, forward | 256], *extra],
                    **params)

    yield "near", spec(300)
    yield "wall", spec(440, 238, 246)
    yield "ko", spec(205, life=1)
    yield "low", spec(life=200)
    yield "air", spec(130, extra=[[other, 43, 50, 1]])
    yield "break", spec(extra=[[other, 52, 52, back | 256]])
    yield "inside", spec(end=31)
    yield "outside", spec(130, end=30)
    for name, edge in (("early", 215), ("pursue", 216)):
        yield name, spec(edge + 170, extra=[
            [seat, 130, edge-1, back], [seat, edge, edge, back | 256]])
    yield "clash", spec(130, extra=[[other, 51, 51, back | 256]])


def check_exe(work, control=False):
    engine = work / "engine"
    manifest = json.loads((engine / "wakeup-observer.json").read_bytes())
    expected = (OBSERVER, CONTROL) if control else (OBSERVER,)
    digest = sha256((engine / "Ikemen_GO.exe").read_bytes()).hexdigest()
    require(manifest["pin"] == PIN and manifest["observerSha256"] == digest and digest in expected,
            "wrong F7 Windows observer")
    return digest


def pair(work, name, spec, source=None, control=False):
    streams = []
    for mode in ((0,) if control else (0, 1)):
        room = work / f"{name}-{spec['seat']}-{mode}"
        if not room.exists() and source:
            private_room(source, room)
        rows = read_room(room, spec, bool(mode))
        if rows is None and source:
            replay(work, dict(spec, room=room.name), bool(mode))
            rows = read_room(room, spec, bool(mode))
        require(rows, f"missing stream in {room.name}")
        streams.append(rows)
        if source:
            actions = [(r[0], r[1], r[2], r[4], r[10]) for r in rows
                       if r[1] in ("acquire", "paid", "self", "immune")]
            print(room.name, actions, flush=True)
    if not control:
        compare(*streams)
    return streams[0]


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("work", type=Path)
    p.add_argument("--match", type=Path, required=True)
    p.add_argument("--only", choices=[name for name, _ in plans(0)], nargs="+")
    p.add_argument("--control", action="store_true", help="plain stream only, either F7 observer")
    p.add_argument("--seat", type=int, choices=(0, 1))
    args = p.parse_args()
    os.environ.setdefault("GOMAXPROCS", "2")
    work = args.work.resolve()
    check_exe(work, args.control)
    for name, _ in plans(0):
        if not args.only or name in args.only:
            for seat in ((args.seat,) if args.seat is not None else (0, 1)):
                pair(work, name, dict(plans(seat))[name], args.match.resolve(), args.control)


if __name__ == "__main__":
    main()
