"""Verify the private F9 candidate against the published and local F8 results."""
import argparse
from collections import Counter
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess
import sys

import verify_f8 as f8
from verify_f8 import ROOT, TOOLS, build, fingerprint, read, require, run, save, tests

BASE = "2c73f41c8a70a90a782658a65069aad4775c351e"
MATRIX = TOOLS / "R19RootThrowLive/Gates/matrix.py"


def pinned(name):
    return json.loads(subprocess.check_output(["git", "show", f"{BASE}:docs/r19-root-throw-real/{name}.json"]))


def baseline(previous):
    subprocess.run(["git", "merge-base", "--is-ancestor", BASE, "HEAD"], check=True)
    ref = pinned("gates8")
    before = tests(previous / "core.trx")
    require(ref == read(previous / "summary.json") and sum(before.values()) == ref["core"]["passed"] == 6277
            and fingerprint(sorted(before.items())) == ref["core"]["namesAndCountsSha256"]
            and fingerprint(read(previous / "hashes.json")) == ref["managedSourceSha256"], "wrong F8 evidence")
    require(f8.profile_digest(ROOT) == ref["profileSetSha256"], "different test profiles")
    # Reuse only the unmodified importer's full suite. Rediscover all tests and
    # cross-check each module's successful execution and skip reasons.
    paths = ("tools/MugenImporter", "tools/R19E")
    subprocess.run(["git", "diff", "--exit-code", "--quiet", BASE, "--", *paths], check=True)
    require(not subprocess.check_output(["git", "ls-files", "--others", "--exclude-standard", "--", *paths]),
            "new importer files, rerun importer")
    outcomes, skips = f8.outcomes(previous)
    inventory = f8.discover()[1]
    ids, omitted = Counter(), {}
    modules = {k.split(".", 1)[0] for k in inventory}
    for module in modules:
        row = read(previous / (module + ".json"))
        ids.update(row["ids"])
        omitted.update(row["skips"])
        require((previous / (module + ".log")).read_text(encoding="utf-8").rstrip().endswith("module passed"),
                "unfinished test module " + module)
    require(inventory == ids == read(previous / "inventory.json") and omitted == skips
            and fingerprint(sorted(outcomes.items())) == ref["importer"]["outcomesSha256"]
            and fingerprint(skips) == ref["importer"]["skipReasonsSha256"], "changed importer results")
    return ref, before, len(modules)


def matrix(out, previous):
    from batch_import_audit import compiler_fingerprint
    run(out / "compare.log", sys.executable, "-B", MATRIX, "compare", previous / "matrix-f8-final",
        out / "matrix-f9", out / "matrix.json")
    ref = pinned("gates8")["matrix"]
    require(ref["compilerSha256"] == compiler_fingerprint(), "compiler changed")
    result = read(out / "matrix.json")
    for mode, info in ref["modes"].items():
        rows = read(out / "matrix-f9" / (mode + ".json"))
        require(rows.pop("compilerSha256") == ref["compilerSha256"], "wrong compiler")
        rows.pop("manifestSha256")
        require(result["modes"][mode]["sameFullReceipt"] and fingerprint(rows) == info["sameE20FactsSha256"]
                and [r["gapCount"] for r in rows["cases"]] == info["gaps"], "matrix regression " + mode)
    return ref


def python_checks(out):
    f8.tool_checks(out)
    run(out / "throw.log", sys.executable, "-B", "-m", "unittest", "discover", "-s",
        f8.IMPORTER / "tests", "-p", "test_root_throw*.py", "-v")
    for name, script in (("wakeup", "test_wakeup_probe.py"), ("dash", "test_dash_boundary.py")):
        run(out / (name + ".log"), sys.executable, "-B", TOOLS / "R19RootThrowReal/Native" / script)


def normal_bytes(previous):
    # The Windows host writes indented JSON with CRLF and an LF terminator.
    # Git only retains LF. Pin the archived local bytes before comparing raw outputs.
    raw = (previous.parent / "all22/replay.json").read_bytes()
    require(raw.replace(b"\r\n", b"\n") == subprocess.check_output(
        ["git", "show", BASE + ":docs/r19-root-throw-real/normal-replay.json"]), "wrong local F8 replay")
    return raw


def replay(suite, work, archive):
    f8.history(suite / "verified", archive)
    rooms = [work / "native800/verified" / f"{case}-{seat}-0" for case in
             ("near", "ko", "wall", "inside", "outside", "air", "break", "clash", "early", "pursue", "low")
             for seat in (0, 1)]
    host = f8.artifacts(suite) / "bin/ContractReplay/release/ContractReplay.dll"
    output = suite / "verified/normal.json"
    run(suite / "verified/normal.log", "dotnet", host, "normal", os.environ["R19_NORMAL_PROGRAM"], output, *rooms)
    require(output.read_bytes() == normal_bytes(work / "out/settled"), "F8 replay bytes changed")


