"""Same two seats against the unmodified D12 and D13 Release assemblies."""
import argparse
from collections import Counter
import csv
import hashlib
import os
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

from command_shot_regression import matrices, old_snapshots
from native import ROOT, require
from regression import core


D12 = "c2da00f763cdfc2e9eaaa07abccf0972b6a0c456"
TESTS = Path("tests/BattleCore.Tests")


def pair(base, folder):
    # Use the same 16 first-outcome cases. Only the optional final constructor argument
    # changes. Keep the two normal layouts and all their tests untouched.
    tests = ROOT / TESTS
    name = "BattleCore.Tests.csproj"
    project = (tests / name).read_text("utf-8").split("<ProjectReference", 1)[0]
    # Q3 links an offline-only source before its ProjectReference. This
    # isolated fixture needs only the test SDK, xUnit and the selected Core.
    project = "".join(line for line in project.splitlines(True) if 'Link="ReplayV29.cs"' not in line)
    project += """<Reference Include="NewKOF.BattleCore">
      <HintPath>$(CoreLibrary)</HintPath>
    </Reference>
  </ItemGroup>
</Project>
"""
    fixture = (tests / "R19CommandBranchTests.cs").read_text("utf-8")
    fixture = fixture.replace('AppContext.BaseDirectory, "../../../../../docs"',
                              'Environment.GetEnvironmentVariable("IMPACT_DOCS")!')
    flag = fixture[fixture.index(", branch: Near("):fixture.index(");", fixture.index(", branch: Near("))]
    require(fixture.count(flag) == 1 and "FirstOutcome" in fixture, "fixture changed")
    folder.mkdir(parents=True)
    for key, root, enabled in [("d12", base, False), ("off", ROOT, False), ("on", ROOT, True)]:
        dst = folder / key
        dst.mkdir()
        dll = root / TESTS / "bin/Release/net8.0/NewKOF.BattleCore.dll"
        (dst / name).write_text(project, encoding="utf-8")
        (dst / "Impact.cs").write_text(fixture if enabled else fixture.replace(flag, ""), encoding="utf-8")
        cmd = ["dotnet", "test", name, "-c", "Release", "-m:1", "-p:NuGetAudit=false",
               "-p:UseSharedCompilation=false", f"-p:CoreLibrary={dll}", "--filter",
               "FullyQualifiedName~R19CommandBranchTests.FirstOutcome", "--results-directory", str(dst),
               "--logger", "trx;LogFileName=pair.trx"]
        with (dst / "pair.log").open("wb") as log:
            code = subprocess.run(cmd, cwd=dst, stdout=log, stderr=subprocess.STDOUT,
                                  env=dict(os.environ, IMPACT_DOCS=str(ROOT / "docs"))).returncode
        require((dst / "bin/Release/net8.0" / dll.name).read_bytes() == dll.read_bytes(), "wrong assembly")
        rows = ET.parse(dst / "pair.trx").findall(".//{*}UnitTestResult")
        require(len(rows) == 16 and code == int(not enabled), "wrong test inventory or exit")
        cases = set()
        for row in rows:
            title = row.get("testName")
            cases.add(title)
            if enabled:
                require(row.get("outcome") == "Passed", "failed linked settlement")
            else:
                gate = ("RootBank..ctor" if "near" in title else
                        "RootAction..ctor" if "miss" in title else "CommandImpactPlan.RequireRound")
                require(row.get("outcome") == "Failed" and "NotSupportedException" in row.findtext(".//{*}Message")
                        and gate in row.findtext(".//{*}StackTrace"), f"unexpected rejection in {title}")
        require(len(cases) == 16 and (key == "d12" or cases == baseline), "changed fixture cases")
        baseline = cases
        print(key, len(rows), "accepted" if enabled else "blocked by the D12 gates", flush=True)


