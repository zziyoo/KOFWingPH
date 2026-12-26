"""Rerun unmodified F2 inputs and a low-life sweep using isolated match rooms."""
from concurrent.futures import ThreadPoolExecutor
import json
from pathlib import Path
import shutil
import sys

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19RootThrow"))
from cases import FRAMES, capture, scenario
from native import replay

HP = (9, 10, 110, 111, 115, 116, 221, 222, 333, 444, 555, 666, 777, 888, 999, 1000)


def sweep(work, hp):
    dest = work / f"life-{hp}.json"
    if dest.exists():
        return
    spec = dict(scenario("hit", 0), life=hp, frames=201)
    room = f"probe-{hp}"
    if not (work / room).exists():
        shutil.copytree(work / "match", work / room)
    rows = replay(work, dict(spec, room=room))
    dest.write_bytes(json.dumps(dict(scenario=spec, rows=rows), separators=(",", ":")).encode())
    print("life", hp, [r[-1] for r in rows if r[1] == "paid"], flush=True)


if __name__ == "__main__":
    work = Path(sys.argv[1]).resolve()
    with ThreadPoolExecutor(2) as pool:
        tasks = [pool.submit(capture, work, n, seat) for n in FRAMES for seat in (0, 1)]
        tasks.extend(pool.submit(sweep, work, hp) for hp in HP)
        for task in tasks:
            task.result()
