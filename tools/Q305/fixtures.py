"""Controlled two-root multiplier and effect modification fixture; generated files stay private."""
import runpy,sys,subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
q=runpy.run_path(str(ROOT/'tools/SourceActionRunner/fixtures.py'))
out,engine=map(Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)
cmd='''[Command]
name = "jab"
command = x
time = 1
[Command]
name = "bad"
command = y
time = 1
[Statedef -1]
[State -1, refused body]
type = ChangeState
trigger1 = command = "bad"
value = 74
'''
code='''[Statedef -3]
[State -3, shared random]
type = VarSet
trigger1 = 1
v = 20
value = random
[State -3, finite]
type = Explod
trigger1 = !numexplod(73)
anim = 401
id = 73
postype = left
pos = 10,20
bindtime = -1
ignorehitpause = 0
[State -3, terminal]
type = Explod
trigger1 = !numexplod(74)
anim = 9900
id = 74
postype = p1
pos = 5,-9
bindtime = -1
removetime = -2
ignorehitpause = 1
[State -3, attack factor]
type = AttackMulSet
trigger1 = facing = 1
value = 0.5
[Statedef -2]
[State -2, update factor]
type = AttackMulSet
trigger1 = command = "jab"
value = 1.25
[State -2, scale own terminal on creation]
type = ModifyExplod
trigger1 = facing = 1
id = 74
scale = (power%1000)/1000.0,1
ignorehitpause = 1
[State -2, scale previously owned terminal]
type = ModifyExplod
trigger1 = command = "jab"
id = 74
scale = 0.75,0.5
[State -2, absent selector must not evaluate unknown operand]
type = ModifyExplod
trigger1 = 1
id = 888
scale = fvar(999),1
[State -2, earlier root visible]
type = VarSet
trigger1 = enemy(0),numexplod(73)>0
v = 10
value = 1
[State -2, clear finite]
type = RemoveExplod
trigger1 = command = "jab"
id = 73
[State -2, known native facts]
type = VarSet
triggerall = roundno = 2
trigger1 = animelemtime(99) = 0
v = 11
value = const(data.life)
[State -2, legacy element does not compare as zero]
type = VarSet
trigger1 = AnimElem = 99, = 0
v = 12
value = 1
[State -2, undefined interval]
type = VarSet
trigger1 = animelemtime(99) != [1,9]
v = 13
value = 1
[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[Statedef 74]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
[State 74, unsupported]
type = Helper
trigger1 = 1
stateno = 900
'''
air=q['EXTRA_AIR']+'\n[Begin Action 9900]\n0,0,0,0,2\n0,0,0,0,-1\n'
file=q['archive'](out/'pair.zip',cmd=cmd,code=code,air=air,author='Local test author')
subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(file.resolve()),'--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(ROOT/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine)],cwd=ROOT/'tools/MugenImporter',check=True)
