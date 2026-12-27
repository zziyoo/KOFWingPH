"""Rerun private throw gates. Keep full inputs, traces, test IDs and compiler output outside Git."""
import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
BASE = "ae5f12f0718ee05d8f3e398becb83dd914bf4e8f"
F7 = ROOT / "docs/r19-root-throw-recovery-bind-schedule"
TOOLS = ROOT / "tools"
IMPORTER = TOOLS / "MugenImporter"
sys.path[:0] = [str(TOOLS / name) for name in (
    "R19RootThrowImport/Gates", "R19RootThrowReal/Gates", "R19E", "MugenImporter/tests", "MugenImporter")]
from legacy import check_logs, fingerprint, inputs, profile_digest, read, require
from acceptance import build, tests
from check import archived_bytes


def save(path, obj):
    path.write_bytes((json.dumps(obj, indent=2) + "\n").encode())


def run(log, *cmd):
    with log.open("wb") as stream:
        subprocess.run(cmd, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT, check=True)


def source_snapshot():
    paths = subprocess.check_output(["git", "ls-files", "--cached", "--others", "--exclude-standard", "--",
                                     "core", "tests", "scripts", "NewKOF.csproj"]).decode().splitlines()
    return {p: sha256(Path(p).read_bytes().replace(b"\r\n", b"\n")).hexdigest()
            for p in paths if Path(p).suffix in {".cs", ".csproj", ".props", ".targets"}}


def artifacts(output):
    # Keep the checkout-relative depth used by tests locating data/ fixtures.
    return ROOT / "build" / ("f8-" + output.name)


def flatten(suite):
    if isinstance(suite, unittest.TestSuite):
        for child in suite:
            yield from flatten(child)
    else:
        yield suite.id()


def discover(pattern="test*.py"):
    suite = unittest.defaultTestLoader.discover(str(IMPORTER / "tests"), pattern=pattern)
    names = Counter(flatten(suite))
    require(names and all(n == 1 and "_FailedTest" not in k for k, n in names.items()), "test discovery")
    return suite, names


def module_run(output, name):
    require(re.fullmatch("test_[A-Za-z0-9_]+", name), "unexpected module")
    suite, names = discover(name + ".py")
    result = unittest.TextTestRunner(verbosity=2).run(suite)
    require(result.testsRun == len(names) and result.wasSuccessful() and not result.expectedFailures,
            "failed module " + name)
    save(output / (name + ".json"), dict(ids=list(names), skips={t.id(): why for t, why in result.skipped}))


def python_run(output, archive, jobs, resume):
    _, names = discover()
    modules = Counter(n.split(".", 1)[0] for n in names)
    order = sorted(modules, key=lambda k: (not k.startswith("test_r19e"), -modules[k], k))
    if resume:
        # Schedule long-running native fixture generators first. The same
        # per-module logs and full discovery checks apply to a resumed run.
        order.sort(key=lambda k: ((output / (k + ".log")).exists(), not k.startswith("test_native")))
    print(len(order), "modules,", len(names), "tests", flush=True)

    def worker(name):
        # The first F8 sweep found a 1500 CLI error text regression. Always rerun
        # every throw module after that correction, including the prior passes.
        if resume and not name.startswith("test_root_throw") and (output / (name + ".json")).exists():
            return
        if resume and not name.startswith("test_root_throw") and (output / (name + ".log")).exists():
            raise ValueError("missing result from prior module " + name)
        run(output / (name + ".log"), sys.executable, "-B", __file__, "module", output,
            "--archive", archive, "--name", name)

    with ThreadPoolExecutor(max_workers=jobs) as pool:
        pending = [pool.submit(worker, name) for name in order]
    for job in pending:
        job.result()
    found, skipped = Counter(), {}
    for name in order:
        group = read(output / (name + ".json"))
        found.update(group["ids"])
        skipped.update(group["skips"])
    require(found == names and set(skipped) <= set(names), "module results differ from discovery")
    save(output / "inventory.json", names)
    save(output / "python.json", dict(total=len(names), passed=len(names)-len(skipped), skips=skipped, failures={}))


def outcomes(path):
    result = read(path / "python.json")
    names = read(path / "inventory.json")
    skips = result["skips"]
    require(not result["failures"] and all(v == 1 for v in names.values()) and set(skips) <= set(names)
            and result["passed"] + len(skips) == result["total"] == len(names), "Python counts")
    return {k: "Skipped" if k in skips else "Passed" for k in names}, skips


