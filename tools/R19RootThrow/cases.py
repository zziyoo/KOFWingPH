"""Capture each uninterrupted match and a separate save/load-after-every-tick run."""
from concurrent.futures import ThreadPoolExecutor
import json
from pathlib import Path
import shutil
import sys
from native import replay

FRAMES = dict(hit=385, immune=163, guard=315, whiff=145, nt=155, ko=320, repeat=770, cross=385,
              block=103, poison=385, lethal=315, shift=315)


def scenario(name, a):
    f, b = (4, 8) if a else (8, 4)
    pads = [] if name == "whiff" else [[a, 4, 43, f]]

    def cast(seat, at, back):
        for i, key in enumerate([2, 2 | back, back, 16]):
            pads.append([seat, at+i, at+i, key])

    if name == "block":
        pads += [[a, 51, 51, 128], [1-a, 51, 75, f]]
    elif name == "nt":
        pads.append([a, 51, 51, f | 256])
    else:
        cast(a, 52 if name == "shift" else 51, b)
    if name == "guard":
        pads.append([1-a, 91, 102, f])
    if name == "immune":
        cast(1-a, 71, f)
    if name == "repeat":
        pads.append([a, 376, 465, f])
        cast(a, 473, b)
    return dict(pads=pads, seat=a, opponent="kfm" if name in ("cross", "poison") else "mirror",
                frames=FRAMES[name], low=name == "ko", **({"life": 1} if name == "lethal" else {}))


def capture(work, name, a):
    key = name + str(a)
    room = "run-" + key
    if not (work / room).exists():
        shutil.copytree(work / "match", work / room,
                        ignore=shutil.ignore_patterns("*.log", "*.jsonl", "input.json", "stats.json", "replays", "logs"))
        if name == "poison":
            # Only the disposable opponent has the shadow definitions. Never alter CZ.
            with (work / room / "chars/kfm/kfm.cns").open("ab") as stream:
                for number in (1502, 1406):
                    stream.write((f"\n[Statedef {number}]\ntype=S\nmovetype=H\nphysics=N\n"
                                  f"[State {number}, trap]\ntype=SelfState\ntrigger1=1\nvalue=0\nctrl=1\n").encode())
    for restored in (False, True):
        dest = work / f"{key}-{int(restored)}.json"
        if dest.exists():
            continue
        spec = scenario(name, a)
        rows = replay(work, dict(spec, room=room), restored)
        dest.write_text(json.dumps(dict(scenario=spec, rows=rows), separators=(",", ":")))
        print(key, restored, [(r[0], r[1], r[2], r[4], r[10]) for r in rows
                             if r[1] in ("acquire", "paid", "self", "active", "send", "immune")][:14], flush=True)


if __name__ == "__main__":
    base = Path(sys.argv[1]).resolve()
    with ThreadPoolExecutor(2) as pool:
        tasks = [pool.submit(capture, base, n, seat) for n in sys.argv[2:] or FRAMES for seat in (0, 1)]
        for t in tasks:
            t.result()
