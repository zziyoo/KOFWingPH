"""Exercise dataset-index with four explicitly named, pinned synthetic NKMR files."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "Credit"))
from test_cli import check, snapshot

SPLITS = ["train", "validation", "test"]


def run(dll, sources, work):
    docs = HERE.parents[2] / "docs/ai-recording-evaluation"
    contact = json.loads((docs / "contact.json").read_bytes())["fixtures"]
    pins = [contact[k] for k in ("first", "swapped", "mirror")] + [json.loads((docs / "legacy.json").read_bytes())]
    expected = {p["file"]: p for p in pins}
    template = json.loads((HERE / "example-dataset.json").read_bytes())
    rows = template["files"]
    check(template["version"] == 1 and len(rows) == 4, "manifest template")
    for i, (source, pin) in enumerate(zip(sources, pins, strict=True)):
        data = source.read_bytes()
        check(sha256(data).hexdigest().upper() == pin["file"], "unexpected synthetic source")
        name = ("first", "swapped", "mirror", "legacy")[i] + ".nkmr"
        check(rows[i]["file"] == name, "unexpected template name")
        (work / name).write_bytes(data)

    manifest = work / "manifest.json"
    rejected = 0

    def invoke(case, files, code=0, digest=None, **options):
        nonlocal rejected
        text = files if isinstance(files, str) else json.dumps({"version": 1, "files": files, **options})
        manifest.write_text(text, encoding="utf8")
        before = snapshot(work)  # Only the fresh temporary directory.
        args = ["dotnet", dll, "dataset-index", manifest]
        if digest is not None:
            args.append(digest)
        result = subprocess.run(args, cwd=work, stdin=subprocess.DEVNULL, capture_output=True, timeout=180)
        check(before == snapshot(work), case + " changed files")
        output = result.stdout + result.stderr
        check(all(token not in output for token in (work.name.encode(), b".nkmr", b"manifest.json")), case + " path")
        check(result.returncode == code and (not code or not result.stdout), (case, code, result.returncode))
        rejected += int(code != 0)
        return result.stdout

    def verify(raw, legacy_split, seed=None):
        doc = json.loads(raw)
        parts = doc["partitions"]
        check(doc["version"] == 1 and [p["split"] for p in parts] == SPLITS, "partition order")
        canonical = json.dumps(dict(doc, indexSha256=""), separators=(",", ":")).encode("ascii")
        check(doc["indexSha256"] == sha256(canonical).hexdigest().upper() and doc["seed"] == seed, "index digest")
        check(doc["actorIdentity"] == "unknown" and doc["playerActionLabels"] == doc["confirmationHistory"]
              == "unavailable", "unverified metadata")
        seen = {}
        for part in parts:
            offset = 0
            matches = part["matches"]
            ids = [m["fileSha256"] for m in matches]
            check(ids == sorted(ids), "file order")
            for key, m in zip(ids, matches):
                pin = expected[key]
                check(key not in seen and m["firstSample"] == offset, "duplicate or gap")
                check(m["setupSha256"] == pin["setup"] and m["damageSeed"] == 1337, "source binding")
                check(m["evidenceSha256"] == pin["evidence"] and m["evaluationSha256"] == pin["evaluation"],
                      "original evaluation")
                check(m["frames"] == pin["frames"] and len(m["rounds"]) == 2, "frame count")
                for i, r in enumerate(m["rounds"], 1):
                    check((r["round"], r["firstFrame"], r["frames"]) == (i, 11, pin["frames"] // 2)
                          and 0 <= r["maskedFrames"] <= r["frames"], "round boundary")
                seen[key] = (part["split"], m["groupSha256"])
                offset += m["frames"] * 2
            check(part["samples"] == offset and part["groups"] == len({m["groupSha256"] for m in matches}),
                  "partition totals")
        check(seen.keys() == expected.keys(), "coverage")
        # These four pins have a known grouping independent of the CLI report.
        for split, group in ([("train", pins)] if legacy_split == "train" else
                             [("train", pins[:3]), (legacy_split, pins[3:])]):
            members = sorted(p["file"] for p in group)
            key = sha256(("NKMR/group/v1\n" + "\n".join(members)).encode("ascii")).hexdigest().upper()
            if seed is not None:
                bucket = sha256(seed.to_bytes(4, "big") + bytes.fromhex(key)).digest()[:4]
                check(int.from_bytes(bucket, "big") % 10 == (5 if split == "train" else 8), "seed bucket")
            check(all(seen[m] == (split, key) for m in members), "assignment or group digest")
        return doc["indexSha256"]

    first, swapped, mirror, legacy = rows
    manual = invoke("explicit", rows)
    digest = verify(manual, "test")
    (work / "copy.nkmr").write_bytes((work / first["file"]).read_bytes())
    alias = dict(first, file="copy.nkmr")
    check(invoke("dedup", [alias, *reversed(rows)], digest=digest) == manual, "dedup changed output")
    seeded = [{k: v for k, v in row.items() if k != "split"} for row in rows]
    seed = 0xABCDEF12  # v1 buckets 5 (contact) and 8 (legacy).
    auto = invoke("seeded", seeded, seed=seed)
    auto_digest = verify(auto, "validation", seed)
    check(invoke("seed order", seeded[::-1], seed=seed, digest=auto_digest) == auto, "seed order")
    linked = dict(legacy, split="train", groupWith=swapped["sha256"])
    check(verify(invoke("link", [*rows[:3], linked]), "train") != digest, "changed assignment")

    bad = "0" * 64
    invoke("wrong index", rows, 2, digest=bad)
    invoke("mixed", rows, 2, seed=seed)
    invoke("overflow", seeded, 2, seed=2**32)
    invoke("version", [legacy], 2, version=2)
    invoke("unknown", rows, 2, extra=True)
    invoke("duplicate key", '{"version":1,"version":1,"files":' + json.dumps([legacy]) + '}', 2)
    for name, change in (("setup", dict(setupSha256=bad)), ("file", dict(sha256=bad)),
                         ("unknown row", dict(extra=1)), ("split", dict(split="dev")),
                         ("nested", dict(file="other/selected-3.nkmr")),
                         ("dangling", dict(groupWith=bad))):
        invoke(name, [dict(legacy, **change)], 2)
    for row in (alias, swapped, mirror):
        invoke("split overlap", [first, dict(row, split="validation")], 2)
    invoke("linked overlap", [first, dict(legacy, groupWith=first["sha256"])], 2)
    invoke("unpaired surrogate value", r'{"version":1,"files":[{"file":"\ud800.nkmr"}]}', 2)
    invoke("unpaired surrogate key", r'{"version":1,"files":[{"\udead":"unknown"}]}', 2)
    invoke("same name conflict", [first, dict(first, split="test")], 2)
    invoke("missing", [dict(legacy, file="missing.nkmr")], 3)
    # Recompute both outer hashes so only the final simulation witness is wrong.
    body = bytearray((work / legacy["file"]).read_bytes()[:-32])
    truncated = body[:-1]
    (work / "short.nkmr").write_bytes(truncated)
    invoke("truncated", [dict(legacy, file="short.nkmr", sha256=sha256(truncated).hexdigest().upper())], 2)
    body[-1] ^= 1
    invalid = body + sha256(body).digest()
    (work / "altered.nkmr").write_bytes(invalid)
    invoke("resealed", [first, dict(legacy, file="altered.nkmr", sha256=sha256(invalid).hexdigest().upper())], 2)
    return dict(version=1, matches=len(pins), groups=2, seed=seed, samples=sum(p["frames"] for p in pins) * 2, rejected=rejected,
                indexSha256=digest, seededIndexSha256=auto_digest)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dll", type=Path)
    parser.add_argument("files", nargs="+", type=Path, metavar="NKMR", help="FIRST SWAPPED MIRROR [LEGACY]")
    parser.add_argument("--from-old", nargs=2, type=Path, metavar=("GODOT", "OLD_PROJECT"),
                        help="Generate the fourth fixture in a new temporary profile with b988f8d")
    args = parser.parse_args()
    if len(args.files) != (3 if args.from_old else 4) or not __debug__:
        parser.error("Supply three public fixtures and either LEGACY or --from-old. Keep assertions enabled.")
    dll = args.dll.resolve(strict=True)
    with TemporaryDirectory(prefix="dataset-test-") as tmp:
        work = Path(tmp).resolve()
        if args.from_old:
            import check_legacy
            with TemporaryDirectory(prefix="legacy-dataset-") as fresh:
                profile = Path(fresh).resolve()
                check_legacy.run(*(p.resolve(strict=True) for p in args.from_old), dll, profile)
                home = "APPDATA/Godot" if sys.platform == "win32" else "XDG_DATA_HOME/godot"
                legacy, = (profile / home / "app_userdata/NewKOF/match_replays").glob("*.nkmr")
                result = run(dll, [*args.files, legacy], work)
        else:
            result = run(dll, args.files, work)
        print(json.dumps(result, indent=2))
