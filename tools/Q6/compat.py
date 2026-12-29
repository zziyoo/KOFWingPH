"""Recheck the Q5 historical gates on a Q6 run, independently of the new native probes."""
import argparse
from collections import Counter
import csv
import gzip
import hashlib
import json
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/Q5"))
import check as q5
from check_gates import matrix, outcomes, probes, read, require, saves, sha, throws

Q5 = "a876eab8638d16964e4a7f890c9c767c53eb2171"
E5 = "2e9e83406b8bd69fa7ef22ecfd5eac4c9868ed8e"
START = "5254f61ce0a3a550a7dc87a6020ecd69c668a1a2"
DOC = ROOT / "docs/integration-q6"
PRIOR = Path("D:/KOF-Q/q5run/parts")
FROZEN = json.loads(q5.git("show", Q5 + ":docs/integration-q5/results.json"))


def digest(rows):
    return hashlib.sha256(json.dumps(sorted(rows.elements())).encode()).hexdigest()


def inventory(parts):
    original = FROZEN["core"]
    required = set(original["runs"])
    require(len(required) == 6 and {p.name for p in PRIOR.glob("*.trx")} == required, "Q5 batch inventory")
    current = {p.name for p in parts.glob("*.trx")}
    require(required == current, f"missing batches {sorted(required - current)}")
    old, new, runs = Counter(), Counter(), {}
    for name in sorted(current):
        prior = Counter()
        if name in required:
            ref = PRIOR / name
            prior = outcomes(ref)
            require(dict(count=prior.total(), sha256=sha(ref)) == original["runs"][name], f"Q5 changed in {name}")
            require(not old & prior, f"Q5 overlap in {name}")
            old.update(prior)
        path = parts / name
        rows = outcomes(path)
        missing = prior - rows
        require(not missing, f"{name} lost or changed Q5 results {missing.most_common(12)}")
        require(rows and not new & rows, f"empty or overlapping batch {name}")
        require(all(status == "Passed" for _, status in rows), f"failed or skipped tests in {name}")
        require(not (rows - prior) & prior, f"duplicated Q5 result in {name}")
        new.update(rows)
        runs[name] = dict(q5=prior.total(), count=rows.total(), added=(rows - prior).total(), sha256=sha(path))
    require(old.total() == original["passed"] == 6966 and digest(old) == original["resultsSHA256"],
            "wrong frozen Q5 results")
    added = new - old
    groups = Counter(name.split("(")[0].split(".")[-2] for name, _ in added.elements())
    require(groups == dict(HiddenRouteTests=36, HiddenSequenceTests=26, ReflectionHelperTests=49,
                           ReflectionSourceTests=17, R19CommandBranchTests=6, Q6AdmissionTests=7)
            and digest(added) == "954899dca0f47dd595881e7fdcce1faecb8195e1b155e1a719374ddde1d04d73",
            "E5 and Q6 added case inventory")
    return dict(q5=old.total(), passed=new.total(), missing=0, failed=0, skipped=0, added=added.total(),
                addedGroups=dict(groups), addedSHA256=digest(added),
                addedNames=sorted(name for name, _ in added.elements()), priorSHA256=digest(old),
                resultsSHA256=digest(new), runs=runs)


def replay(folder):
    report = read(folder / "summary.json")
    revision = (folder / "revision.txt").read_text(encoding="utf-8-sig").strip()
    require(report == {**FROZEN["o2"], "revision": revision} and len(report["files"]) == 7 and
            sum(report["frames"].values()) == report["total"] == 324755, "O2 summary")
    for name, expected in report["files"].items():
        path = folder / name
        require(path.stat().st_size == expected["bytes"] and sha(path) == expected["sha256"], "O2 " + name)
    witness = read(ROOT / "docs/feature-o-stage-lighting/results/replay.json")
    roster = (folder / "roster.log").read_text(encoding="utf-8-sig").splitlines()
    require(len(roster) == 164 and roster[-2] == "9 fighters, 162 rounds, 316087 frames" and
            json.loads(roster[-1]) == witness["defaultMultiplierComparison"]["roster"]["eventsByType"] and
            read(folder / "probe.json") == witness["inMemoryProbe"], "O2 roster or multiplier probe")
    return report


