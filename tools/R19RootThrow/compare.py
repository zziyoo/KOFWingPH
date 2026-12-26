"""Same-host full suites. Fail closed on missing tests or a changed historical failure."""
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/R19F"))
from acceptance_suite import project_stack

BASE = "ecf3c6893063761512178699d518a9c1244adb7e"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def check(baseline, out, core_only=False):
    def git(root, *args):
        return subprocess.check_output(["git", *args], cwd=root, text=True).strip()

    require(git(baseline, "rev-parse", "HEAD") == BASE, "wrong baseline")
    require(git(ROOT, "merge-base", BASE, "HEAD") == BASE, "unrelated candidate")
    require(not git(ROOT, "diff", BASE, "--", "tools/MugenImporter"), "importer inputs changed")

    def normalize(value):
        for root in (baseline, ROOT):
            value = value.replace(str(root), "WORKSPACE").replace(root.as_posix(), "WORKSPACE")
        return re.sub(r":line \d+", ":line N", value)

    def digest(value):
        return hashlib.sha256(json.dumps(value, sort_keys=True).encode()).hexdigest()

    counts, inventory, failures, python = {}, {}, {}, {}
    for label in ("baseline", "candidate"):
        folder = out / label
        results = ET.parse(folder / "core.trx").findall(".//{*}UnitTestResult")
        require(len(results) > 6000 and all(r.get("outcome") in ("Passed", "Failed") for r in results),
                "missing core outcomes")
        historical = Counter()
        failures[label] = {}
        for r in results:
            name = r.get("testName")
            if name.startswith("NewKOF.BattleCore.Tests.R19RootThrowTests."):
                require(label == "candidate" and r.get("outcome") == "Passed", name)
                continue
            historical[name] += 1
            if r.get("outcome") == "Failed":
                require(name not in failures[label], "duplicate failure")
                failures[label][name] = [normalize(r.findtext(".//{*}Message", "")),
                                         project_stack(normalize(r.findtext(".//{*}StackTrace", "")))]
        inventory[label] = historical
        counts[label] = dict(coreTotal=len(results), coreFailed=len(failures[label]),
                             corePassed=len(results)-len(failures[label]), focused=len(results)-historical.total())
        if not core_only:
            report = json.loads((folder / "python.json").read_text())
            require(report["total"] > 0 and report["passed"] + len(report["failures"]) +
                    len(report["skips"]) == report["total"], "missing Python outcomes")
            python[label] = {k: {name: normalize(v) for name, v in report[k].items()}
                             for k in ("failures", "skips")}
            counts[label].update(pythonTotal=report["total"], pythonPassed=report["passed"],
                                 pythonFailed=len(report["failures"]), pythonSkipped=len(report["skips"]))
    print(counts)
    require(counts["candidate"]["focused"] >= 24, "missing focused tests")
    require(inventory["baseline"] == inventory["candidate"], "changed historical core test names")
    for records in (failures, python):
        if records:
            a, b = records.values()
            require(a == b, "changed outcomes: " + str([k for k in a.keys() | b.keys() if a.get(k) != b.get(k)]))
    if not core_only:
        require(counts["baseline"]["pythonTotal"] == counts["candidate"]["pythonTotal"], "changed Python total")
        receipt = dict(base=BASE, counts=counts, historicalCoreNamesSha256=digest(inventory["baseline"]),
                       sameCoreFailureMessagesAndProjectFramesSha256=digest(failures["baseline"]),
                       samePythonFailuresAndSkipsSha256=digest(python["baseline"]))
        (ROOT / "docs/r19-root-throw-1500/comparison.json").write_bytes((json.dumps(receipt, indent=2)+"\n").encode())
    print("Unchanged baseline outcomes")


if __name__ == "__main__":
    check(Path(sys.argv[1]).resolve(), Path(sys.argv[2]), "--core-only" in sys.argv[3:])