def diagnostics(log):
    return Counter(re.findall(r"[\w.]+\.cs\(\d+,\d+\): warning \w+:", log.read_text(encoding="utf-8-sig")))


def candidate(suite, samples):
    output = suite / "verified"
    artifacts = f8.artifacts(suite)
    host = artifacts / "bin/ContractReplay/release"
    # The evidence host may be built after the Core tests. Never replace
    # the tested Core library with a separately compiled version.
    run(output / "host.log", "dotnet", "build", "tools/R19RootThrowContracts/Replay",
        "-c", "Release", "--artifacts-path", artifacts, "-p:BuildProjectReferences=false")
    require((host / "NewKOF.BattleCore.dll").read_bytes() ==
            (artifacts / "bin/BattleCore.Tests/release/NewKOF.BattleCore.dll").read_bytes(),
            "wrong candidate assembly")
    run(output / "dash.log", "dotnet", host / "ContractReplay.dll", "--image", os.environ["R19_REAL_PROGRAM"],
        "dash", samples / "dash/tapes", output / "dash.json")
    run(output / "repeat.log", "dotnet", host / "ContractReplay.dll", "repeat", os.environ["R19_NORMAL_PROGRAM"],
        samples / "native", output / "repeat.json")
    candidate_counts(output)


def check_repeat(row):
    def edges(kind):
        return (e for e in row["edges"] if e[kind])

    # At the same tick of a new round HitID and both seats can be identical.
    # Match the independent clock edges before counting unique payments.
    seen = set()
    for s, h, p, own, release in zip(row["settlements"], edges("hit"), edges("payment"),
                                   edges("returned"), edges("release"), strict=True):
        identity = s["round"], row["issuer"], row["receiver"], s["contact"], s["hitId"]
        require(identity not in seen and s["hitId"] == 0 and s["debit"] == s["restored"], "repeat debit")
        seen.add(identity)
        require(h["round"] == p["round"] == own["round"] == release["round"] == s["round"]
                and h["tick"] == s["contact"] and h["owner"] == row["issuer"] and h["body"] == 820
                and h["time"] == 0 and p["time"] == 50 and p["tick"] == s["debit"]["Frame"]
                and p["tick"] < own["tick"] < release["tick"] and own["owner"] == row["receiver"]
                and own["body"] == 5100 and own["time"] == release["time"] == 1
                and release["body"] in (5120, 5150), "wrong ownership or receiver clock")
    require(len(seen) == row["hits"], "missing repeat payment")
    return len(seen)