def trajectory(path):
    actual = read(path)
    source = read(q5.EVIDENCE / "replay.json")
    require(all(actual[k] == source[k] for k in ("summary", "firstDifferences")), "P first differences")
    totals = {key: actual[key] for key in ("zeroRise", "explicitRise")}
    require(totals == FROZEN["trajectory"] and len(actual["rounds"]) == 162, "Q5 trajectory totals")
    # Pin the complete Q5 output, including each round's label, duration, end and first difference.
    observed = sha(path)
    require(observed == "b52c00ba8070738e2f35da87a9d2acd493b72dc0edd1d52ee42c6e6dd18b8cce",
            "Q5 per-round trajectory")
    return dict(**totals, summary=actual["summary"], sha256=observed)


def rollback(path):
    lines = path.read_text(encoding="utf-8-sig").splitlines()
    cases = {"RevokeKO": (2, "0"), "Counter": (15, "0"), "Air": (26, "20.000061"), "Guard": (15, "0")}
    expected = [f"PASS {name} P{seat} sign={sign} replayed={count} rise={rise}"
                for name, (count, rise) in cases.items() for seat in (1, 2) for sign in (1, -1)]
    stats = FROZEN["rollback"]
    expected.append(f"PASS {stats['cases']} cases, {stats['confirmed']} confirmed frames, "
                    f"{stats['replayed']} replayed frames")
    require(Counter(line for line in lines if line.startswith("PASS ")) == Counter(expected) and
            "Both checkpoint writers restored and stepped. Ordinary duels share one wire encoding." in lines,
            "rollback cases, frame totals or writers")
    return stats


def checkpoint(folder, logs):
    result = saves(folder)
    require(result == FROZEN["checkpoint"], "old saves or D13 transitions")
    branches = read(folder / "branches/summary.json")
    log = (logs / "branches.log").read_text(encoding="utf-8-sig")
    counts = {"D11": (888, 14), "D12": (892, 18), "F8": (436, 18), "F9": (2854, 68)}
    for lane, (steps, restores) in counts.items():
        line = f"{lane} matched {steps} transitions, {restores} restore points"
        require(log.count(line) == 2, f"{lane} writer and reader")
        for name, reference in branches[lane]["files"].items():
            require(sha(folder / "branches" / lane / name) == reference, f"{lane} wire {name}")
    for name, reference in result["d13"]["originalWireAndOutputsSHA256"].items():
        with gzip.open(folder / "d13" / (name + ".gz"), "rb") as stream:
            require(hashlib.file_digest(stream, "sha256").hexdigest() == reference, "D13 route " + name)
    return dict(**result, branches={k: dict(transitions=t, restores=r) for k, (t, r) in counts.items()})


