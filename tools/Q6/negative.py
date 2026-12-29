"""Reproduce the mixed-controller failure and two later admission regressions in a disposable test build."""
import argparse
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[2]
BEFORE = "e596238f8ded49ebd6004f8f8aa9467b443a12d1"
TEST = Path("tests/BattleCore.Tests")
CORE = Path("core/BattleCore")


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def prepare(folder):
    # The archived candidate still has both recorder checks, but predates the
    # seven program-key and detached-controller fixes. Change only the recorder
    # checks for this negative control. Nothing in the checkout is rewritten.
    paths = [CORE, "tools/O2Replay/ReplayV29.cs", "scripts/SuperSparkCatalog.cs", "scripts/PlayerCameraMotion.cs",
             "scripts/Game/TrainingRecordings.cs", "scripts/Game/TrainingMeterHistory.cs",
             "docs/examples/R17EditorExample.fighter.json", "docs/r19-root-command-helper-source-birth/slice.json",
             "docs/clone-zero-import", "tools/CloneZero/State1000Route"]
    paths.extend(TEST / file for file in ("BattleCore.Tests.csproj", "R19CommandBirthTests.cs", "HiddenRuntime.cs",
                 "ReflectionHelperTests.cs", "ReflectionSourceTests.cs", "Fixtures/ReflectionSource.json", "Q6ControlTests.cs"))
    data = subprocess.check_output(["git", "archive", "--format=zip", BEFORE, "--",
                                    *(Path(p).as_posix() for p in paths)], cwd=ROOT)
    with zipfile.ZipFile(io.BytesIO(data)) as bundle:
        bundle.extractall(folder)
    for path, remove, replace in [("Simulation/BattleSimulation.cs", "(recordTargetAcquisitions || ", "("),
                         ("State/BattleState.cs", "TargetAcquisitions != null || ", "")]:
        source = folder / CORE / path
        text = source.read_text("utf-8")
        require(text.count(remove) == 1, "recorder admission changed")
        source.write_text(text.replace(remove, replace), "utf-8")
    # The two other theories require unrelated branch fixtures.
    probe = folder / TEST / "Q6ControlTests.cs"
    text = probe.read_text("utf-8")
    probe.write_text(text[:text.index("    [Theory]", text.index("Q6TargetState"))] + "}\n", "utf-8")
    shutil.copyfile(ROOT / TEST / "Q6AdmissionTests.cs", folder / TEST / "Q6AdmissionTests.cs")


def main(work):
    require(work.drive.upper() == "D:" and shutil.disk_usage(work.parent).free >= 3 * 1024**3, "D: reserve")
    work.mkdir()
    prepare(work)
    args = ["dotnet", "test", str(TEST), "-c", "Release", "-p:NuGetAudit=false", "--filter", "FullyQualifiedName~Q6",
            "--logger", "trx;LogFileName=control.trx", "--results-directory", str(work)]
    env = dict(os.environ, NEWKOF_HIDDEN_SEQUENCE=str(work.parent / "native/Hidden.json"))
    code = subprocess.run(args, cwd=work, env=env).returncode
    require(code == 1, "the negative control must fail")
    rows = ET.parse(work / "control.trx").findall(".//{*}UnitTestResult")
    require(len(rows) == 9 and all(r.attrib["outcome"] == "Failed" for r in rows), "unexpected tests or pass")
    report = dict(before=BEFORE, recorderChecksRemoved=2, borrowed={}, fingerprints=0, detached=0)
    for row in rows:
        name = row.attrib["testName"]
        message = row.findtext(".//{*}Message") or ""
        if "Q6TargetState" in name:
            count = re.search(r"Already borrowed, Q5 history = (\d+)\.", message)
            require(count, "expected ordinary archive while borrowed at step 38")
            report["borrowed"][name] = int(count[1])
        elif "OldCommandFingerprint" in name:
            require("Strings differ" in message, "expected program key drift")
            report["fingerprints"] += 1
        else:
            require("No exception was thrown" in message and "NotSupportedException" in message, "wrong rejection")
            report["detached"] += 1
    require((len(report["borrowed"]), report["fingerprints"], report["detached"]) == (2, 2, 5), "wrong controls")
    (work / "summary.json").write_text(json.dumps(report, indent=2, sort_keys=True) + "\n", "utf-8", newline="\n")
    print("Negative controls reproduced", report)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work", type=Path, required=True)
    main(parser.parse_args().work.resolve())
