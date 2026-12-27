"""Recheck F7/F8 first, then the private F9 captures, without launching a match or writing to the checkout."""
import argparse
from pathlib import Path
import json
import subprocess
import sys
import tempfile


NATIVE = Path(__file__).resolve().parent / "Native"
ROOT = NATIVE.parents[2]
DOCS = ROOT / "docs/r19-root-throw-real"


def audit(name, reference, *args):
    raw = subprocess.check_output([sys.executable, "-B", NATIVE/name, *args], cwd=ROOT)
    observed = json.loads(raw)
    if observed != reference:
        raise ValueError(f"changed native results in {name}")
    return raw


def read(name):
    return json.loads((DOCS/name).read_bytes())


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("work", type=Path, help="F8 private root")
    p.add_argument("archive", type=Path, help="F6 private root")
    p.add_argument("samples", type=Path, help="private F9 directory containing native and view")
    args = p.parse_args()
    work, archive, samples = (d.resolve() for d in (args.work, args.archive, args.samples))
    if any(d.drive.upper() != "D:" or d.is_relative_to(ROOT) for d in (work, archive, samples)):
        raise ValueError("expected private directories on D")
    f7 = archive / "out/f7"
    zip_file = archive / "private/site/input.zip"
    bindings = f7 / "normal.json"
    wake = f7 / "wake"
    original = read("../r19-root-throw-recovery-bind-schedule/windows.json")
    if original["firstUnprotectedTick"] != 375:
        raise ValueError("changed F7 slot boundary")
    facts = audit("audit_wakeup.py", original["native"], wake, "--normal-image", bindings)
    audit("audit800.py", read("normal-native.json"), work/"native800", archive/"native", zip_file, bindings)
    with tempfile.TemporaryDirectory(dir=samples) as tmp:
        baseline = Path(tmp)/"wake.json"
        baseline.write_bytes(facts)
        audit("dash_boundary.py", read("dash.json"), work/"dash", wake, baseline, zip_file)
    print("Rechecked F7 136 and F8 22 + 8 paired records", flush=True)
    subprocess.run([sys.executable, "-B", NATIVE/"repeat_test.py", samples/"native", zip_file,
                    work/"out/normal.json"], cwd=ROOT, check=True)
    audit("repeat_view.py", read("repeat-view.json"), samples/"view")
    print("F9 passed 24 paired records and four view controls")


if __name__ == "__main__":
    main()
