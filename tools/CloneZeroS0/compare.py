"""Compare Core JSONL against independent Ikemen traces through first pre-action Ctrl."""
from argparse import ArgumentParser
import gzip
from hashlib import sha256
import json
from pathlib import Path

if __package__:
    from .source import SLOTS, require
else:
    from source import SLOTS, require


MODES = ("restart", "round", "clock", "special", "start", "foreign")
STATE_FILES = {digest: k for k, (_, digest) in SLOTS.items() if k not in ("CNS", "ANIM")}
ROOT_FIELDS = "state time ctrl facing air elem age animTime owner animPN draw prev pending".split()


def snapshot(row):
    helpers = []
    for helper_id, instance, point, _, _ in row[10]:
        helpers.append([helper_id, instance, *point[:2], *point[3:8]])
    return dict(Round=row[3], Phase=row[4], Intro=row[5], Root=row[6], Seed=row[7],
                Integers=row[8], Floats=row[9], Helpers=helpers, AssertIntro=row[15])


def opening(path, mode, seat):
    """Slice by observed resets and Ctrl. Keep frame boundaries, site order and repetitions."""
    groups = {}
    slots = {}
    group = current = None
    player = done = False
    with gzip.open(path, "rb") as stream:
        for line in stream:
            row = json.loads(line)
            kind = row[0]
            if kind == "load" and row[1] == "state" and row[3] in STATE_FILES:
                require(row[2] not in slots, f"{path.name} duplicate source")
                slots[row[2]] = STATE_FILES[row[3]]
            elif kind == "player":
                require(not player and row[1] == seat, f"{path.name} wrong player")
                player = True
            elif kind == "reset":
                require(group is None or done, f"{path.name} reset before Ctrl")
                epoch = row[1]
                require(epoch == len(groups) + 1, f"{path.name} unexpected reset")
                group = groups[mode, seat, epoch] = []
                done = False
            elif kind in ("pre", "event", "end") and not done:
                require(group is not None and row[1:3] == [epoch, len(group)],
                        f"{path.name} discontinuous {kind} at {row[1:3]}")
                if kind == "pre":
                    require(current is None, f"{path.name} repeated pre")
                    current = dict(Mode=mode, Seat=seat, Epoch=epoch, Frame=row[2],
                                   Pre=snapshot(row), Sites=[])
                elif kind == "event":
                    if row[3] == 0 and "@" in row[4]:
                        require(current is not None, f"{path.name} site outside frame")
                        name, site = row[4].rsplit("@", 1)
                        slot = slots.get(Path(name).name)
                        require(slot is not None, f"{path.name} unbound source site")
                        current["Sites"].append(dict(Site=slot + "@" + site.partition(":")[0], Root=row[5]))
                else:
                    require(current is not None, f"{path.name} missing pre")
                    current["End"] = snapshot(row)
                    group.append(current)
                    done = current["Pre"]["Root"][2]
                    current = None
    require(player and set(slots.values()) == set(STATE_FILES.values()), f"{path.name} incomplete loads")
    require(done and len(groups) == (2 if mode in ("restart", "round") else 1),
            f"{path.name} incomplete opening")
    return groups


def expected(out, restore=0):
    result = {}
    for mode in MODES:
        for seat in (0, 1):
            result.update(opening(out / f"{mode}-{seat}-{restore}.gz", mode, seat))
    return result


def check(a, b, path):
    # Avoid Python's False == 0 and True == 1. An absent variable differs from a zero write.
    if type(a) is type(b):
        if isinstance(a, dict):
            require(a.keys() == b.keys(), f"{path} differing keys {sorted(a.keys() ^ b.keys())}")
            for key in a:
                check(a[key], b[key], f"{path}.{key}")
            return
        if isinstance(a, list):
            for i, (x, y) in enumerate(zip(a, b)):
                field = ROOT_FIELDS[i] if path.endswith(".Root") else i
                check(x, y, f"{path}[{field}]")
            require(len(a) == len(b), f"{path} length Ikemen={len(a)} Core={len(b)}")
            return
        if a == b:
            return
    raise ValueError(f"{path} Ikemen={a!r} Core={b!r}")


def compare(native, rows):
    counts = dict.fromkeys(native, 0)
    for i, row in enumerate(rows, 1):
        key = row["Mode"], row["Seat"], row["Epoch"]
        require(key in counts, f"Core line {i} unexpected group {key}")
        frame = counts[key]
        require(frame < len(native[key]), f"Core line {i} extra frame {key}")
        check(native[key][frame], row, f"{key} f{frame}")
        counts[key] += 1
    digest = sha256()
    sites = 0
    for key, frames in native.items():
        require(counts[key] == len(frames), f"{key} missing Core f{counts[key]}")
        for frame in frames:
            sites += len(frame["Sites"])
            digest.update((json.dumps(frame, sort_keys=True, separators=(",", ":")) + "\n").encode())
    return dict(openings=len(counts), frames=sum(counts.values()), rootSites=sites,
                matchedProjectionSha256=digest.hexdigest())


def unique_fields(pairs):
    obj = dict(pairs)
    require(len(obj) == len(pairs), "duplicate Core JSON field")
    return obj


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("core", type=Path)
    parser.add_argument("--restore", type=int, choices=(0, 1), default=0)
    args = parser.parse_args()
    try:
        data = args.core.read_bytes()
        rows = (json.loads(line, object_pairs_hook=unique_fields) for line in data.splitlines())
        summary = compare(expected(args.out, args.restore), rows)
        print(json.dumps(dict(summary, restore=args.restore, coreSha256=sha256(data).hexdigest())))
    except (ValueError, KeyError, IndexError, TypeError, OSError, EOFError) as exc:
        parser.error(str(exc))
