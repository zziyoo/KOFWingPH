"""Self-authored movement-only fixture to exercise the physical boundary gate."""
import runpy
import subprocess
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
sample = runpy.run_path(str(root / "tools/SourceActionRunner/fixtures.py"))
out, engine = map(Path, sys.argv[1:])
out.mkdir(parents=True, exist_ok=True)
cmd = """[Command]
name = "backstep"
command = x
time = 1
[Statedef -1]
[State -1, backstep]
type = ChangeState
trigger1 = command = "backstep"
value = 200
"""
code = """[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[Statedef 200]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 200, authored backward movement]
type = PosAdd
trigger1 = time = 0
x = -8
"""
base = sample["BASE"].replace("xscale = 1.25", "xscale = 1").replace("yscale = .875", "yscale = 1")
archive = sample["archive"](out / "wall.zip", cmd=cmd, code=code, air=sample["EXTRA_AIR"], base=base)
subprocess.run([sys.executable, "-m", "mugen_importer.combat", "--archive", str(archive.resolve()),
    "--policy", str(root / "tests/fixtures/generic-import/policy.json"),
    "--source-domain", str(root / "tests/fixtures/whole-import/domain.json"), "--fighter-id", "Proof",
    "--visual-id", "proof", "--output", str((out / "products").resolve()),
    "--command-bank-engine", str(engine), "--command-bank-common", "--ordered-selection",
    "--ordered-negative", "--action-bank-engine", str(engine)], cwd=root / "tools/MugenImporter", check=True)