def scope(revision):
    git = q5.git
    require(git("merge-base", Q5, "HEAD") == Q5 and not git("rev-list", "--merges", Q5 + "..HEAD"),
            "expected linear ancestry from Q5")
    require(git("rev-parse", E5 + "~5") == START, "unexpected E5 source")
    delta = set(git("diff", "--name-only", Q5, "HEAD").splitlines())
    donor = set(git("diff", "--name-only", START, E5, "--", "core").splitlines())
    ports = {"core/BattleCore/" + name + ".cs" for name in (
        "Combat/CancelDefinition", "Combat/DynamicDamageRules", "Combat/FighterStateMachine",
        "Combat/LaunchReactionProfile", "Simulation/ScriptedLaunchLanding", "State/BattleCheckpoint",
        "State/BattleCheckpoint.RootSchemas", "State/LaunchReactionState")}
    require(len(donor) == 17 and {p for p in delta if p.startswith("core/")} == donor | ports, "Core scope")
    tests = {"tests/BattleCore.Tests/" + name for name in (
        "Q6AdmissionTests.cs", "Q6ControlTests.cs", "ReflectionHelperTests.cs", "ReflectionSourceTests.cs",
        "HiddenRouteTests.cs", "HiddenRuntime.cs", "BattleCore.Tests.csproj", "Fixtures/ReflectionSource.json")}
    allowed = tests | donor | ports | {"tools/O2Replay/ReplayV29.cs", "tools/CloneZero/build_hidden.py",
                                       "tools/CloneZero/hidden_source.py"}
    require(all(p in allowed or p.startswith(("docs/integration-q6/", "tools/Q6/",
                "docs/clone-zero-import/state", "tools/CloneZero/State1000Route/")) for p in delta),
            "unexpected change outside the reviewed paths")
    paths = ("core", "tests", "scripts", "data", "scenes", "NewKOF.csproj", "tools/CloneZero", "tools/O2Replay",
             "tools/R19E", "docs/clone-zero-import", "docs/integration-q5")
    require(not git("status", "--porcelain", "--", *paths), "dirty implementation or evidence")
    require(not git("diff", "--name-only", revision, "HEAD", "--", *paths), "replay revision differs")
    return dict(base=Q5, donor=E5, start=START, donorCorePaths=len(donor), adaptationPaths=len(ports),
                coreTree=git("rev-parse", "HEAD:core/BattleCore"), testsTree=git("rev-parse", "HEAD:tests/BattleCore.Tests"),
                unchangedRoster=True)


def rendering(work):
    for key in ("fixed", "render-repeat"):
        log = (work / "logs" / (key + ".log")).read_text(encoding="utf-8-sig")
        require("[Mechanics] PASS" in log and "Compatibility" in log and
                "ERROR:" not in log and "Exception:" not in log, "mechanics probe " + key)
    menu = read(work / "menu2/training.json")
    result = dict(frames=[q5.render(work / path) for path in ("fixed", "repeat")],
                  settings=len(menu["settings"]), checks=len(menu["checkpoints"]),
                  recordedFrames=menu["recordedFrames"], shutdown=menu["shutdownDiagnostics"])
    require(menu["scrollOffsets"] == list(range(9)) and result == FROZEN["rendering"], "Q5 render or menu")
    return result


