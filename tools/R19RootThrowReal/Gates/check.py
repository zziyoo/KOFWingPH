"""Same-machine comparison for F6. Keep full failures, fixtures and recordings private."""
import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys
import unittest
from xml.etree import ElementTree

from gate_paths import check_location

ROOT = Path(__file__).resolve().parents[3]
BASE = "fe06ff43c0ddc1232997a043577973b9e77e3759"
CANDIDATE = "a21d37d6f2506d337ac2f89d1d3dffc2da5326c1"
sys.path.append(str(ROOT / "tools/R19RootThrowImport/Gates"))
from legacy import fingerprint, profile_digest, read, require
from acceptance import build, tests


def identify(out):
    # Mirror the test loader in tools/R19F/capture_python_tests.py.
    folder = Path.cwd() / "tools/MugenImporter"
    sys.path[:0] = [str(folder / "tests"), str(folder)]
    suite = unittest.defaultTestLoader.discover(str(folder / "tests"))

    def names(s):
        if isinstance(s, unittest.TestSuite):
            for child in s:
                yield from names(child)
        else:
            yield s.id()

    inventory = Counter(names(suite))
    require(not any("_FailedTest" in k for k in inventory), "test import failure")
    (out / "inventory.json").write_bytes(json.dumps(inventory, sort_keys=True).encode())
    print(sum(inventory.values()), "Python tests discovered")


def absent(work, baseline, name):
    diagnostic = work / "old" / {"base": "diagnostic", "live": "diagnostic-live"}[name]
    clean = diagnostic / "tracked"
    dll = Path("tests/BattleCore.Tests/bin/Release/net8.0")
    for assembly in ("BattleCore.Tests.dll", "NewKOF.BattleCore.dll"):
        require((clean / dll / assembly).read_bytes() == (work / name / dll / assembly).read_bytes(),
                "different diagnostic assembly")
    profiles = subprocess.check_output(["git", "ls-files", "--others", "--ignored", "--exclude-standard", "--", "data"],
                                       cwd=work / name, text=True).splitlines()
    require(len(profiles) == 24 and not any((clean / p).exists() for p in profiles), "not tracked-only")
    rows = ElementTree.parse(diagnostic / "missing.trx").findall(".//{*}UnitTestResult")
    require(Counter(r.get("testName") for r in rows) == baseline, "missing diagnostic tests")
    matched = Counter()
    failures = []
    for r in rows:
        if r.get("outcome") == "Passed":
            continue
        message = r.findtext(".//{*}Message", "").replace("\\", "/")
        paths = [p for p in profiles if p in message]
        require(r.get("outcome") == "Failed" and len(paths) == 1, "unrelated diagnostic failure")
        matched[paths[0]] += 1
        failures.append((r.get("testName"), paths[0]))
    require(failures, "expected local fixture dependency")
    return dict(sameAssemblyBytes=True, trackedOnlyTotal=len(rows), trackedOnlyPassed=len(rows) - len(failures),
                resolvedByLocalProfiles=len(failures),
                missingPathCount=len(matched), missingByFamily=dict(Counter(
                    "imported" if p.startswith("data/imported-") else "character" for _, p in failures)),
                testAndPathPairsSha256=fingerprint(sorted(failures)))


def matrix(out):
    reference = read(ROOT / "docs/r19-root-throw-import/acceptance.json")["matrix"]
    compiler_ids = []
    for name in ("base", "live"):
        command = ("import sys; sys.path[:0] = ['tools/R19E','tools/MugenImporter']; "
                   "from batch_import_audit import compiler_fingerprint; print(compiler_fingerprint())")
        compiler_ids.append(subprocess.check_output([sys.executable, "-c", command],
                                                    cwd=out.parents[1] / name, text=True).strip())
    modes = {}
    for mode, number in (("standard", 5), ("ordered", 5), ("neutral", 4)):
        old, new = [read(out / k / "matrix" / (mode + ".json")) for k in ("base", "live")]
        compiler = [entry.pop("compilerSha256") for entry in (old, new)]
        require(compiler == compiler_ids, "compiler changed since the batch run")
        require(old == new, "manifest or case outcomes differ: " + mode)
        old.pop("manifestSha256")
        require(fingerprint(old) == reference[mode]["sameE20FactsSha256"], "historical facts changed")
        counts = {}
        for row in old["cases"]:
            require(row["status"] == "compiled" and row["compileStatus"] == "incomplete"
                    and row["expectedArchiveSha256"] == row["archiveSha256"] and not row["missingInputs"]
                    and row["failureStage"] is None and not row["wholeSourceLinked"] and not row["releaseAccepted"],
                    "invalid batch result")
            counts[row["caseId"]] = row["gapCount"]
        require(len(counts) == number, "missing case")
        modes[mode] = dict(unchangedGaps=counts, totals=old["totals"], baselineCompiler=compiler[0],
                           candidateCompiler=compiler[1], sameE20FactsSha256=fingerprint(old))
    return modes


