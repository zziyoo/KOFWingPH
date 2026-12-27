"""Same two seats against the unmodified D11 and D12 Release assemblies."""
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


D11 = "0caac4daee55f306abc0f2df338108e04e60872e"
TESTS = Path("tests/BattleCore.Tests")


def pair(base, folder):
    # Use the first test verbatim. Only the optional final constructor argument
    # changes. Keep the two normal layouts and all their tests untouched.
    tests = ROOT / TESTS
    name = "BattleCore.Tests.csproj"
    project = (tests / name).read_text("utf-8").split("<ProjectReference", 1)[0]
    project += """<Reference Include="NewKOF.BattleCore">
      <HintPath>$(CoreLibrary)</HintPath>
    </Reference>
  </ItemGroup>
</Project>
"""
    source = (tests / "R19CommandImpactTests.cs").read_text("utf-8")
    fixture = source[:source.index("    private static object Actor(")] + "}\n"
    fixture = fixture.replace('AppContext.BaseDirectory, "../../../../../docs"',
                              'Environment.GetEnvironmentVariable("IMPACT_DOCS")!')
    flag = ', enabled ? custom ?? Slice("impact", "impact") : null'
    require(fixture.count(flag) == 1 and "FirstSettlement" in fixture, "fixture changed")
    birth = (tests / "R19CommandBirthTests.cs").read_bytes()
    require(birth.replace(b"\r", b"") == (base / TESTS / "R19CommandBirthTests.cs").read_bytes().replace(b"\r", b""),
            "opening or input changed")
    folder.mkdir(parents=True)
    for key, root, enabled in [("d11", base, False), ("off", ROOT, False), ("on", ROOT, True)]:
        dst = folder / key
        dst.mkdir()
        dll = root / TESTS / "bin/Release/net8.0/NewKOF.BattleCore.dll"
        (dst / name).write_text(project, encoding="utf-8")
        (dst / "Birth.cs").write_bytes(birth)
        (dst / "Impact.cs").write_text(fixture if enabled else fixture.replace(flag, ""), encoding="utf-8")
        cmd = ["dotnet", "test", name, "-c", "Release", "-m:1", "-p:NuGetAudit=false",
               "-p:UseSharedCompilation=false", f"-p:CoreLibrary={dll}", "--filter",
               "FullyQualifiedName~R19CommandImpactTests.FirstSettlement", "--results-directory", str(dst),
               "--logger", "trx;LogFileName=pair.trx"]
        with (dst / "pair.log").open("wb") as log:
            code = subprocess.run(cmd, cwd=dst, stdout=log, stderr=subprocess.STDOUT,
                                  env=dict(os.environ, IMPACT_DOCS=str(ROOT / "docs"))).returncode
        require((dst / "bin/Release/net8.0" / dll.name).read_bytes() == dll.read_bytes(), "wrong assembly")
        rows = ET.parse(dst / "pair.trx").findall(".//{*}UnitTestResult")
        require(len(rows) == 2 and {r.get("testName").split("seat: ")[-1] for r in rows} == {"0)", "1)"}
                and code == int(not enabled), "wrong test inventory or exit")
        for row in rows:
            if enabled:
                require(row.get("outcome") == "Passed", "failed linked settlement")
            else:
                require(row.get("outcome") == "Failed" and
                        "Contact requires live damage" in row.findtext(".//{*}Message") and
                        "CommandShotPlan.Advance" in row.findtext(".//{*}StackTrace"), "unexpected rejection")
        print(key, len(rows), "accepted" if enabled else "blocked by the D11 contact gate", flush=True)


def compare(base, supplement):
    prior, errors = core(base)
    actual, current = core(ROOT)
    with (base / "docs/r19-e20-c2/core-failures.tsv").open(encoding="utf-8") as stream:
        causes = {row["testName"]: row["normalizedMessageAndProjectStackSha256"]
                  for row in csv.DictReader(stream, delimiter="\t", quoting=csv.QUOTE_NONE)}
    hashes = {n: hashlib.sha256((m+"\n"+s).encode()).hexdigest() for n, (m, s) in errors.items()}
    require(len(causes) == 100 and errors == current and causes == hashes, "new or changed failure")
    extra = actual - prior
    require(prior.total() == 6252 and not prior-actual and extra.total() == 13 and
            all(".R19CommandImpact" in name and status == "Passed" for name, status in extra),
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
        require(archives.is_dir() and not logs.exists() and os.environ.get("NEWKOF_D12_CAPTURE"),
                "fresh Python results folder, archives and D11 capture required")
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
                    a[1].total() == 60 and extra.total() == 10 and
                    all(n.startswith("test_command_impact_") for n in extra) and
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
    parser.add_argument("--matrices", type=Path, nargs=2, metavar=("D11", "D12"))
    args = parser.parse_args()
    base = args.base.resolve()
    require(subprocess.check_output(["git", "-C", base, "rev-parse", "HEAD"], text=True).strip() == D11,
            "wrong D11 worktree")
    require(not args.collect or args.python, "--collect requires --python")
    if args.python:
        python_results(base, args.python.resolve(), args.collect)
    elif args.pair:
        pair(base, args.pair.resolve())
    else:
        compare(base, args.supplement)
    if args.matrices:
        matrices(base, args.matrices)