def tool_checks(output):
    folders = sorted(TOOLS.glob("R19C_*")) + [TOOLS / "R19E", TOOLS / "R19F"]
    results = {}
    for folder in folders:
        modules = list(folder.glob("test_*.py"))
        if not modules:
            continue
        log = output / (folder.name + ".log")
        run(log, sys.executable, "-B", "-m", "unittest", "discover", "-s", folder, "-p", "test_*.py")
        text = log.read_text(encoding="utf-8")
        count, = re.findall(r"^Ran (\d+) tests? in ", text, re.M)
        skips, = re.findall(r"^OK(?: \(skipped=(\d+)\))?$", text, re.M)
        results[folder.name] = dict(modules=len(modules), total=int(count), skipped=int(skips or 0))
    save(output / "tools.json", results)


def baseline(previous):
    windows = read(F7 / "windows.json")
    old = tests(previous / "final.trx")
    original, skips = outcomes(previous)
    require(fingerprint(sorted(old.items())) == windows["core"]["f7NamesAndCountsSha256"]
            and sum(old.values()) == windows["core"]["f7Passed"] == 6260, "F7 Core results")
    require(fingerprint(sorted(original.items())) == windows["importer"]["f7OutcomesSha256"]
            and fingerprint(skips) == windows["importer"]["skipReasonsSha256"]
            and len(original) == 717 and len(skips) == 47, "F7 importer results")
    for name in ("godot.log", "gd-debug.log"):
        build(previous / name)
    return old, original, skips


def matrix(out, previous):
    from batch_import_audit import compiler_fingerprint
    compiler = compiler_fingerprint()
    modes = {}
    for mode, count in read(F7 / "windows.json")["matrix"]["compiledByMode"].items():
        old = read(previous / "matrix-f7" / (mode + ".json"))
        new = read(out / "matrix-f8-final" / (mode + ".json"))
        published = read(ROOT / "docs/r19-e20-five-case" / (mode + "-receipt.json"))
        require(new.pop("compilerSha256") == compiler, "candidate compiler")
        old.pop("compilerSha256")
        require(old == new, "F7 matrix manifest or inputs")
        new.pop("manifestSha256")
        published.pop("compilerSha256")
        published.pop("manifestSha256")
        require(new == published and len(new["cases"]) == count and all(
            r["compileStatus"] == "incomplete" and not r["missingInputs"] and r["failureStage"] is None
            and not r["wholeSourceLinked"] and not r["releaseAccepted"]
            and sum(r["gapsByLayer"].values()) == r["gapCount"] > 0 for r in new["cases"]), mode)
        modes[mode] = dict(incomplete=count, sameE20FactsSha256=fingerprint(new),
                           gaps=[r["gapCount"] for r in new["cases"]])
    return dict(compilerSha256=compiler, modes=modes, fullyLinked=0, runtimeVerified=0, releaseAccepted=0)


def history(out, archive):
    out.mkdir(exist_ok=False)
    old = archive / "old"
    f7 = archive / "out/f7"
    native, _, cases, f3 = inputs(ROOT, old)
    require(profile_digest(ROOT) == read(ROOT / "docs/r19-root-throw-real/gates.json")["bothReplayChecks"][
        "profileSetSha256"], "Terry profile set changed")
    hashes = archived_bytes(archive)
    require(hashes["checkedFrames"] == dict(F3=5584, F4=24068, F5=392), "historical frames")
    require(read(old / "paired/sessions.json") == read(ROOT / "docs/r19-root-throw-import/sessions.json"),
            "wrong F5 archive")
    linked = out / "pair.json"
    fixtures = TOOLS / "R19RootThrowImport/fixtures"
    run(out / "compiler.log", sys.executable, "-B", "-m", "mugen_importer.root_throw", fixtures / "pair.json", linked)
    require(linked.read_text(encoding="utf-8") == (fixtures / "linked.json").read_text(encoding="utf-8"),
            "F5 link changed")
    run(out / "native.log", sys.executable, "-B", "tools/R19RootThrowContracts/Native/verify_contracts.py",
        "--published")

    def binary(project, name):
        # Execute the exact Core assembly from the full test run. Compilation
        # of each replay host is independent of the other application builds.
        path = artifacts(out.parent)
        tested = path / "bin/BattleCore.Tests/release/NewKOF.BattleCore.dll"
        require(tested.exists(), "run Core before history")
        run(out / (name + ".log"), "dotnet", "build", "tools/R19RootThrow" + project + "/Replay",
            "-c", "Release", "--artifacts-path", path, "-p:BuildProjectReferences=false")
        require(tested.read_bytes() == (path / "bin" / name / "release/NewKOF.BattleCore.dll").read_bytes(),
                "replay uses a different Core assembly")
        return path / "bin" / name / "release" / (name + ".dll")

    contract = binary("Contracts", "ContractReplay")
    live = binary("Live", "LiveReplay")
    pair = binary("Import", "PairReplay")
    image = os.environ["R19_REAL_PROGRAM"]
    commands = {
        "f3": (live, "verify", ROOT, old / "final-checkpoints"),
        "legacy": (contract, "legacy", ROOT, old / "final-checkpoints"),
        "f4": (contract, "verify", ROOT, old / "final38"),
        "f5": (pair, "verify", linked, ROOT / "docs/r19-root-throw-import/site.json", old / "paired"),
        "f6": (contract, "--image", image, "verify", ROOT, archive / "out/linked"),
        "wake": (contract, "--image", image, "wakeup", f7 / "wake"),
    }

    def replay(name):
        run(out / (name + ".log"), "dotnet", *commands[name])

    for name in commands:
        replay(name)
    check_logs(out, cases, f3)
    run(out / "f6-report.log", sys.executable, "-B", "tools/R19RootThrowReal/report.py",
        image, archive / "out/linked/sessions.json")
    lines = (out / "wake.log").read_text(encoding="utf-8-sig").splitlines()
    require(lines == (f7 / "final-wake.log").read_text(encoding="utf-8-sig").splitlines() and len(lines) == 39
            and lines[-1] == "wakeup 38 matches 25232 ticks, 52 throws, 14 repeat captures, 1612 slot ticks",
            "walk replay digest or totals changed")
    save(out / "history.json", dict(archive=hashes, sameTestAssembly=True, f4NativeTicksPerStream=native["frames"],
          f6VerifiedTicks=24068, f7Walk=read(F7 / "windows.json")["coreWalk"],
          f7WalkLogSha256=fingerprint(lines)))


