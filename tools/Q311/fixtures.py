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
[Statedef -1]
[State -1, noop]
type = Null
trigger1 = 1
'''
code='''[Statedef -3]
[State -3, member]
type = Helper
trigger1 = !numhelper(8000)
id = 8000
stateno = 8000
postype = p1
[Statedef -2]
[State -2, noop]
type = Null
trigger1 = 1
[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[Statedef 8000]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 8000, count]
type = VarSet
trigger1 = 1
v = 1
value = numenemy
[State 8000, side]
type = VarSet
trigger1 = 1
v = 2
value = parent,teamside
[State 8000, mode]
type = VarSet
trigger1 = 1
v = 3
value = (parent,teammode = single)
[State 8000, win lose]
type = VarSet
trigger1 = parent,alive && !parent,win && !parent,lose
v = 4
value = 1
[State 8000, second enemy]
type = VarSet
trigger1 = numenemy = 2
trigger1 = enemy(1),life > 0
v = 5
value = 99
[State 8000, draw]
type = VarSet
trigger1 = 1
v = 6
value = parent,drawgame
[State 8000, parent write]
type = ParentVarSet
trigger1 = time = 0
fv = 38
value = 1
[State 8000, movement]
type = PosAdd
trigger1 = time = 0
x = -10
'''
file=q['archive'](out/'pair.zip',cmd=cmd,code=code,air=q['EXTRA_AIR'],base=q["BASE"].replace("[Data]","[Data]\nattack = 81\ndefence = 127"),author='Local raw constant diagnostic test')
subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(file.resolve()),'--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(ROOT/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine)],cwd=ROOT/'tools/MugenImporter',check=True)
