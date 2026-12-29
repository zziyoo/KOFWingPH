"""Join local paired runs without publishing archives, installation paths or raw checkpoints."""
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import re
import subprocess
import sys
from xml.etree import ElementTree

from legacy import BASE, profile_digest, read, require

ROOT = Path(__file__).resolve().parents[3]
DOCS = ROOT / "docs/r19-root-throw-import"
CORE = "ce368ed69f7379e5be3e832eb068866e470cffcd"


def digest(value):
    return sha256(json.dumps(value, sort_keys=True).encode()).hexdigest()


def matrix(work):
    receipts = {}
    published = read(ROOT / "docs/r19-root-throw-contracts/gates/matrix.json")
    for mode, count in [("standard", 5), ("ordered", 5), ("neutral", 4)]:
        a, b = [read(work / "out/matrix" / tag / (mode + ".json")) for tag in ("base", "live")]
        compilers = [r.pop("compilerSha256") for r in (a, b)]
        require(a == b, "matrix result or manifest changed")
        rows = a["cases"]
        require(len(rows) == count and all(
            r["status"] == "compiled" and r["compileStatus"] == "incomplete" and
            r["expectedArchiveSha256"] == r["archiveSha256"] and not r["missingInputs"] and
            not r["wholeSourceLinked"] and not r["releaseAccepted"] for r in rows), mode)
        a.pop("manifestSha256")
        facts = digest(a)
        require(facts == published["sameE20FactsSha256"][mode], "E20 observations changed")
        receipts[mode] = dict(count=count, sameE20FactsSha256=facts, baselineCompiler=compilers[0],
                              candidateCompiler=compilers[1], totals=a["totals"])
    return receipts


def tests(file):
    rows = ElementTree.parse(file).findall(".//{*}UnitTestResult")
    require(all(r.attrib["outcome"] == "Passed" for r in rows), "Core has non-passing results")
    return Counter(r.attrib["testName"] for r in rows)


def build(path):
    logs = path.read_text(encoding="utf-8-sig")
    require("Build succeeded." in logs and "0 Error(s)" in logs and "1 Warning(s)" in logs and
            "BattleSimulation.SourceObjects.cs(152,75): warning CS8602" in logs, "Godot build changed")
    require(set(re.findall(r"warning (\w+):", logs)) == {"CS8602"}, "new build warning")


def check(work):
    base = work / "base"
    require(subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=base, text=True).strip() == BASE,
            "wrong base")
    subprocess.run(["git", "diff", "--exit-code", CORE, "--", "core", "tests", "tools/MugenImporter"],
                   cwd=ROOT, check=True)
    require(profile_digest(base) == profile_digest(ROOT), "different test profiles")
    old, new = work / "old/base", work / "out"
    before, after = tests(old / "core.trx"), tests(new / "core.trx")
    extra = after - before
    require(not before - after and sum(before.values()) == 6204 and sum(extra.values()) == 24 and
            all(".R19ImportedThrowTests." in name for name in extra), "Core inventory changed")
    build(old / "godot.log")
    build(work / "logs/godot.log")
    report = dict(baseline=BASE, candidateCore=CORE, profiles=24,
                  core=dict(baselinePass=sum(before.values()), candidatePass=sum(after.values()),
                            sameOldTestNamesAndCountsSha256=digest(sorted(before.items())),
                            additionalPassingTests=sum(extra.values())),
                  godotBoth=dict(errors=0, warnings=1, code="CS8602"), matrix=matrix(work))
    replay = read(DOCS / "sessions.json")
    cases = replay["matches"]
    require(read(work / "out/paired/sessions.json") == replay and
            replay["siteSha256"] == read(DOCS / "site.json")["siteSha256"], "wrong linked evidence")
    report["newReplays"] = dict(matches=len(cases), **{k: sum(m[k] for m in cases)
                                                    for k in ("frames", "hits", "payments", "releases")})
    k2 = read(DOCS / "k2.json")
    require(k2 == read(work / "k2work/k2.json") and len(k2["f5Receipts"]) == report["newReplays"]["payments"],
            "K2 receipt mismatch")
    report["k2"] = dict(revision=k2["k2"], matchedReceipts=len(k2["f5Receipts"]),
                        adaptedRows=len(k2["probeAdapted"]), separateTimelines=len(k2["k2Simulation"]))
    print("Core, both builds, five-case observations, linked and K2 receipts match")
    a, b = [read(p / "python.json") for p in (old, new)]
    require(a["total"] == 697 and b["total"] == a["total"] + 11 and a["skips"] == b["skips"]
            and not a["failures"] and not b["failures"] and b["passed"] == a["passed"] + 11,
            "Python regression or missing tests")
    report["python"] = dict(baselinePass=a["passed"], candidatePass=b["passed"], sameSkips=len(a["skips"]),
                            skipReasonsSha256=digest(a["skips"]), failures=0)
    (DOCS / "acceptance.json").write_bytes((json.dumps(report, indent=2) + "\n").encode())
    print(report["python"])


if __name__ == "__main__":
    check(Path(sys.argv[1]).resolve())
