"""Same-host gates for the scoped contracts. Keep raw reports under the work directory."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[3]
BASE = "5d502a0f89764ec1386a726a113fbcb8151d9657"
OUTPUT = ROOT / "docs/r19-root-throw-contracts/gates"
sys.path.insert(0, str(ROOT / "tools/R19RootThrowLive/Gates"))
from matrix import MODES
from old_replays import CASES, products, compare
from verify import check, digest, godot, read, results


def save(name, value):
    OUTPUT.mkdir(parents=True, exist_ok=True)
    (OUTPUT / name).write_bytes((json.dumps({"baseline": BASE, **value}, indent=2) + "\n").encode())


def verify_base(base):
    check(subprocess.check_output(["git", "-C", base, "rev-parse", "HEAD"], text=True).strip() == BASE,
          "wrong baseline")
    subprocess.run(["git", "-C", ROOT, "merge-base", "--is-ancestor", BASE, "HEAD"], check=True)
    subprocess.run(["git", "-C", ROOT, "diff", "--quiet", BASE, "--", "tools/MugenImporter", "tools/R19E",
                    "tools/R19F", "tools/R19RootThrowLive/Gates", "docs/r19-e20-five-case"], check=True)


def baseline_replays(work, base):
    # The repository acceptance suite already tests the candidate with these flags.
    # Capture independently the old runtime files for each additional configuration.
    out = work / "old"
    out.mkdir(parents=True, exist_ok=False)
    for case, flags in CASES.items():
        folder = out / case
        gen = folder / "generated"
        project = "ComponentReplay" if case == "f34" else "RuntimeReplay"
        script = "component_acceptance.py" if case == "f34" else "runtime_acceptance.py"
        extra = ["--effects"] if case == "f34" else (["--full-combat"] if "--full-combat" in flags else [])
        env = dict(os.environ, PYTHONPATH=str(base / "tools/MugenImporter"))
        with (out / (case + ".log")).open("w", encoding="utf-8") as log:
            def run(command):
                subprocess.run(command, cwd=base, env=env, stdout=log, stderr=subprocess.STDOUT, check=True)
            run([sys.executable, "tools/R19F/" + script, *flags, "--out", str(folder)])
            before = products(gen)
            run(["dotnet", "run", "--project", "tools/R19F/" + project, "-c", "Release", "--", str(gen), *extra])
        names = [k for k, v in products(gen).items() if before.get(k) != v]
        check(names, "missing runtime output for " + case)
        (out / (case + ".json")).write_text(json.dumps(names), encoding="utf-8")
        print(case, len(names), "runtime files", flush=True)


def matrix(work, base):
    rows, hashes = [], {}
    for mode, count in MODES.items():
        a, b = [read(work / "matrix" / name / (mode + ".json")) for name in ("baseline", "candidate")]
        check(a == b, mode + " receipts changed")
        e20 = read(base / "docs/r19-e20-five-case" / (mode + "-receipt.json"))

        def facts(receipt):
            return {k: v for k, v in receipt.items() if k not in ("manifestSha256", "compilerSha256")}

        check(facts(a) == facts(e20) and len(a["cases"]) == count, "changed E20 results " + mode)
        hashes[mode] = digest(facts(a))
        for row in a["cases"]:
            check(row["status"] == "compiled" and row["compileStatus"] == "incomplete"
                  and row["archiveSha256"] == row["expectedArchiveSha256"]
                  and not row["missingInputs"] and row["failureStage"] is None
                  and not row["wholeSourceLinked"] and not row["releaseAccepted"], row["caseId"])
            rows.append(dict(mode=mode, caseId=row["caseId"], unchangedGaps=row["gapCount"],
                             gapsByLayer=row["gapsByLayer"]))
    check(len(rows) == 14, "incorrect five-case coverage")
    save("matrix.json", dict(compileOnly=True, incomplete=14, fullyLinked=0, runtimeVerified=0,
                             releaseAccepted=0, sameFullReceipts=True, sameE20FactsSha256=hashes, rows=rows))
    print("14/14 identical compiler receipts")


def final(work, base):
    folder = work / "full"
    suite = read(folder / "acceptance-summary.json")
    check(all(suite[k] for k in ("sameCoreFailures", "samePythonFailures", "samePythonSkips",
                                  "f27ReceiptEqual", "f10OutcomeEqual", "objectsPassed")), "acceptance flags")
    failures = read(folder / "failure-comparison.json")["core"]
    check(len(failures) == 100 and all(v["sameFailure"] for v in failures.values()), "changed failures")
    original, current = [results(folder / t / "core.trx") for t in ("baseline", "candidate")]
    check(sum(original.values()) == 6148 and not original - current, "changed or missing existing tests")
    added = current - original
    check(added and all(outcome == "Passed" for _, outcome in added), "new failures or absent new tests")
    f4 = {fixture: sum(n for (name, _), n in added.items() if "." + fixture + "." in name)
          for fixture in ("R19RootContractTests", "R19ThrowBoxFixtureTests")}
    check(f4 == {"R19RootContractTests": 33, "R19ThrowBoxFixtureTests": 23}, "missing F4 fixtures")
    projections = sum(n for (name, status), n in current.items() if ".R19RootThrowTests." in name and status == "Passed")
    settlements = sum(n for (name, status), n in current.items() if ".R19LiveSettlement" in name and status == "Passed")
    check((projections, settlements) == (24, 23), "changed root coverage")
    py = [read(folder / t / "python.json") for t in ("baseline", "candidate")]
    check(py[0] == py[1] and py[0]["total"] == 697, "changed Python suite")
    builds = [godot(folder / t / "godot-clean.log") for t in ("baseline", "candidate")]
    check(builds[0] == builds[1], "different Godot results")
    objects = results(folder / "objects/objects.trx")
    check(all(status == "Passed" for _, status in objects), "R19F regression")
    zips = read(folder / "exact-zips/exact-zip-receipt.json")["exactProductSets"]
    check(zips == 8, "ZIP product sets")
    matrix(work, base)
    save("summary.json", dict(counts=suite["counts"], additionalPassingTests=sum(added.values()),
                              historicalCoreOutcomesSha256=digest(sorted(original.items())),
                              sameHistoricalFailuresAndProjectStacks=len(failures),
                              sameFullStackCount=sum(v["sameFullStack"] for v in failures.values()),
                              equalPythonOutcomesSha256=digest(py[0]), sameGodotBuild=builds[0],
                              passingF2Tests=projections, passingF3Tests=settlements, passingF4Tests=f4,
                              passingR19FTests=sum(objects.values()), exactZipProductSets=zips,
                              sameF10Outcomes=True, sameF27Receipts=True,
                              sameRuntimeReceipts=suite["regressions"],
                              extendedReplayComparison=compare(work / "old", folder)))
    print(suite["counts"])


if __name__ == "__main__":
    commands = {"matrix": matrix, "old": baseline_replays, "final": final}
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("check", choices=commands)
    parser.add_argument("work", type=Path)
    parser.add_argument("base", type=Path)
    args = parser.parse_args()
    verify_base(args.base.resolve())
    commands[args.check](args.work.resolve(), args.base.resolve())