def compare(base, supplement):
    prior, errors = core(base)
    actual, current = core(ROOT)
    with (base / "docs/r19-e20-c2/core-failures.tsv").open(encoding="utf-8") as stream:
        causes = {row["testName"]: row["normalizedMessageAndProjectStackSha256"]
                  for row in csv.DictReader(stream, delimiter="\t", quoting=csv.QUOTE_NONE)}
    hashes = {n: hashlib.sha256((m+"\n"+s).encode()).hexdigest() for n, (m, s) in errors.items()}
    require(len(causes) == 100 and errors == current and causes == hashes, "new or changed failure")
    extra = actual - prior
    require(prior.total() == 6265 and not prior-actual and extra.total() == 62 and
            all((".R19CommandBranch" in name or ".R19CommandProjectileTail" in name) and status == "Passed" for name, status in extra),
            "missing or failing test")
    if supplement:
        def passed(root):
            rows = ET.parse(root / "build/reg/supp.trx").findall(".//{*}UnitTestResult")
            names = Counter(row.get("testName") for row in rows if row.get("outcome") == "Passed")
            require(names.total() == len(rows) == 183 and set(causes) <= set(names), "missing supplement")
            return names

        require(passed(base) == passed(ROOT), "different supplement")
        print("183 supplemental passes cover all 100 historical names")
    old_snapshots(base, ROOT)


def python_results(base, logs, archives):
    import command_shot_python as audit

    jobs = audit.suites(ROOT)
    require(jobs == audit.suites(base), "unexpected test modules")
    if archives:
        require(archives.is_dir() and not logs.exists() and os.environ.get("NEWKOF_D12_CAPTURE")
                and os.environ.get("NEWKOF_D13_NATIVE"),
                "fresh Python results folder, archives and D11/D12 captures required")
        for tree in (base, ROOT):
            require(not logs.is_relative_to(tree) or logs.is_relative_to(tree / "build"), "use private logs")
        for tree, tag in ((base, "base"), (ROOT, "next")):
            audit.capture(tree, logs / tag, archives.resolve(), jobs)
    old = audit.existing(base, logs / "base", jobs)
    new = audit.existing(ROOT, logs / "next", jobs)
    audit.historical(old)
    audit.historical(new)
    for key, a in old.items():
        b = new[key]
        if key == "R19E":
            extra = b[1] - a[1]
            require(a[1] == a[2] == a[3] and b[1] == b[2] == b[3] == a[1] + extra and
                    a[1].total() == 70 and extra.total() == 5 and
                    all(n.startswith("test_command_branch_") for n in extra) and
                    not any(a[4:] + b[4:]), "missing or failed authorized tests")
        else:
            require(a == b, f"changed tests, skips or exceptions in {key}")
    for label, accept in (("R19E", lambda d: d == audit.AUDITS), ("Importer", lambda d: d == audit.IMPORTER),
                          ("Other", lambda d: d not in (audit.AUDITS, audit.IMPORTER))):
        results = [row for row in new.values() if accept(row[0])]
        print(label, "discovered, started, passed", *(sum(row[i].total() for row in results) for i in (1, 2, 3)),
              "skips", sum(len(row[4]) for row in results), "errors", sum(len(row[5]) for row in results))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("--python", type=Path, help="compare two module-level Python result directories")
    parser.add_argument("--collect", type=Path, metavar="ARCHIVES", help="run Python suites before comparing")
    parser.add_argument("--supplement", action="store_true", help="also verify both isolated supp.trx files")
    parser.add_argument("--pair", type=Path, help="use a fresh private folder to test all three bindings")
    parser.add_argument("--matrices", type=Path, nargs=2, metavar=("D12", "D13"))
    args = parser.parse_args()
    base = args.base.resolve()
    require(subprocess.check_output(["git", "-C", base, "rev-parse", "HEAD"], text=True).strip() == D12,
            "wrong D12 worktree")
    require(not args.collect or args.python, "--collect requires --python")
    if args.python:
        python_results(base, args.python.resolve(), args.collect)
    elif args.pair:
        pair(base, args.pair.resolve())
    else:
        compare(base, args.supplement)
    if args.matrices:
        matrices(base, args.matrices)
