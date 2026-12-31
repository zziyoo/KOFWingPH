"""Self-authored Member helper and native subject fact fixture."""
import runpy,sys,subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
q=runpy.run_path(str(ROOT/'tools/SourceActionRunner/fixtures.py'))
out,engine=map(Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)


cmd='''[Command]
name = "jab"
command = /x
time = 1
[Command]
name = "bad"
command = /y
time = 1
[Command]
name = "override"
command = /a
time = 1
[Statedef -1]
[State -1, late refusal]
type = TargetLifeAdd
trigger1 = command = "bad"
value = 1
[State -1, transfer evidence]
type = ChangeState
trigger1 = command = "jab"
value = 200
[State -1, explicit override]
type = ChangeState
trigger1 = command = "override"
value = 201
'''
code='''[Statedef -3]
[State -3, sound random]
type = PlaySnd
trigger1 = 1
value = S7, random%2
channel=0
lowpriority=0
[State -3, subsequent random]
type = VarSet
trigger1 = 1
v = 11
value = random
[Statedef -2]
[State -2, second sound]
type = PlaySnd
trigger1 = 1
value = F2, (var(12):=random%3)
channel=-1
[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[Statedef 200]
type = S
movetype = A
physics = N
anim = 0
ctrl = 0
[State 200, borrowed receiver metadata]
type = HitDef
trigger1 = time = 0
attr = S,NA
animtype = HEARD
p2stateno = 231
p2facing = 1
damage = 20,0
[Statedef 201]
type = S
movetype = A
physics = N
anim = 0
ctrl = 0
[State 201, explicit owner override]
type = HitDef
trigger1 = time = 0
attr = S,NA
animtype = Hard
p2stateno = 232
p2getp1state = 0
damage = 20,0
'''
file=q['archive'](out/'pair.zip',cmd=cmd,code=code,air=q['EXTRA_AIR'],base=q["BASE"].replace("[Data]","[Data]\nattack = 81\ndefence = 127"),author='Local raw constant diagnostic test')
subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(file.resolve()),'--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(ROOT/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine)],cwd=ROOT/'tools/MugenImporter',check=True)
