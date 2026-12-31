"""Small authored first-contact cases: hit, high/low guard, masks and priority."""
import runpy
import subprocess
import sys
from pathlib import Path
root = Path(__file__).resolve().parents[2]
sample = runpy.run_path(str(root / "tools/SourceActionRunner/fixtures.py"))
out, engine = map(Path, sys.argv[1:])
out.mkdir(parents=True, exist_ok=True)
cmd = """[Command]
name = "strike"
command = x
time = 1
[Command]
name = "highonly"
command = a
time = 1
[Command]
name = "borrowcommon"
command = b
time = 1
[Command]
name = "armor"
command = y
time = 1
[Command]
name = "guard"
command = /B
time = 1
[Command]
name = "lowguard"
command = /DB
time = 1
[Statedef -1]
[State -1, strike]
type = ChangeState
trigger1 = command = "strike"
value = 200
[State -1, high only]
type = ChangeState
trigger1 = command = "highonly"
value = 201
[State -1, borrowed common state]
type = ChangeState
trigger1 = command = "borrowcommon"
value = 202
[State -1, immune]
type = ChangeState
trigger1 = command = "armor"
value = 210
[State -1, crouch guard]
type = ChangeState
trigger1 = command = "lowguard"
value = 131
[State -1, stand guard]
type = ChangeState
trigger1 = command = "guard"
value = 130
"""
code = """[Statedef 0]
type = S
movetype = I
physics = N
anim = 900
ctrl = 1
[Statedef 130]
type = S
movetype = I
physics = N
anim = 901
ctrl = 1
[Statedef 131]
type = C
movetype = I
physics = N
anim = 902
ctrl = 1
[Statedef 210]
type = S
movetype = I
physics = N
anim = 900
ctrl = 0
[State 210, armor]
type = NotHitBy
trigger1 = 1
value = SCA
time = 1
"""
for state, flag in [(200, "MAF"), (201, "H"), (202, "MAF")]:
    code += f"""[Statedef {state}]
type = S
movetype = A
physics = N
anim = 903
ctrl = 0
[State {state}, actual hit]
type = HitDef
trigger1 = time = 0
attr = S,NA
damage = 100,5
guardflag = M
hitflag = {flag}
pausetime = 5,6
guard.pausetime = 4,3
ground.hittime = 15
ground.slidetime = 11
ground.velocity = -4,0
animtype = Medium
"""
    if state == 202:
        code += "p2getp1state = 1\n"
air = ""
for n in (900,901,902,903):
    top = -110 if n == 901 else -65 if n == 902 else -45
    air += f"[Begin Action {n}]\nClsn2Default: 1\nClsn2[0] = -16,{top},16,0\n"
    if n==903:
        air += "Clsn1Default: 1\nClsn1[0] = 5,-35,65,-5\n"
    air += "200,0,0,0,10\n"
base = sample["BASE"].replace("xscale = 1.25", "xscale = 1").replace("yscale = .875", "yscale = 1").replace("life = 1000", "life = 1200")
archive=sample["archive"](out/"contact.zip",cmd=cmd,code=code,air=air,base=base)
subprocess.run([sys.executable,"-m","mugen_importer.combat","--archive",str(archive.resolve()),
    "--policy",str(root/"tests/fixtures/generic-import/policy.json"),"--source-domain",str(root/"tests/fixtures/whole-import/domain.json"),
    "--fighter-id","Proof","--visual-id","proof","--output",str((out/"products").resolve()),
    "--command-bank-engine",str(engine),"--command-bank-common","--ordered-selection","--ordered-negative",
    "--action-bank-engine",str(engine)],cwd=root/"tools/MugenImporter",check=True)