def summary(out, f7):
    from old_graphs import CASES

    subprocess.run(["git", "merge-base", "--is-ancestor", BASE, "HEAD"], check=True)
    old_core, old_python, skips = baseline(f7)
    core = tests(out / "core.trx")
    snapshot = source_snapshot()
    require(snapshot == read(out / "hashes.json"), "candidate source changed after starting full Core")
    current, current_skips = outcomes(out)
    inventory = discover()[1]
    require(inventory == read(out / "inventory.json"), "test inventory changed")
    names, omitted = Counter(), {}
    for module in sorted({key.split(".")[0] for key in inventory}):
        entries = read(out / (module + ".json"))
        require((out / (module + ".log")).read_text(encoding="utf-8").rstrip().endswith("module passed"),
                "unfinished test module " + module)
        names.update(entries["ids"])
        omitted.update(entries["skips"])
    require(names == inventory and omitted == current_skips, "individual importer outcomes")
    additions = core - old_core
    require(not old_core - core and sum(additions.values()) == 17 and all(
        ".R19NormalThrowTests." in key for key in additions), "unexpected Core test delta")

    def diagnostics(log):
        return Counter(re.findall(r"[\w.]+\.cs\(\d+,\d+\): warning \w+:",
                                 log.read_text(encoding="utf-8-sig")))

    warnings = diagnostics(out / "core.log")
    require(not warnings - diagnostics(f7 / "core.log"), "new Core warning")
    require(old_python.items() <= current.items() and skips == current_skips
            and len(current)-len(old_python) >= 4 and all(key.startswith("test_root_throw_normal.")
            for key in current.keys()-old_python.keys()), "importer regression")
    extra = read(out / "tools.json")
    tool_totals = {k: sum(row[k] for row in extra.values()) for k in ("modules", "total", "skipped")}
    require(tool_totals == dict(modules=19, total=123, skipped=14), "unexpected additional R19 test counts")
    for mode in ("Debug", "Release"):
        build(out / (mode + ".log"))
    actual = read(out / "f7-native.json")
    reference = read(F7 / "windows.json")
    require(actual == reference["native"] and reference["firstUnprotectedTick"] == 375, "F7 native check")
    observer = (out / "observer.log").read_text(encoding="utf-8")
    require("Ran 8 tests" in observer and observer.rstrip().endswith("OK"), "observer tests")
    graphs = read(out / "graphs.json")
    require(graphs == read(ROOT / "docs/r19-root-throw-real/old-graphs.json"), "graph digests")
    return dict(
        base=BASE, baseMode="saved same-host F7 results", profileSetSha256=profile_digest(ROOT),
        managedSourceFiles=len(snapshot), managedSourceSha256=fingerprint(snapshot),
        core=dict(basePass=sum(old_core.values()), passed=sum(core.values()), failed=0, skipped=0,
                  added=sum(additions.values()), matchedExistingWarnings=sum(warnings.values()), newWarnings=0,
                  namesAndCountsSha256=fingerprint(sorted(core.items()))),
        importer=dict(baseTotal=len(old_python), total=len(current), passed=len(current)-len(skips),
                      failed=0, skipped=len(skips), added=len(current)-len(old_python),
                      outcomesSha256=fingerprint(sorted(current.items())), skipReasonsSha256=fingerprint(skips)),
        separateR19Tools=dict(**tool_totals, passed=tool_totals["total"]-tool_totals["skipped"], failed=0),
        godotCSharpBothModes=dict(errors=0, warnings=1, code="CS8602"),
        matrix=matrix(out, f7),
        history=read(out / "verified/history.json"),
        graphs=dict(cases=sum(x.get("cases", 0) for x in graphs.values()),
                    additionalRuntimeFiles=sum(len(graphs[k]["runtimeFiles"]) for k in CASES),
                    restored=sum(x.get("restored", 0) for x in graphs.values()), sha256=fingerprint(graphs)),
        f7NativeRechecked=dict(newEngineRun=False, totals=actual["totals"], firstUnprotectedTick=375,
                               observerTestsPassed=8, sameReceiptsSha256=fingerprint(actual)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("phase", choices=("baseline", "module", "python", "tools", "core", "matrix", "history",
                                          "graphs", "godot", "summary"))
    parser.add_argument("output", type=Path)
    parser.add_argument("--archive", type=Path, required=True, help="private root with old/, out/ and private/")
    parser.add_argument("--jobs", type=int, default=2)
    parser.add_argument("--resume-python", action="store_true", help="Reuse unaffected modules from this run")
    parser.add_argument("--name")
    args = parser.parse_args()
    output, archive = args.output.resolve(), args.archive.resolve()
    require(Path.cwd().resolve() == ROOT and output.drive.upper() == "D:" and not output.is_relative_to(ROOT)
            and archive.drive.upper() == "D:", "use a private D drive output and archive")
    output.mkdir(exist_ok=True, parents=True)
    f7 = archive / "out/f7"
    os.environ.update(R19_REAL_PROGRAM=str(f7 / "real.json"), R19_NORMAL_BIND_IMAGE=str(f7 / "normal.json"),
                      R19_ROOT_THROW_ARCHIVE=str(archive / "private/site/input.zip"),
                      PYTHONPATH=str(IMPORTER), DOTNET_PROCESSOR_COUNT="1" if args.phase == "history" else "2",
                      COMPlus_gcServer="0",
                      UseSharedCompilation="false")
    if args.phase in ("godot", "history", "graphs", "summary"):
        require(source_snapshot() == read(output / "hashes.json"), "source changed, rerun Core separately")
    if args.phase == "baseline":
        baseline(f7)
        run(output / "f7-native.json", sys.executable, "-B", "tools/R19RootThrowReal/Native/audit_wakeup.py",
            f7 / "wake", "--normal-image", f7 / "normal.json")
        require(read(output / "f7-native.json") == read(F7 / "windows.json")["native"], "F7 native pairs")
        run(output / "observer.log", sys.executable, "-B", "tools/R19RootThrowReal/Native/test_wakeup_probe.py")
    elif args.phase == "module":
        module_run(output, args.name)
    elif args.phase == "python":
        python_run(output, archive, args.jobs, args.resume_python)
    elif args.phase == "tools":
        tool_checks(output)
    elif args.phase == "core":
        require(Path(os.environ["R19_NORMAL_PROGRAM"]).is_file(), "missing normal-throw image")
        save(output / "hashes.json", source_snapshot())
        run(output / "core.log", "dotnet", "test", "tests/BattleCore.Tests", "-c", "Release",
            "--artifacts-path", artifacts(output), "--logger", "trx;LogFileName=core.trx",
            "--results-directory", output)
    elif args.phase == "matrix":
        run(output / "matrix.log", sys.executable, "-B", "tools/R19RootThrowLive/Gates/matrix.py",
            "audit", archive / "private/matrix", output / "matrix-f8-final")
        matrix(output, f7)
    elif args.phase == "history":
        history(output / "verified", archive)
    elif args.phase == "graphs":
        import old_graphs
        data = old_graphs.compare(ROOT, archive / "old/frozen", output / "archive-graphs")
        require(data == read(ROOT / "docs/r19-root-throw-real/old-graphs.json"), "graph replay changed")
        save(output / "graphs.json", data)
    elif args.phase == "godot":
        for mode in ("Debug", "Release"):
            log = output / (mode + ".log")
            run(log, "dotnet", "build", "NewKOF.csproj", "-c", mode, "--no-incremental")
            build(log)
    else:
        save(output / "summary.json", summary(output, f7))
    print(args.phase + " passed")


if __name__ == "__main__":
    main()