def archived_bytes(work):
    """Check the raw saved payloads independently of the C# deserialize/serialize round trip."""
    old = work / "old"
    totals = {}
    digests = {}
    for era, name, folder, listing, field in (("F4", "contracts", "final38", "sessions", "hash"),
                                               ("F5", "import", "paired", "matches", "sha256")):
        published = read(ROOT / ("docs/r19-root-throw-" + name) / "sessions.json")[listing]
        totals[era] = 0
        for case in published:
            file = old / folder / (case["name"] + ".jsonl")
            lines = file.read_bytes().splitlines()
            checksum = sha256(b"".join(lines)).hexdigest().upper()
            require(checksum == case[field], "raw " + era + " historical bytes changed")
            totals[era] += len(lines)
            digests[era + "/" + case["name"]] = checksum
    f3 = {}
    for line in (ROOT / "docs/r19-root-throw-live/live.jsonl").read_bytes().splitlines():
        row = json.loads(line)
        ticks = f3.setdefault(row[0], [])
        require(row[1] == len(ticks), "F3 tick gap")
        ticks.append(row[-1])
    totals["F3"] = 0
    for name, ticks in f3.items():
        lines = (old / "final-checkpoints" / (name + ".jsonl")).read_bytes().splitlines()
        require(len(lines) == len(ticks), "F3 length changed")
        for expected, line in zip(ticks, lines):
            # F3 stored the State payload last and published its individual SHA-256.
            _, marker, tail = line.partition(b',"State":')
            require(marker and tail.endswith(b"}") and sha256(tail[:-1]).hexdigest().upper() == expected,
                    "raw F3 checkpoint differs")
        totals["F3"] += len(lines)
        digests["F3/" + name] = fingerprint(ticks)
    return dict(checkedFrames=totals, namedDigestsSha256=fingerprint(digests))


def collect(work):
    out = work / "out/gates"
    base = work / "base"
    require(subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=base, text=True).strip() == BASE, "wrong base")
    subprocess.run(["git", "merge-base", "--is-ancestor", BASE, "HEAD"], cwd=ROOT, check=True)
    subprocess.run(["git", "diff", "--quiet", CANDIDATE, "--", "core", "tests", "tools/MugenImporter"], cwd=ROOT, check=True)
    subprocess.run(["git", "diff", "--quiet", BASE, "--", "docs/r19-root-throw-import",
                    "docs/r19-root-throw-contracts", "docs/r19-root-throw-live",
                    "tools/R19RootThrowImport/Gates", "tools/R19RootThrowImport/Replay",
                    "tools/R19RootThrowContracts/Replay/ContractReplay.csproj",
                    "tools/R19RootThrowContracts/Replay/LegacyProjection.cs", "tools/R19RootThrowLive/Replay"], cwd=ROOT, check=True)
    profiles = profile_digest(base)
    require(profile_digest(ROOT) == profiles, "Terry data differ")
    prior, after = [tests(out / k / "core.trx") for k in ("base", "live")]
    require(sum(prior.values()) == 6228 and not prior - after, "historical Core inventory changed")
    count = sum((after - prior).values())
    require(count == 21 and all(".R19RealThrowTests." in k for k in after - prior),
            "unexpected candidate test inventory")
    for k in ("base", "live"):
        build(out / k / "godot-clean.log")
    original, candidate = [read(out / k / "python.json") for k in ("base", "live")]
    before, now = [Counter(read(out / k / "inventory.json")) for k in ("base", "live")]
    for summary, tests_found in ((original, before), (candidate, now)):
        require(sum(tests_found.values()) == summary["total"] == summary["passed"] + len(summary["skips"])
                and not summary["failures"], "missing or failing Python test")
    require(not before - now and original["total"] == 708 and original["skips"] == candidate["skips"],
            "historical importer coverage changed")
    supplement = read(out / "live/supplement.json")
    names = Counter(supplement["finalNames"])
    require(not (now - before) - names and
            sum(names.values()) == supplement["finalAdditionalPass"] == 6 and
            sum((names - (now - before)).values()) == supplement["afterLaunchPass"],
            "additional importer test coverage")
    baseline_tapes, tapes = [read(out / k / "preserved.json") for k in ("base", "live")]
    require(baseline_tapes == tapes and tapes["profileSetSha256"] == profiles, "different replay evidence")
    diagnostics = [absent(work, inventory, name) for inventory, name in ((prior, "base"), (after, "live"))]
    a, b = diagnostics
    require(a["resolvedByLocalProfiles"] == b["resolvedByLocalProfiles"] == 100 and
            a["testAndPathPairsSha256"] == b["testAndPathPairsSha256"],
            "different diagnostic failure names or paths")
    report = dict(
        baseline=BASE, testedCandidate=CANDIDATE,
        core=dict(oldPassed=sum(prior.values()), newPassed=sum(after.values()), extraPassed=count,
                  preservedTestNamesAndCountsSha256=fingerprint(sorted(prior.items()))),
        localProfiles=dict(count=24, setSha256=profiles, baseline=a, candidate=b, sameFailedNamesAndPaths=True),
        python=dict(oldTotal=original["total"], oldPassed=original["passed"], newAtLaunch=candidate["total"],
                    newAtLaunchPassed=candidate["passed"], failures=0, sameSkips=len(candidate["skips"]),
                    supplementaryAdditionalPass=supplement["finalAdditionalPass"],
                    newlyDiscoveredAfterLaunch=supplement["afterLaunchPass"],
                    combinedDistinctTotal=candidate["total"] + supplement["afterLaunchPass"],
                    combinedDistinctPassed=candidate["passed"] + supplement["afterLaunchPass"],
                    sameSkipReasonsSha256=fingerprint(candidate["skips"]),
                    preservedTestNamesSha256=fingerprint(sorted(before.items()))),
        bothGodotBuilds=dict(warnings=1, code="CS8602", errors=0),
        matrix=matrix(out), archivedCheckpoints=archived_bytes(work), bothReplayChecks=tapes)
    path = ROOT / "docs/r19-root-throw-real/gates.json"
    path.parent.mkdir(exist_ok=True, parents=True)
    path.write_bytes((json.dumps(report, indent=2) + "\n").encode())
    print(report["core"], report["python"])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("inventory", "check"))
    parser.add_argument("folder", type=Path)
    args = parser.parse_args()
    if args.operation == "inventory":
        identify(check_location(args.folder, "out/gates/" + Path.cwd().name))
    else:
        collect(check_location(args.folder, "."))
