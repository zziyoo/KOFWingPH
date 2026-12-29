"""Run the two pending-header assertions on an exact D7 disposable worktree."""
import argparse
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

D7 = "f310b99a66b64ffe060019dc32ee454cb35b6c6c"
FILE = Path("tests/BattleCore.Tests/R19RootReversalTests.cs")


def verify(base):
    if not (base / ".git").is_file() or subprocess.check_output(
            ["git", "rev-parse", "HEAD"], cwd=base, text=True).strip() != D7:
        raise ValueError("Use a separate exact D7 worktree")
    subprocess.run(["git", "diff", "--quiet", "HEAD", "--", "core", "tests"], cwd=base, check=True)
    body = (Path(__file__).resolve().parents[3] / FILE).read_text("utf8")
    fixture, marker, _ = body.partition("    private static RootReversalPlan Original(")
    factory = "BattleSimulation.ForRootReversal(Original(seat))"
    if not marker or fixture.count(factory) != 1:
        raise ValueError("Review D8 test boundary")
    # Only replace the factory. Input, collisions, snapshots and assertions are identical.
    red = fixture.replace(factory, "new BattleSimulation(Duel(seat))") + "}\n"
    log = base / "build/reg/red.trx"
    log.parent.mkdir(parents=True, exist_ok=True)
    if log.exists():
        raise FileExistsError("Use a fresh red-test output directory")
    with (base / FILE).open("x", encoding="utf8") as f:
        f.write(red)
    try:
        result = subprocess.run(["dotnet", "test", str(FILE.parent), "-c", "Release", "-p:NuGetAudit=false",
                                 "-p:UseSharedCompilation=false", "--filter", "FullyQualifiedName~R19RootReversalTests",
                                 "--logger", "trx;LogFileName=red.trx", "--results-directory", str(log.parent)],
                                cwd=base)
    finally:
        (base / FILE).unlink()
    rows = ET.parse(log).findall(".//{*}UnitTestResult")
    if (result.returncode != 1 or len(rows) != 2 or
            {t.get("testName").split("(", 1)[-1] for t in rows} != {"seat: 0)", "seat: 1)"} or
            any(t.get("outcome") != "Failed" or t.findtext(".//{*}Message", "").strip() !=
                "Missing pending root after the verified collision" for t in rows)):
        raise ValueError("Expected exactly two post-collision assertion failures")
    print("Confirmed both D7 failures after a real reversal")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--baseline", required=True, type=Path)
    verify(p.parse_args().baseline.resolve())