def candidate_counts(output):
    summary = {}
    for group, key, count, ticks in (("dash", "matches", 8, 5268), ("repeat", "rows", 24, 9652)):
        full = (output / (group + ".json")).read_bytes().replace(b"\r\n", b"\n")
        shared = ROOT / "docs/r19-root-throw-real" / (group + "-replay.json")
        require(full == shared.read_bytes().replace(b"\r\n", b"\n"), "changed " + group + " receipt")
        rows = json.loads(full)[key]
        require(len(rows) == len({(r["name"], r["issuer"]) for r in rows}) == count
                and Counter(r["issuer"] for r in rows) == {0: count//2, 1: count//2}
                and sum(r["frames"] for r in rows) == ticks, "wrong " + group + " coverage")
        summary[group] = dict(cases=count, frames=ticks, lfSha256=sha256(full).hexdigest())
        if group == "repeat":
            summary[group]["checkedPayments"] = sum(check_repeat(r) for r in rows)
        else:
            for r in rows:
                for hit, debit, own, release in zip(r["contacts"], r["debits"], r["own"], r["releases"], strict=True):
                    require(hit < debit < own < release, "wrong dash settlement order")
            summary[group]["frozen"] = sum(r["frozen"] for r in rows)
            summary[group]["receiverClocks"] = sum(r["receiverClocks"] for r in rows)
    return summary


def summary(out, suite, previous):
    ref, before, modules = baseline(previous)
    after = tests(suite / "core.trx")
    delta = after - before
    added = {group: sum(n for k, n in delta.items() if "." + group + "." in k)
             for group in ("R19NormalPursuitTests", "R19DashThrowTests")}
    require(not before - after and sum(delta.values()) == 30
            and added == {"R19NormalPursuitTests": 18, "R19DashThrowTests": 12}, "changed test inventory")
    warnings = diagnostics(suite / "core.log")
    require(not warnings - diagnostics(previous / "core.log"), "new Core diagnostic")
    for mode in ("Debug", "Release"):
        build(suite / (mode + ".log"))
    for group, count in (("throw", 24), ("wakeup", 8), ("dash", 2)):
        log = (out / (group + ".log")).read_text(encoding="utf-8")
        require(f"Ran {count} tests in " in log and log.rstrip().endswith("\nOK"), group)
    require(read(previous / "tools.json") == read(out / "tools.json"), "separate tool tests")
    history = read(suite / "verified/history.json")
    require(history == ref["history"] and read(suite / "graphs.json") == pinned("old-graphs"), "changed history")
    normal = (suite / "verified/normal.json").read_bytes()
    require(normal == normal_bytes(previous), "normal replays")
    snapshot = f8.source_snapshot()
    require(snapshot == read(suite / "hashes.json"), "rerun Core after edits")
    return dict(base=BASE, managedSourceFiles=len(snapshot), managedSourceSha256=fingerprint(snapshot),
                core=dict(basePassed=sum(before.values()), added=sum(delta.values()), byClass=added, passed=sum(after.values()),
                          failed=0, skipped=0, existingWarnings=sum(warnings.values()), newWarnings=0,
                          namesAndCountsSha256=fingerprint(sorted(after.items()))),
                sameHostF8Importer=dict(modules=modules, total=ref["importer"]["total"],
                    skipped=ref["importer"]["skipped"], passed=ref["importer"]["passed"],
                    outcomesSha256=ref["importer"]["outcomesSha256"],
                    skipReasonsSha256=ref["importer"]["skipReasonsSha256"]),
                pythonRerun=dict(rootThrow=24, wakeup=8, dash=2, separateTools=ref["separateR19Tools"]),
                matrix=matrix(out, previous), godotCSharpBothModes=ref["godotCSharpBothModes"],
                history=history, earlyGraphs=ref["graphs"], normalF8=dict(full=12, refused=10,
                    identicalReceiptSha256=sha256(normal).hexdigest()), sameAssemblyF9=candidate_counts(suite / "verified"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("phase", choices=("baseline", "matrix", "python", "core", "history", "candidate",
                                          "graphs", "godot", "summary"))
    parser.add_argument("output", type=Path)
    parser.add_argument("--work", type=Path, required=True, help="private F8 directory")
    parser.add_argument("--archive", type=Path, required=True, help="private F6 directory")
    parser.add_argument("--samples", type=Path, help="private F9 directory with native, view and dash/tapes")
    args = parser.parse_args()
    work, archive, out = (p.resolve() for p in (args.work, args.archive, args.output))
    require(Path.cwd().resolve() == ROOT and not out.is_relative_to(ROOT)
            and all(p.drive.upper() == "D:" for p in (ROOT, work, archive, out)), "private D drive required")
    previous, suite = work / "out/settled", out / "f9-final"
    out.mkdir(parents=True, exist_ok=True)
    os.environ.update(R19_NORMAL_PROGRAM=str(work / "out/normal.json"), R19_DASH_ROOM=str(work / "dash"),
                      R19_REAL_PROGRAM=str(archive / "out/f7/real.json"),
                      R19_NORMAL_BIND_IMAGE=str(archive / "out/f7/normal.json"),
                      R19_ROOT_THROW_ARCHIVE=str(archive / "private/site/input.zip"),
                      PYTHONPATH=str(f8.IMPORTER), DOTNET_PROCESSOR_COUNT="1", COMPlus_gcServer="0",
                      UseSharedCompilation="false")
    if args.phase == "baseline":
        baseline(previous)
    elif args.phase == "matrix":
        run(out / "matrix.log", sys.executable, "-B", MATRIX, "audit", archive / "private/matrix", out / "matrix-f9")
        matrix(out, previous)
    elif args.phase == "python":
        python_checks(out)
    elif args.phase == "history":
        require(f8.source_snapshot() == read(suite / "hashes.json"), "rerun Core first")
        replay(suite, work, archive)
    elif args.phase == "candidate":
        samples = (args.samples or (work / "out/f9")).resolve()
        require(samples.drive.upper() == "D:" and f8.source_snapshot() == read(suite / "hashes.json"),
                "wrong sample drive or different Core source")
        candidate(suite, samples)
    elif args.phase == "summary":
        save(out / "summary.json", summary(out, suite, previous))
    else:
        subprocess.run([sys.executable, "-B", TOOLS / "R19RootThrowReal/verify_f8.py",
                        args.phase, suite, "--archive", archive], check=True)
    print(args.phase + " passed")


if __name__ == "__main__":
    main()
