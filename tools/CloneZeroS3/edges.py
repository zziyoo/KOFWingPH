"""Additional mirrored probes. Created exclusively from world-space input changes."""
from contextlib import closing
from dataclasses import dataclass
from hashlib import sha256
import gzip
import json
from pathlib import Path
from argparse import ArgumentParser

from scenarios import command, mirrored, require, space, trace


@dataclass(frozen=True)
class Probe:
    name: str
    walk: int
    first: dict
    second: dict
    frames: int
    action: int
    check: str = ""
    cuts: tuple = (0, 1, 4)

    def keys(self, side):
        for _ in range(abs(self.walk)):
            yield mirrored((8 if self.walk > 0 else 4, 0), side)
        for t in range(self.frames):
            yield mirrored((self.first.get(t, 0), self.second.get(t, 0)), side)


def probes():
    # Each adjacent pair straddles a distinct body-distance cutoff.
    for name, key, walk, far in (("jab", 128, 20, 200), ("heavy", 256, 23, 210),
                                 ("kick", 16, 21, 220), ("roundhouse", 32, 20, 230)):
        for plus in (0, 1):
            yield Probe(f"{name}-{walk+plus}", walk+plus, {1: key}, {}, 100, far+5*plus)
    yield Probe("reach", 0, {1: 128}, {}, 36, 200, "hit", (3, 4, 5))
    yield Probe("miss", -1, {1: 128}, {}, 36, 200, "miss", (3, 4, 5))
    yield Probe("priority", 27, {1: 256}, {4: 128}, 96, 215, "priority", (6, 7, 8, 50, 51))
    yield Probe("upper-lower", 27, {1: 130}, dict.fromkeys(range(40), 8), 82, 400, "hit")
    yield Probe("lower-lower", 27, {1: 130}, dict.fromkeys(range(40), 10), 82, 400, "block")
    yield Probe("guard-release", 27, {1: 256}, dict.fromkeys(range(7), 8), 100, 215, "block", (6, 7, 8))
    yield Probe("guard-late", 27, {1: 256}, dict.fromkeys(range(7, 45), 8), 100, 215, "block", (6, 7, 8))
    yield Probe("pause-last", 27, {1: 256, 50: 136}, {}, 129, 215, "cancel", (7, 49, 50, 51))
    yield Probe("ff-edge", 0, {1: 8, 11: 8}, {}, 52, 100, "", (1, 10, 11))
    yield Probe("ff-miss", 0, {1: 8, 12: 8}, {}, 52, 20, "no-run", (1, 11, 12))
    yield Probe("backstep", 0, {1: 4, 4: 4}, {}, 48, 105, "", (1, 4, 7))
    yield Probe("start", 0, {1: 1024}, {}, 48, 195)
    yield Probe("opposed", 0, {1: 15, 2: 3, 3: 12}, {}, 16, 0, "neutral")
    yield Probe("push", 0, dict.fromkeys(range(64), 8), {}, 88, 20, "push", (28, 29, 30, 63))


def validate_probe(probe, side, rows):
    active = rows[abs(probe.walk):]
    a = [row["End"]["Roots"][side] for row in active]
    b = [row["End"]["Roots"][1-side] for row in active]
    require(probe.action in [x["State"] for x in a], (probe.name, "missing move", probe.action))
    check = probe.check
    if check in ("hit", "priority"):
        require(b[-1]["Life"] < 1500 and a[-1]["Life"] == 1500, (probe.name, "hit"))
    if check == "priority":
        require(a[7]["Contact"] == 1 and b[7]["PendingDamage"] > 0 and a[7]["PendingDamage"] == 0,
                "priority collision")
    if check == "block":
        require(b[-1]["Life"] == 1500 and any(x["MoveGuarded"] for x in a), "guard")
    if check == "miss":
        require(all(x["Contact"] == 0 and x["Power"] == 0 for x in a), "out of range")
    if check == "cancel":
        require(a[50]["State"] == 215 and a[51]["State"] == 265, "buffer exit")
    if check == "no-run":
        require(not any(x["State"] == 100 for x in a), "expired tap")
    if check == "neutral":
        require(all(x["State"] == 0 for x in a), "opposed directions")
    if check == "push":
        require(abs(b[63]["X"]) > 60 and abs(b[63]["X"] - a[63]["X"]) == 30, "player push")


def capture(s2, folder):
    from duel import Duel
    space(folder.parent)
    folder.mkdir(exist_ok=False)
    with Duel(s2, True) as native:
        for _ in range(130):
            native.call("step 0 0")
        native.call("save 0")
        for probe in probes():
            space(folder)
            for side in (0, 1):
                native.call("load 0")
                with gzip.open(trace(folder, probe.name, side), "xb", compresslevel=2) as file:
                    for pair in probe.keys(side):
                        file.write(native.call(command(pair)) + b"\n")
            print(probe.name, flush=True)


def verify(out):
    from verify import Core, opening, step, save, restore
    from optics import recording
    receipt = {}
    with Core(out) as core:
        initial, _ = opening(core, out, sha256())
        for probe in probes():
            space(out)
            results = []
            for side in (0, 1):
                restore(core, 0, initial)
                source, digest = sha256(), sha256()
                keys, hashes, cuts, rows = list(probe.keys(side)), [], [], []
                with closing(recording(out, probe.name, side, "edges")) as stream:
                    for i, (pair, line) in enumerate(zip(keys, stream, strict=True)):
                        source.update(line[0])
                        row, fingerprint = step(core, pair, line, digest, f"{probe.name} P{side+1} f{i}")
                        rows.append(row)
                        hashes.append(fingerprint)
                        if i - abs(probe.walk) in probe.cuts:
                            cuts.append((i, save(core, 1 + len(cuts), row)))
                validate_probe(probe, side, rows)
                require(len(cuts) == len(probe.cuts), "cut coverage")
                terminal = core.call("status")
                suffix = 0
                for slot, (cut, blob) in enumerate(cuts, 1):
                    restore(core, slot, blob)
                    for j in range(cut + 1, len(keys)):
                        raw = core.call(command(keys[j]))
                        require(sha256(raw).digest() == hashes[j], (probe.name, side, cut, j))
                        suffix += 1
                    require(core.call("status") == terminal, "hidden state drift")
                results.append(dict(frames=len(keys), cuts=len(cuts), suffix=suffix,
                                    source=source.hexdigest(), projection=digest.hexdigest()))
            receipt[probe.name] = results
            print(probe.name, "verified", flush=True)
    return receipt


if __name__ == "__main__":
    p = ArgumentParser(description=__doc__)
    p.add_argument("out", type=Path)
    p.add_argument("--capture", type=Path, metavar="S2")
    args = p.parse_args()
    out = args.out.resolve()
    if args.capture:
        capture(args.capture.resolve(), out / "edges")
    else:
        data = verify(out)
        (out / "edges.json").write_text(json.dumps(data, indent=2) + "\n", "ascii", newline="\n")
