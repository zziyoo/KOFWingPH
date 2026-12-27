"""Supplement clean-checkout Core gates with identical local, generated fixture data."""
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import subprocess
import sys
from xml.etree import ElementTree

BASE = "5d502a0f89764ec1386a726a113fbcb8151d9657"
CANDIDATE = "7b0163ee3ecbc466edd1856289ea2461ac77804c"
DOCS = Path(__file__).resolve().parents[2] / "docs/r19-root-throw-contracts"
ROLES = ("baseline", "candidate")


def fingerprint(root, role):
    profile = root / role
    def git(*args):
        return subprocess.check_output(["git", *args], cwd=profile, encoding="utf-8").strip()
    if git("rev-parse", "HEAD") != (BASE if role == "baseline" else CANDIDATE) or git("status", "--porcelain"):
        raise ValueError("Expected clean detached profile checkout")
    build = Path("tests/BattleCore.Tests/bin/Release/net8.0")
    clean = root.parent / ("base" if role == "baseline" else "live")
    for assembly in ("BattleCore.Tests.dll", "NewKOF.BattleCore.dll"):
        if (clean / build / assembly).read_bytes() != (profile / build / assembly).read_bytes():
            raise ValueError(f"Test assembly changed in {role}")
    entries = {}
    names = git("ls-files", "--others", "--ignored", "--exclude-standard", "--", "data").splitlines()
    for name in names:
        rel = Path(name)
        if rel.is_absolute() or ".." in rel.parts or rel.suffix != ".json" or name in entries:
            raise ValueError("Unexpected profile file")
        entries[name] = sha256((profile / rel).read_bytes()).hexdigest()
    if len(entries) != 24:
        raise ValueError("Expected the same set of generated JSON fixtures")
    return sha256(json.dumps(entries, sort_keys=True).encode()).hexdigest()


def results(path):
    rows = ElementTree.parse(path).findall(".//{*}UnitTestResult")
    return Counter((r.attrib["testName"], r.attrib["outcome"]) for r in rows)


def check(work):
    root = work / "profiles"
    report = {"baseline": BASE, "candidateCore": CANDIDATE, "supplementalLocalFiles": 24,
              "sameAssembliesAsCleanRun": True}
    hashes = {fingerprint(root, role) for role in ROLES}
    if len(hashes) != 1:
        raise ValueError("Supplemental files differ")
    report["profileSetSha256"] = hashes.pop()
    for role in ROLES:
        clean = results(work / "gates/full" / role / "core.trx")
        complete = results(root / f"{role}-results/core.trx")
        expected = Counter()
        for (name, _), n in clean.items():
            expected[name, "Passed"] += n
        if not expected or expected != complete:
            raise ValueError(f"Unexpected changes with local data in {role}")
        report[role + "Tests"] = dict(
            passed=sum(complete.values()), failed=0,
            previouslyMissingData=sum(n for (_, outcome), n in clean.items() if outcome == "Failed"))
    (DOCS / "local-profiles.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(report)


if __name__ == "__main__":
    check(Path(sys.argv[1]))
