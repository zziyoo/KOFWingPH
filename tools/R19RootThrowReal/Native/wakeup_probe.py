"""Physical NT/ST probes in isolated rooms sharing only static F6 files."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import sys

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19RootThrowContracts/Native"))
from capture import scenario, replay


def plan(seat, edge, kind, advance=0):
    # Longer initial walking pushes both roots toward the wall. Keep the
    # timing of every subsequent input relative to first contact unchanged.
    pads = [p for p in scenario("chase", seat)["pads"] if p[2] < 292]
    pads[0][2] += advance
    for p in pads[1:]:
        p[1] += advance
        p[2] += advance
    forward, back = (4, 8) if seat else (8, 4)
    start = edge if kind == "nt" else edge - 43
    pads.append([seat, 292 + advance, start - 1, forward])
    for i, keys in enumerate((forward | 256,) if kind == "nt" else (2, 2 | back, back, 16)):
        pads.append([seat, start + i, start + i, keys])
    return dict(seat=seat, frames=edge + 90, opponent="mirror", pads=pads)


def summary(rows, seat, edge, kind, advance=0):
    first = 94 + advance
    initial = [r for r in rows if r[1] == "acquire" and r[0] <= first]
    if (len(initial) != 1 or initial[0][0] != first or initial[0][2] != seat or initial[0][4] != 1500
            or initial[0][28][1:] != [1025, 1, 1500]):
        raise ValueError("first physical throw did not match the chase control")
    issuer, victim = initial[0][3], initial[0][28][0]
    move, attr = (800, 129) if kind == "nt" else (1500, 1025)
    commits, rejects, checks, unrelated = [], [], [], []
    for i, r in enumerate(rows):
        t, tag, player, root, state = r[:5]
        if t <= first:
            continue
        if tag == "acquire":
            if r[28][1] not in (129, 1025):
                # 800 can fall through to 215; this is a separate strike.
                unrelated.append([t, state, r[28][1]])
                continue
            if (player != seat or root != issuer or state != move or r[28][:3] != [victim, attr, 1]
                    or not edge <= t <= edge + (2 if kind == "st" else 0)):
                raise ValueError("unexpected second throw")
            commits.append(t)
        if (tag != "mask-check" or player != 1-seat or root != victim
                or r[28][:4] != [issuer, attr, 1, move] or not edge <= t <= edge + (2 if kind == "st" else 0)):
            continue
        overlap = r[28][4]
        following = rows[i+1] if i+1 < len(rows) else None
        denied = bool(following and following[:5] == [t, "immune", player, victim, state]
                      and following[28:] == [[issuer, attr], r[29]] and r[29])
        if denied and overlap is True:
            rejects.append(t)
        checks.append(dict(t=t, state=state, slots=r[29], overlap=overlap, denied=denied))
    if len(commits) > 1 or any(not any(c["t"] == t and c["overlap"] is True and not c["denied"]
                                       for c in checks) for t in commits):
        raise ValueError("unverified rethrow")
    masks = [dict(t=r[0], kind=r[1], state=r[4], slots=r[29]) for r in rows
             if r[1] in ("mask-decrement", "mask-before", "mask-after", "end")
             and len(r) > 29 and r[2] == 1-seat and 370 <= r[0]-advance <= 385]
    miss = "geometry-miss" if checks and all(c["overlap"] is False for c in checks) else "unclassified-miss"
    return dict(seat=seat, edge=edge, kind=kind, advance=advance, requested=plan(seat, edge, kind, advance),
                acquired=commits, immune=rejects, checks=checks, masks=masks, other=unrelated,
                verdict="acquired" if commits else "observed-rejection" if rejects else miss)


def private_room(source, room):
    def static(src, dst):
        rel = Path(src).relative_to(source)
        if rel.parts[0] == "save" or rel.as_posix() in ("data/fight.def", "stages/kfm.def"):
            return shutil.copyfile(src, dst)
        os.link(src, dst)
        return dst

    if any((source / name).exists() for name in ("input.json", "sequence.json", "trace.jsonl")):
        raise ValueError("expected pristine F6 match template")
    shutil.copytree(source, room, copy_function=static)
    config = room / "save/config.ini"
    data, count = re.subn(rb"(?m)^(VSync\s*=\s*)1\b", rb"\g<1>0", config.read_bytes())
    if count != 1:
        raise ValueError("unexpected video config")
    config.write_bytes(data)


def compare(plain, restored):
    # Only Go nil/empty target lists can change during the round trip.
    for stream in (plain, restored):
        for r in stream:
            for column in (16, 26):
                if r[column] is None:
                    r[column] = []
    if any(r[1] == "loaded" for r in plain) or plain != [r for r in restored if r[1] != "loaded"]:
        raise ValueError("native restore diverged")
    ends = [[r[0], "loaded", *r[2:]] for r in plain if r[1] == "end"]
    if not ends or ends != [r for r in restored if r[1] == "loaded"]:
        raise ValueError("native restored state differs or is absent")


def matrix():
    for family, kind, low, high, advance in (
        ("wake", "nt", 369, 387, 0), ("wake", "st", 380, 388, 0),
        ("wake", "st", 370, 376, 24), ("dash", "st", 370, 376, 0),
        ("near", "st", 370, 376, 60), ("walk", "st", 370, 388, 0),
    ):
        for relative in range(low, high + 1):
            edge = relative + advance
            for seat in (0, 1):
                label = edge if family == "wake" else relative
                name = f"{family}-{kind}-{label}-{seat}"
                spec = plan(seat, edge, kind, advance)
                if family == "dash":
                    spec["pads"][-5][1] = 295
                    spec["pads"].append([seat, 292, 292, 4 if seat else 8])
                if family != "wake":
                    spec["frames"] = edge + 285
                yield name, seat, edge, kind, advance, spec


def run(work, source, case, fast):
    name, seat, edge, kind, advance, spec = case
    captures = []
    for mode in (0, 1):
        room = f"{name}-{mode}"
        private_room(source, work / room)
        rows = replay(work, dict(spec, room=room, speedtest=fast), bool(mode))
        captures.append(rows)
    compare(*captures)
    result = summary(captures[0], seat, edge, kind, advance)
    result.update(room=name, requested=spec)
    print(name, result["verdict"], result["immune"], result["acquired"], flush=True)
    return result


def main():
    from build_wakeup import PIN
    p = argparse.ArgumentParser()
    p.add_argument("work", type=Path, help="fresh directory containing engine/ and its manifest")
    p.add_argument("--match", type=Path, help="pristine F6 room on the same volume")
    p.add_argument("--slot-observer", action="store_true", required=True)
    p.add_argument("--extended", action="store_true", help="include spacing, dash and long recovery controls")
    p.add_argument("--speedtest", action="store_true", help="use Ikemen's built-in fast pacing")
    args = p.parse_args()
    work = args.work.resolve()
    source = (args.match or work / "match").resolve()
    exe = work / "engine/Ikemen_GO.exe"
    manifest = json.loads((exe.parent / "wakeup-observer.json").read_bytes())
    if manifest["pin"] != PIN or hashlib.sha256(exe.read_bytes()).hexdigest() != manifest["observerSha256"]:
        raise ValueError("requires exact pinned slot observer")
    results = [run(work, source, case, args.speedtest) for case in matrix()
               if args.extended or (case[0].startswith("wake-") and case[4] == 0)]
    with (work / "wakeup-receipt.json").open("x", encoding="utf-8") as receipt:
        receipt.write(json.dumps(results, indent=2) + "\n")


if __name__ == "__main__":
    main()