def evidence(work):
    logs = work / "logs"
    native = read(work / "native/summary.json")
    hidden = sha(work / "native/Hidden.json")
    require(native == read(DOC / "native.json") and native["source"] == E5 and hidden == native["hiddenSHA256"]
            and hidden == (logs / "core-input.sha256").read_text(encoding="utf-8-sig").strip().lower(), "native input")
    for path, expected in native["evidenceSHA256"].items():
        require(hashlib.sha256((ROOT / path).read_bytes().replace(b"\r\n", b"\n")).hexdigest() == expected,
                "native observer input " + path)
    packages = work / "packages"
    receipt = read(packages / "matrix.json")
    require(receipt == read(DOC / "matrix.json") and len(receipt["packages"]) == 5 and
            receipt["globalSites"] == 13 and receipt["base"] == Q5 and
            receipt["matrixSha256"] == sha(packages / "matrix.csv") == sha(logs / "matrix.csv") and
            receipt["sitesSha256"] == sha(packages / "sites.csv") and
            receipt["packages"]["CloneZero2000"]["archiveSha256"] == native["archiveSHA256"], "unified products")
    controls = read(work / "controls/summary.json")
    failed = outcomes(work / "controls/control.trx")
    passed = outcomes(work / "parts/shared.trx") + outcomes(work / "parts/legacy.trx")
    require(controls["before"] == "e596238f8ded49ebd6004f8f8aa9467b443a12d1" and
            list(controls["borrowed"].values()) == [1, 1] and controls["fingerprints"] == 2 and
            controls["detached"] == 5 and controls["recorderChecksRemoved"] == 2 and
            len(failed) == failed.total() == 9 and all(
                status == "Failed" and passed[name, "Passed"] == 1 for name, status in failed), "negative controls")
    reader = (logs / "core.sha256").read_text(encoding="utf-8-sig").strip().lower()
    dirs = [work / "checked" / group / lane / "tests/Read" for group, lanes in
            (("old", ("D", "F")), ("branches", ("D11", "D12", "F8", "F9"))) for lane in lanes]
    dirs += [work / "checked/d13/tests/Q4"]
    dirs += [work / "pair-checked" / lane for lane in ("off", "on")]
    require(all(sha(path / "bin/Release/net8.0/NewKOF.BattleCore.dll") == reader for path in dirs),
            "inconsistent candidate assembly in checkpoint readers")
    export = (logs / "godot-ExportRelease.log").read_text(encoding="utf-8-sig")
    require("Build succeeded." in export and "0 Error(s)" in export, "ExportRelease")
    bounds = []
    for name in ("native controls clocks source random wall matrix packages r19e snapshots o2 trajectory core-build "
                 "core-legacy core-shared core-e core-c core-f core-f55 opt-checked old branches d13 f9-native "
                 "imports godot-probe fixed render-repeat menu godot-reset "
                 "throw-build repeat dash rollback godot-Release godot-ExportRelease godot-Acceptance godot-Debug").split():
        log = (logs / (name + ".log")).read_text(encoding="utf-8-sig")
        values = re.findall(r"minimum free (\d+)", log)
        require(values, "missing disk observation for " + name)
        bounds.append(int(values[-1]))
    require(min(bounds) >= 3 * 1024**3, "D: reserve")
    return dict(nativeSHA256=sha(work / "native/summary.json"), generatedSHA256=hidden,
                productReceiptSHA256=sha(packages / "matrix.json"), controls=controls,
                readerSHA256=reader, readerCopies=len(dirs), minimumFreeBytes=min(bounds),
                exportReleaseSHA256=sha(logs / "godot-ExportRelease.log"))


def verify(work):
    logs = work / "logs"
    core = inventory(work / "parts")
    o2 = replay(work / "o2")
    checked = probes(work, logs)
    require(checked["optIn"] == FROZEN["d13"], "D13 opt-in")
    require(read(logs / "source.json") == read(ROOT / "docs/r19-root-command-first-hit/source.json"),
            "D13 authored source")
    names = Counter(f'NewKOF.BattleCore.Tests.R19CommandBranchTests.FirstOutcome(seat: {seat}, name: "{case}")'
                    for seat in (0, 1) for case in ("near", "nearGuard", "control", "pause", "super", "miss",
                                                     "nearWall", "nearGuardWall"))
    for lane in checked["optIn"]:
        rows = outcomes(work / "pair-checked" / lane / "pair.trx")
        require(Counter(name for name, _ in rows.elements()) == names, "D13 cases " + lane)
    f9 = throws(logs)
    require(f9 == FROZEN["f9"], "F9 payments or throw immunity")
    csv_path = logs / "matrix.csv"
    grid = matrix(csv_path)
    with csv_path.open(encoding="ascii", newline="") as stream:
        grid["cases"] = [[r["mode"], r["caseId"], int(r["gaps"])] for r in csv.DictReader(stream)]
    require(grid == FROZEN["matrix"] and len(grid["cases"]) == 14, "historical matrix")
    return dict(base=Q5, scope=scope(o2["revision"]), evidence=evidence(work),
                core=core, o2=o2, trajectory=trajectory(logs / "trajectory.json"),
                rendering=rendering(work), rollback=rollback(logs / "rollback.log"), d13=checked["optIn"], logSHA256=checked["logSHA256"],
                checkpoint=checkpoint(work / "checked", logs), f9=f9, matrix=grid)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    result = verify(args.work.resolve())
    args.out.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print("Q5 preserved", result["core"]["q5"], "added", result["core"]["added"],
          "O2 frames", result["o2"]["total"], "matrix rows", result["matrix"]["rows"])
