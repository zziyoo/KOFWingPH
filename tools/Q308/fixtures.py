"""Self-authored command-helper test subject."""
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
name = "back"
command = /B
time = 1
[Command]
name = "switch"
command = /z
time = 1
[Command]
name = "bad"
command = /y
time = 1
[Statedef -1]
[State -1, helper count]
type = VarAdd
triggerall = ishelper
trigger1 = random >= 0
v = 6
value = 1
[State -1, genuine selected action]
type = ChangeState
triggerall = ishelper
trigger1 = command = "switch"
value = 8002
[State -1, invalid selected action]
type = ChangeState
triggerall = ishelper
trigger1 = command = "bad"
value = 9999
'''
code='''[Statedef -3]
[State -3, initial expression cell]
type = VarSet
trigger1 = 1
v = 28
value = 33
[State -3, helper]
type = Helper
trigger1 = !numhelper(8000)
id = 8000
stateno = 8000
keyctrl = 1
facing = -1
postype = p1
[State -3, screen helper]
type = Helper
trigger1 = !numhelper(8001)
id = 8001
stateno = 8001
postype = left
pos = 5,-9999
[Statedef -2]
[State -2, expression writes even when false]
type = Null
trigger1 = (var(28) := 0)
[State -2, float expression]
type = Null
trigger1 = (fvar(28) := 2.5)
[State -2, native idle hit attribute]
type = VarSet
trigger1 = enemynear(0),hitdefattr != SCA,AT
v = 29
value = 1
[State -2, own and peer gravity]
type = VarSet
trigger1 = 1
fv = 20
value = const(movement.yaccel) + (enemynear(0),const(movement.yaccel))
[State -2, peer hit timer]
type = VarSet
trigger1 = 1
v = 22
value = enemynear(0),gethitvar(hittime)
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
[State 8000, own command]
type = VarSet
trigger1 = 1
v = 2
value = command = "jab"
[State 8000, root command]
type = VarSet
trigger1 = 1
v = 3
value = Root,Command = "jab"
[State 8000, root palette]
type = VarSet
trigger1 = 1
v = 4
value = Root,PalNo
[State 8000, root world position]
type = VarSet
trigger1 = 1
fv = 3
value = Root,pos X
[State 8000, own direction]
type = VarSet
trigger1 = 1
v = 5
value = command = "back"
[Statedef 8001]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[Statedef 8002]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 8002, first action]
type = VarSet
trigger1 = time = 0
v = 7
value = 99
'''
file=q['archive'](out/'pair.zip',cmd=cmd,code=code,air=q['EXTRA_AIR'],author='Local command helper test')
subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(file.resolve()),'--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(ROOT/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine)],cwd=ROOT/'tools/MugenImporter',check=True)
