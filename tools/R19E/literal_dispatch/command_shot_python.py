"""Reproduce or compare D10/D11 unittest results, with no private inputs in the report."""
import argparse
from collections import Counter
import csv
import json
import os
from pathlib import Path
import subprocess
import sys
import unittest

ROOT = Path(__file__).resolve().parents[3]
IMPORTER = "tools/MugenImporter/tests"
AUDITS = "tools/R19E"
BASE = "5d3a30836529da271ac2731bc7729cf41654d6f0"


def check(ok, message):
    if not ok:
        raise ValueError(message)


def suites(root):
    files = subprocess.check_output(["git", "-C", root, "ls-files", "*test_*.py"], text=True)
    dirs = sorted({Path(f).parent.as_posix() for f in files.splitlines()} - {IMPORTER, AUDITS})
    modules = sorted((root / IMPORTER).glob("test_*.py"))
    check((len(dirs), len(modules)) == (22, 159), "changed suite inventory")
    return ([(IMPORTER, f.name, f.stem) for f in modules] +
            [(d, "test_*.py", "extra-" + d.replace("/", "-")) for d in dirs] +
            [(AUDITS, "test_*.py", "R19E")])


def flatten(suite):
    for item in suite:
        if isinstance(item, unittest.TestSuite):
            yield from flatten(item)
        else:
            yield item.id()


def single(directory, pattern, filename):
    sys.path[:0] = [str(Path.cwd() / directory), str(Path.cwd() / "tools/MugenImporter"), str(Path.cwd())]
    suite = unittest.defaultTestLoader.discover(str(Path.cwd() / directory), pattern)
    result = dict(ids=list(flatten(suite)), run=[], passed=[])

    class Capture(unittest.TestResult):
        def startTest(self, test):
            result["run"].append(test.id())
            super().startTest(test)

        def addSuccess(self, test):
            result["passed"].append(test.id())
            super().addSuccess(test)

    run = Capture()
    suite.run(run)
    check(not run.expectedFailures and not run.unexpectedSuccesses, "changed expectation")
    result.update(total=run.testsRun, failures={t.id(): v for t, v in run.failures + run.errors},
                  skips={t.id(): v for t, v in run.skipped})
    with Path(filename).open("x", encoding="ascii") as f:
        json.dump(result, f)


def capture(root, dest, archives, jobs):
    dest.mkdir(parents=True)
    env = dict(os.environ, PYTHONPATH=str(root / "tools/MugenImporter"), PYTHONDONTWRITEBYTECODE="1",
               PYTHONUTF8="1")
    for name in ("NEWKOF_TERRY_AUDIT", "R19C_TERRY_ZIP", "NEWKOF_D10_ARCHIVES",
                 "R19_D6_ARCHIVES", "NEWKOF_D11_ARCHIVES"):
        env.pop(name, None)
    for directory, pattern, key in jobs:
        if directory == AUDITS:
            env.update(NEWKOF_D10_ARCHIVES=str(archives), NEWKOF_D11_ARCHIVES=str(archives),
                       R19_D6_ARCHIVES=str(archives))
        with (dest / (key + ".log")).open("xb") as log:
            subprocess.run([sys.executable, "-B", str(Path(__file__).resolve()), "--single",
                            directory, pattern, str(dest / (key + ".json"))],
                           cwd=root, env=env, stdout=log, stderr=subprocess.STDOUT, check=True)


def existing(root, folder, jobs):
    results = {}
    for directory, _, key in jobs:
        data = json.loads((folder / (key + ".json")).read_bytes())
        check(len(data["run"]) == data["total"] and data["ids"], key)
        failures = data["failures"]
        for name, msg in failures.items():
            for path in (str(root).replace("\\", "\\\\"), str(root), root.as_posix()):
                msg = msg.replace(path, "WORKSPACE")
            failures[name] = msg
        results[key] = (directory, *(Counter(data[f]) for f in ("ids", "run", "passed")), data["skips"], failures)
    return results


def historical(before):
    def read(name):
        with (ROOT / "docs/r19-e20-c2" / name).open(encoding="utf-8") as f:
            return list(csv.DictReader(f, delimiter="\t", quoting=csv.QUOTE_NONE))

    skipped, errors = {}, {}
    for directory, _, _, _, skips, failures in before.values():
        suite = "MugenImporter" if directory == IMPORTER else directory
        skipped.update({(suite, n): r for n, r in skips.items()})
        errors.update({(suite, n): r for n, r in failures.items()})
    check(skipped == {(r["suite"], r["test"]): r["reasonBothRuns"] for r in read("python-skips.tsv")},
          "changed historical skip")
    gaps = {(r["suite"], r["testOrClass"]): r["reason"] for r in read("other-python-errors.tsv")}
    check(set(gaps) == set(errors) and all("FileNotFoundError" in errors[k] and s in errors[k]
                                          for k, s in gaps.items()), "changed missing input")


def compare(before, after):
    historical(before)
    for key, a in before.items():
        b = after[key]
        if key != "R19E":
            check(a == b, f"changed IDs, outcomes, reasons or stack in {key}")
            continue
        extra = b[1] - a[1]
        check(a[1] == a[2] == a[3] and b[1] == b[2] == b[3] == a[1] + extra and
              a[1].total() == 48 and extra.total() == 12 and all(n.startswith("test_command_shot_") for n in extra)
              and not any(a[4:] + b[4:]), "missing or unsuccessful command audit")
        print("R19E", a[1].total(), "->", b[1].total(), "all passed")
    for label, test in [("Importer", lambda d: d == IMPORTER), ("other", lambda d: d not in (IMPORTER, AUDITS))]:
        rows = [v for v in after.values() if test(v[0])]
        totals = tuple(sum(v[i].total() for v in rows) for i in (1, 2, 3))
        check(totals == ((704, 704, 657) if label == "Importer" else (204, 183, 154)), "incomplete " + label)
        print(label, "discovered, started, passed", *totals,
              "skipped", sum(len(v[4]) for v in rows), "errors including setup", sum(len(v[5]) for v in rows))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path, nargs="?")
    parser.add_argument("logs", type=Path, nargs="?")
    parser.add_argument("--collect", type=Path, metavar="ARCHIVES", help="collect both suites in a new private folder")
    parser.add_argument("--single", nargs=3, help=argparse.SUPPRESS)
    args = parser.parse_args()
    if args.single:
        single(*args.single)
        sys.exit(0)
    if not args.baseline or not args.logs:
        parser.error("supply the D10 worktree and a private log folder")
    base, logs = args.baseline.resolve(), args.logs.resolve()
    check(subprocess.check_output(["git", "-C", base, "rev-parse", "HEAD"], text=True).strip() == BASE, "wrong base")
    jobs = suites(ROOT)
    check(suites(base) == jobs, "mismatched suites")
    if args.collect:
        check(not logs.exists() and args.collect.is_dir(), "need new log folder and existing archives")
        for tree in (base, ROOT):
            check(not logs.is_relative_to(tree) or logs.is_relative_to(tree / "build"), "use private logs")
        for tree, sub in [(base, "base"), (ROOT, "next")]:
            capture(tree, logs / sub, args.collect.resolve(), jobs)
    compare(existing(base, logs / "base", jobs), existing(ROOT, logs / "next", jobs))
