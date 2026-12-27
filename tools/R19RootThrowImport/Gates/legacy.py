"""Verify preserved F3/F4 input logs and produce a path-free F5 comparison."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys

BASE = "80c3fa843285ab4f9c6552115d23309b18775e8e"
F4 = Path("docs/r19-root-throw-contracts")
F3 = Path("docs/r19-root-throw-live")
F4_RUNNER = "tools/R19RootThrowContracts/Replay"
F3_RUNNER = "tools/R19RootThrowLive/Replay"
NATIVE = "tools/R19RootThrowContracts/Native/verify_contracts.py"


def require(value, message):
    if not value:
        raise ValueError(message)


def fingerprint(obj):
    return hashlib.sha256(json.dumps(obj, sort_keys=True).encode()).hexdigest()


def read(path):
    return json.loads(path.read_bytes())


def inputs(tree, old):
    published = read(tree / F4 / "sessions.json")
    log = old / "final38"
    require(read(log / "sessions.json") == published, "F4 archive identity")
    cases = {r["name"]: r for r in published["sessions"]}
    require(set(cases) == {p.stem for p in log.glob("*.jsonl")} and len(cases) == 38, "F4 log inventory")
    evidence = read(tree / F4 / "native/receipt.json")
    require(evidence["frames"] == evidence["restoredFrames"] == 24114, "native coverage")
    require(set(cases) == set(evidence["cases"]), "native/F4 inventory mismatch")
    for name, row in cases.items():
        source = evidence["cases"][name]
        require(source["inputs"]["frames"] == row["ticks"] + row["nativeAfterKo"], name)
        require(source["acquire"] == row["hits"] and source["paid"] == row["damage"], name)
        require(len(row["hits"]) == len(row["releases"]), name)
    require(sum(r["ticks"] for r in cases.values()) == published["count"] == 24068, "F4 ticks")
    require(sum(r["body"] for r in cases.values()) == published["compared"] == 15734, "F4 body coverage")
    historic = (tree / F3 / "live.jsonl").read_bytes().splitlines()
    f3 = Counter(json.loads(row)[0] for row in historic)
    require(len(f3) == 14 and sum(f3.values()) == 5584, "F3 coverage")
    require(set(f3) == {p.stem for p in (old / "final-checkpoints").glob("*.jsonl")}, "F3 log inventory")
    return evidence, published, cases, f3


def replay(tree, old):
    inputs(tree, old)
    directory = old / tree.name
    directory.mkdir(parents=True, exist_ok=True)
    for name, cmd in (
        ("native", [sys.executable, NATIVE, "--published"]),
        ("f4", ["dotnet", "run", "--project", F4_RUNNER, "-c", "Release", "--",
                "verify", str(tree), str(old / "final38")]),
        ("f3", ["dotnet", "run", "--project", F3_RUNNER, "-c", "Release", "--",
                "verify", str(tree), str(old / "final-checkpoints")]),
        ("legacy", ["dotnet", "run", "--project", F4_RUNNER, "-c", "Release", "--no-build", "--",
                    "legacy", str(tree), str(old / "final-checkpoints")]),
    ):
        path = directory / (name + ".log")
        with path.open("w", encoding="utf-8") as stream:
            subprocess.run(cmd, cwd=tree, stdout=stream, stderr=subprocess.STDOUT, check=True)
        print(path.read_text(encoding="utf-8").splitlines()[-1], flush=True)


def check_logs(folder, cases, f3):
    def lines(test, last):
        rows = (folder / (test + ".log")).read_text(encoding="utf-8-sig").splitlines()
        require(rows[-1] == last, test + " incomplete")
        return rows[:-1]

    lines("native", "verified 38 trials, 24114 plain and restored ticks")
    emitted = lines("f4", "verify 38 matches 24068 ticks")
    expected = [f"{key} {r['ticks']} ticks, {r['body']} in execution, {r['hash']}" for key, r in cases.items()]
    require(emitted[-len(expected):] == expected, "F4 runtime digests")
    for test, marker in (("f3", "verify 14 sessions 5584 ticks"), ("legacy", "legacy projection 14 matches 5584 ticks")):
        emitted = lines(test, marker)
        require(emitted[-len(f3):] == [f"{key} {ticks}" for key, ticks in f3.items()], test + " timing")


def profile_digest(tree):
    paths = subprocess.check_output(
        ["git", "ls-files", "--others", "--ignored", "--exclude-standard", "--", "data"],
        cwd=tree, text=True).splitlines()
    require(len(paths) == 24 and all(re.fullmatch(r"data/(?:characters|imported-characters)/terry98-[^/]+/[^/]+\.json", p)
                                      for p in paths), "Terry inventory")
    result = fingerprint({p: hashlib.sha256((tree / p).read_bytes()).hexdigest() for p in paths})
    require(result == read(tree / F4 / "local-profiles.json")["profileSetSha256"], "Terry fixture mismatch")
    return result


def compare(tree, old, base):
    require(subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=base, text=True).strip() == BASE, "baseline")
    subprocess.run(["git", "merge-base", "--is-ancestor", BASE, "HEAD"], cwd=tree, check=True)
    paths = [str(F3), str(F4), F4_RUNNER, F3_RUNNER, NATIVE, "docs/r19-root-throw-1500"]
    for root in (base, tree):
        subprocess.run(["git", "diff", "--quiet", BASE, "--", *paths], cwd=root, check=True)
    profiles = profile_digest(base)
    require(profiles == profile_digest(tree), "profile identity")
    native, published, cases, f3 = inputs(tree, old)
    for root in (base, tree):
        check_logs(old / root.name, cases, f3)
    archive = {p.relative_to(old).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
               for folder in ("final38", "final-checkpoints") for p in (old / folder).glob("*.jsonl")}
    body = {
        "baseline": BASE,
        "sameGeneratedTerryProfiles": 24,
        "profileSetSha256": profiles,
        "oldLogs": {"count": len(archive), "sha256OfNamedDigests": fingerprint(archive)},
        "native": {"publishedOnly": True, "engine": native["engine"], "matches": len(cases),
                   "plainTicks": native["frames"], "restoredProjectionTicks": native["restoredFrames"],
                   "receiptSha256": fingerprint(native)},
        "f4": {"matches": len(cases), "ticks": published["count"], "inExecution": published["compared"],
               "postKoNativeOnly": sum(r["nativeAfterKo"] for r in cases.values()),
               "acquisitions": sum(len(r["hits"]) for r in cases.values()),
               "payments": sum(len(r["damage"]) for r in cases.values()),
               "releases": sum(len(r["releases"]) for r in cases.values()),
               "bothVerifySavedCheckpointsAndEvents": True, "sameSessionDigestsSha256": fingerprint(published)},
        "f3": {"matches": len(f3), "ticks": sum(f3.values()), "ticksByMatch": dict(f3),
               "bothVerifySavedCheckpointsAndEvents": True, "bothMatchLegacyProjection": True},
    }
    target = tree / "docs/r19-root-throw-import/legacy.json"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes((json.dumps(body, indent=2) + "\n").encode())
    print("F4 38 and F3 14 preserved sessions match both checkouts")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("replay", "compare"))
    parser.add_argument("old", type=Path)
    parser.add_argument("--base", type=Path)
    args = parser.parse_args()
    if args.mode == "replay":
        replay(Path.cwd(), args.old.resolve())
    elif args.base:
        compare(Path.cwd(), args.old.resolve(), args.base.resolve())
    else:
        parser.error("compare requires --base")
