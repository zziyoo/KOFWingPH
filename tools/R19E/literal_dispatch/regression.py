"""Compare local TRX and per-ID unittest results. Print counts and digests only."""
import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
import csv
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19F"))
from acceptance_suite import project_stack


def digest(ids):
    return hashlib.sha256("".join(k + "\n" for k in sorted(ids)).encode()).hexdigest()


def suite():
    tests = Path.cwd() / "tools/MugenImporter/tests"
    sys.path[:0] = [str(tests), str(tests.parent)]

    def flatten(items):
        for test in items:
            if isinstance(test, unittest.TestSuite):
                yield from flatten(test)
            else:
                yield test

    return list(flatten(unittest.defaultTestLoader.discover(str(tests))))


def capture(out, tag, shard):
    cases = suite()
    names = sorted({t.id().split(".")[0] for t in cases})
    if shard is not None:
        modules = names[shard::8]
        selected = [t for t in cases if t.id().split(".")[0] in modules]
        result = unittest.TextTestRunner(verbosity=2).run(unittest.TestSuite(selected))
        data = dict(ids=[t.id() for t in selected], total=result.testsRun,
                    failed={t.id(): v for t, v in result.failures + result.errors},
                    skipped={t.id(): v for t, v in result.skipped})
        (out / f"{tag}{shard}.json").write_text(json.dumps(data), encoding="ascii")
        return
    env = dict(os.environ, PYTHONPATH=str(Path.cwd() / "tools/MugenImporter"),
               PYTHONUTF8="1", PYTHONDONTWRITEBYTECODE="1")
    env.pop("NEWKOF_TERRY_AUDIT", None)

    def run(i):
        with (out / f"{tag}{i}.log").open("xb") as f:
            subprocess.run([sys.executable, "-B", __file__, "--capture", tag, "--out", out,
                            "--shard", str(i)], env=env, check=True, stdout=f, stderr=f)
    with ThreadPoolExecutor(4) as pool:
        list(pool.map(run, range(8)))
    if sorted(t.id() for t in cases) != sorted(python_results(out, tag)):
        raise ValueError("Incomplete Python discovery")


def python_results(out, tag):
    found = {}
    for i in range(8):
        data = json.loads((out / f"{tag}{i}.json").read_bytes())
        if data["failed"] or data["total"] != len(data["ids"]):
            raise ValueError(f"Review {tag}{i} locally")
        for key in data["ids"]:
            if key in found:
                raise ValueError("Duplicate test ID")
            found[key] = data["skipped"].get(key)
    print(tag, "Python", len(found), "skipped", sum(v is not None for v in found.values()), digest(found))
    return found


def core(root, folder="reg"):
    def normalize(text):
        text = text.replace(str(root), "WORKSPACE").replace(root.as_posix(), "WORKSPACE")
        return re.sub(r":line \d+", ":line N", text)
    rows = ET.parse(root / "build" / folder / "core.trx").findall(".//{*}UnitTestResult")
    failed = {}
    for r in rows:
        if r.get("outcome") == "Failed":
            failed[r.get("testName")] = (normalize(r.find(".//{*}Message").text),
                                         project_stack(normalize(r.find(".//{*}StackTrace").text)))
    ids = Counter((r.get("testName"), r.get("outcome")) for r in rows)
    print("Core", Counter(r.get("outcome") for r in rows), digest(failed))
    return ids, failed


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("--capture", choices=("db", "dc"))
    p.add_argument("--shard", type=int, choices=range(8), help=argparse.SUPPRESS)
    p.add_argument("--baseline", type=Path)
    mode = p.add_mutually_exclusive_group()
    mode.add_argument("--d8", action="store_true", help="compare root reversal dispatch against exact D7")
    mode.add_argument("--d7", action="store_true", help="compare MoveReversed observations against exact D6")
    mode.add_argument("--d6", action="store_true", help="compare the receiver audit against exact D5")
    mode.add_argument("--a2", action="store_true", help="compare the full stack against integrated A2")
    mode.add_argument("--live", action="store_true", help="Compare the live link to 6d4dcef (build/livebase)")
    args = p.parse_args()
    out = args.out.resolve()
    if (ROOT / "build").resolve() not in [out, *out.parents]:
        p.error("Use candidate build/ for private logs")
    if args.capture:
        out.mkdir(parents=True, exist_ok=True)
        capture(out, args.capture, args.shard)
    else:
        if not args.baseline:
            p.error("Supply the baseline worktree")
        base = args.baseline.resolve()
        db, dc = [python_results(out, tag) for tag in ("db", "dc")]
        if db != dc or len(db) != (704 if args.a2 or args.d6 or args.d7 or args.d8 else 697):
            raise ValueError("Python test IDs or outcomes changed")
        if args.d6 or args.d7 or args.d8:
            revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=base, text=True).strip()
            if args.d8:
                if revision != "f310b99a66b64ffe060019dc32ee454cb35b6c6c":
                    raise ValueError("Wrong D7 baseline")
                total, added, group = 6197, 25, ".R19RootReversalTests."
            elif args.d7:
                if revision != "2de665eeb31a74987796b983222abc7ff1190daa":
                    raise ValueError("Wrong D6 baseline")
                total, added, group = 6191, 6, ".R19MoveReversedTests."
            else:
                if revision != "ef7bc9d43f2cd55dbcfca9f2a116eb3ca2c652f2":
                    raise ValueError("Wrong D5 baseline")
                total, added, group = 6180, 11, ".R19HitContextTests."
            for name in ("e20-0.txt", "e20-1.txt", "c2.txt"):
                if (base / "build" / name).read_bytes() != (ROOT / "build" / name).read_bytes():
                    raise ValueError("Historical checkpoint rows differ")
        elif args.a2:
            revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=base, text=True).strip()
            if revision != "5bc102c386b900cfa2777f630bafb5b89cc414d2":
                raise ValueError("Wrong integration baseline")
            total, added, group = 6169, 11, ".R19Literal"
        elif args.live:
            revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=base, text=True).strip()
            if revision != "6d4dcef450fa15a671237b2d2b9368577798a97c":
                raise ValueError("Wrong live-link baseline")
            total, added, group = 6106, 6, ".R19LiteralLiveTests."
        else:
            total, added, group = 6101, 5, ".R19LiteralDispatchTests."
        old, a = core(base, "livebase" if args.live else "reg")
        if args.d8:
            history = ROOT / "docs/r19-e20-c2/core-failures.tsv"
            with history.open(encoding="utf8", newline="") as logged:
                expected = {row["testName"]: row["normalizedMessageAndProjectStackSha256"]
                            for row in csv.DictReader(logged, delimiter="\t", quoting=csv.QUOTE_NONE)}
            actual = {name: hashlib.sha256((message + "\n" + stack).encode()).hexdigest()
                      for name, (message, stack) in a.items()}
            if len(actual) != 100 or actual != expected:
                raise ValueError("Clean D7 failures differ from the itemized historical list")
        new, b = core(ROOT)
        extra = new - old
        if old - new or a != b or old.total() != total or len(extra) != added or extra.total() != added or any(
                group not in name or status != "Passed" for name, status in extra):
            raise ValueError("Review Core test IDs, outcomes or failure details")
        if args.a2 and Counter(name.split(".")[3] for name, _ in extra) != Counter(
                R19LiteralDispatchTests=5, R19LiteralLiveTests=6):
            raise ValueError("Wrong additional test classes")
        print(f"Baseline outcomes preserved, {added} additional {group.strip('.')} cases passed")
