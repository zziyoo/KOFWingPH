"""Compare independently computed Core frames to both S1 native arms, including same-tick sites."""
from argparse import ArgumentParser
from collections import Counter
import gzip
from hashlib import sha256
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from CloneZeroS0.compare import check, unique_fields
from CloneZeroS0.source import require
from CloneZeroS1.native import CASES, digest


def parse(blob):
    return json.loads(blob, object_pairs_hook=unique_fields)


def windows(buf):
    # Group index in Ikemen's merged command list, remaining inclusive
    # lifetime and the completed step (press or release). A failed '>'
    # can leave a nonzero timer for one tick with no completed step.
    result = [0] * 5
    for group, variant, active, age, done, _ in buf[11]:
        if group not in (59, 60, 61) or not any(done):
            continue
        require(not variant and not active and sum(done) == 1, "ambiguous motion command")
        i = (group - 59) * 2
        result[i] = (18 if group == 61 else 10) - age
        if group != 61:
            result[i + 1] = done.index(True) + 1
    return result


def project(row, name, seat):
    return dict(name=name, seat=seat,
                **{k: row[k] for k in ("t", "f", "mask", "cmd", "pre", "end", "sites")},
                ages={k: v[3:11] for k, v in row["input"].items()},
                windows={k: windows(v) for k, v in row["input"].items()},
                requests=[pt[0] for actor, kind, pt in row["changes"] if actor == 0 and kind == "request"])


def load(out, key, arm, expected):
    blob = gzip.decompress((out / f"{key}-{arm}.gz").read_bytes())
    require(sha256(blob).hexdigest() == expected["jsonlSha256"][arm], f"unverified capture {key}/{arm}")
    frames = blob.splitlines()[150:]
    require(len(frames) == expected["frames"], f"incomplete {key}/{arm}")
    for line in frames:
        row = parse(line)
        yield row


def audit(out, native):
    reference = parse(native.read_bytes())
    core = parse((out / "core.json").read_bytes())
    masks = digest(HERE / "cases.json")
    require(core["casesSha256"].lower() == masks == reference["masksSha256"], "different input scripts")
    require(core["image"].lower() == digest(out / "entry.json"), "different private image")
    data = gzip.decompress((out / "core.gz").read_bytes())
    rows = iter(data.splitlines())
    runs = iter(core["results"])
    counts = Counter()
    projection = sha256()
    for name, inputs in CASES.items():
        for seat in (0, 1):
            key = f"{name}-{seat}"
            n = len(inputs)
            summary = next(runs)
            check([name, seat, n, n + 1, n * (n + 1) // 2],
                  [summary[k] for k in ("name", "seat", "frames", "cuts", "replayed")], key)
            counts["cuts"] += summary["cuts"]
            counts["replayed"] += summary["replayed"]
            refs = [load(out, key, arm, reference["runs"][key]) for arm in (0, 1)]
            for f, plain, restored in zip(range(reference["runs"][key]["frames"]), *refs, strict=True):
                actual = parse(next(rows))
                for arm, sample in enumerate((plain, restored)):
                    check(project(sample, name, seat), actual, f"{key} arm{arm} f{f}")
                counts["opening" if actual["t"] < 0 else "controlled"] += 1
                counts["frames"] += 1
                counts["requests"] += len(actual["requests"])
                for actor, *_ in actual["sites"]:
                    counts["rootSites" if actor == 0 else "helperSites"] += 1
                projection.update((json.dumps(actual, sort_keys=True, separators=(",", ":")) + "\n").encode())
    require(counts["controlled"] == 2 * sum(map(len, CASES.values())), "controlled length")
    require(next(runs, None) is None and next(rows, None) is None, "unexpected extra Core output")
    return {**core, "crossCheck": dict(counts, arms=["ordinary", "restore"],
                                      projectionSha256=projection.hexdigest(),
                                      coreJsonlSha256=sha256(data).hexdigest())}


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("native", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--check", type=Path)
    args = parser.parse_args()
    result = audit(args.out, args.native)
    if args.check:
        check(parse(args.check.read_bytes()), result, "receipt")
    if args.output:
        args.output.write_text(json.dumps(result, indent=2) + "\n", "ascii", newline="\n")
    print(json.dumps(result["crossCheck"]))
