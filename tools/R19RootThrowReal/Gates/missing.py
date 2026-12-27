"""Run the already built Core assembly against tracked files only."""
from pathlib import Path
import filecmp
import os
import shutil
import subprocess
import sys

from gate_paths import check_location

BASE = "fe06ff43c0ddc1232997a043577973b9e77e3759"
BIN = Path("tests/BattleCore.Tests/bin/Release/net8.0")


def stage(destination):
    checkout = Path.cwd()
    outputs = {"base": "diagnostic", "live": "diagnostic-live"}
    if (checkout.name not in outputs or
            destination != checkout.parent / "old" / outputs[checkout.name] / "tracked"):
        raise ValueError("unexpected checkout or diagnostic path")
    subprocess.run(["git", "merge-base", "--is-ancestor", BASE, "HEAD"], check=True)
    if checkout.name == "base" and subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip() != BASE:
        raise ValueError("wrong baseline")
    subprocess.run(["git", "diff", "--quiet", "HEAD", "--", "core", "tests", "data"], check=True)
    other = checkout.parent / "old/diagnostic/tracked"
    destination.mkdir(parents=True, exist_ok=False)
    raw = subprocess.check_output(["git", "ls-files", "-z"])
    for item in raw.decode("utf-8").split("\0"):
        if not item:
            continue
        source = Path(item)
        if source.is_absolute() or ".." in source.parts or not source.is_file():
            raise ValueError("unexpected tree entry")
        target = destination / source
        target.parent.mkdir(parents=True, exist_ok=True)
        # Only deduplicate static media against the private diagnostic copy.
        # No shared files with the actual checkout, data profiles or assemblies.
        copy = other / source
        if (checkout.name == "live" and source.suffix in (".png", ".mp3", ".wav", ".ttf")
                and copy.is_file() and filecmp.cmp(copy, source, shallow=False)):
            os.link(copy, target)
        else:
            shutil.copyfile(source, target)
    shutil.copytree(BIN, destination / BIN)
    for name in ("BattleCore.Tests.dll", "NewKOF.BattleCore.dll"):
        if (BIN / name).read_bytes() != (destination / BIN / name).read_bytes():
            raise ValueError("changed test assembly")


if __name__ == "__main__":
    dest = "old/diagnostic-live" if Path.cwd().name == "live" else "old/diagnostic"
    out = check_location(sys.argv[1], dest)
    clean = out / "tracked"
    stage(clean)
    env = dict(os.environ, PYTHONPATH=str(clean / "tools/MugenImporter"))
    with (out / "missing.log").open("w", encoding="utf-8") as stream:
        result = subprocess.run(["dotnet", "vstest", BIN / "BattleCore.Tests.dll",
                                 "--Logger:trx;LogFileName=missing.trx", "--ResultsDirectory:" + str(out)],
                                env=env, cwd=clean, stdout=stream, stderr=subprocess.STDOUT)
    if result.returncode not in (0, 1) or not (out / "missing.trx").is_file():
        raise ValueError("missing Core outcomes")
    print("Captured diagnostics. Verify individual failures against the paired test run.")
