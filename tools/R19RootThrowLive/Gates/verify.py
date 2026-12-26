"""Require unchanged tests and same-host historical receipts. Publish counts and hashes only."""
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

from old_replays import BASE, compare

ROOT = Path(__file__).resolve().parents[3]


def read(path):
    return json.loads(path.read_bytes())


def check(condition, name):
    if not condition:
        raise ValueError(name)


def digest(value):
    return hashlib.sha256(json.dumps(value, sort_keys=True).encode()).hexdigest()


def results(path):
    rows = ET.parse(path).findall(".//{*}UnitTestResult")
    check(rows and all(row.get("outcome") in ("Passed", "Failed") for row in rows), "missing outcomes")
    return Counter((row.get("testName"), row.get("outcome")) for row in rows)


def godot(path):
    log = path.read_text(encoding="utf-8-sig")
    warnings = re.findall(r"\bwarning ([A-Z]+\d+):", log)
    check("Build succeeded." in log and "0 Error(s)" in log and "NewKOF.dll" in log, "Godot build")
    summary = re.search(r"(\d+) Warning\(s\)", log)
    check(summary is not None, "Godot warning summary")
    return {"built": True, "errors": 0, "warnings": int(summary[1]), "warningCodes": sorted(set(warnings))}


def snapshot(work, baseline):
    suite = work / "full"
    check(subprocess.check_output(["git", "-C", baseline, "rev-parse", "HEAD"], text=True).strip() == BASE,
          "wrong baseline")
    subprocess.run(["git", "-C", ROOT, "merge-base", "--is-ancestor", BASE, "HEAD"], check=True)
    subprocess.run(["git", "-C", ROOT, "diff", "--quiet", BASE, "--", "tools/MugenImporter",
                    "tools/R19E", "tools/R19F", "docs/r19-e20-five-case"], check=True)
    summary = read(suite / "acceptance-summary.json")
    check(all(summary[k] for k in ("sameCoreFailures", "samePythonFailures", "samePythonSkips",
                                   "f27ReceiptEqual", "f10OutcomeEqual", "objectsPassed")), "acceptance flags")
    failure = read(suite / "failure-comparison.json")
    check(all(row["sameFailure"] for row in failure["core"].values()), "historical failures")
    original, current = [results(suite / name / "core.trx") for name in ("baseline", "candidate")]
    check(sum(original.values()) == 6125 and not (original - current), "dropped or changed historical outcomes")
    extra = current - original
    check(sum(extra.values()) == 23 and
          all(outcome == "Passed" and ".R19LiveSettlement" in name for name, outcome in extra),
          "new failures or missing F3 tests")
    f2 = sum(v for (name, outcome), v in current.items() if ".R19RootThrowTests." in name and outcome == "Passed")
    check(f2 == 24, "F2 coverage")
    py = [read(suite / name / "python.json") for name in ("baseline", "candidate")]
    check(py[0] == py[1] and py[0]["total"] == 697, "importer output")
    objects = results(suite / "objects/objects.trx")
    check(all(outcome == "Passed" for name, outcome in objects), "R19F objects")
    zips = read(suite / "exact-zips/exact-zip-receipt.json")
    check(zips["exactProductSets"] == 8, "exact ZIP products")
    old, new = [godot(suite / name / "godot-clean.log") for name in ("baseline", "candidate")]
    check(old == new, "Godot build outcome differs")
    return {
        "baseline": BASE,
        "counts": summary["counts"],
        "additionalPassingTests": sum(extra.values()),
        "equalExistingCoreOutcomesSha256": digest(sorted(original.items())),
        "equalPythonOutcomesSha256": digest(py[0]),
        "sameHistoricalFailuresAndProjectStacks": len(failure["core"]),
        "sameFullStackCount": sum(v["sameFullStack"] for v in failure["core"].values()),
        "sameGodotBuild": old,
        "passingF2ProjectionTests": f2,
        "passingR19FTests": sum(objects.values()),
        "sameRuntimeReceipts": summary["regressions"],
        "sameF10Outcomes": summary["f10OutcomeEqual"],
        "sameF27Receipts": summary["f27ReceiptEqual"],
        "exactZipProductSets": zips["exactProductSets"],
        "extendedReplayComparison": compare(work / "old", suite),
    }


if __name__ == "__main__":
    report = snapshot(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve())
    path = ROOT / "docs/r19-root-throw-live/gates/summary.json"
    path.write_bytes((json.dumps(report, indent=2) + "\n").encode())
    print(json.dumps(report["counts"]))
