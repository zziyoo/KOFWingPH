"""Controlled two-root idle helper lifecycle fixture; generated files stay private."""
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
[State -3, helper]
type = Helper
trigger1 = time = 1
trigger1 = !numhelper(8000)
id = 8000
name = "Test Logic"
stateno = 8000
helpertype = normal
keyctrl = 0
postype = p1
pos = 10,9
ownpal = 1
sprpriority = 1
pausemovetime = 2147483647
supermovetime = 2147483647
[State -3, full capacity skip invalid operand]
type = Helper
trigger1 = time = 1
trigger1 = command = "jab"
id = var(999)
stateno = 8000
helpertype = normal
keyctrl = 0
postype = p1
[State -3, own count]
type = VarSet
trigger1 = 1
var(14) = numhelper(8000)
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
[Statedef -2]
[State -2, local visual assertion]
type = AssertSpecial
trigger1 = !lose
flag = NoShadow
[State -2, earlier root visible]
type = VarSet
trigger1 = enemy(0),numexplod(73)>0
v = 10
value = 1
[State -2, other count]
type = VarSet
trigger1 = 1
var(15) = enemy(0),numhelper(8000)
[State -2, helper failure request]
type = VarSet
trigger1 = command = "jab"
trigger1 = facing = -1
v = 16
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
[Statedef 8000]
type = A
movetype = I
physics = N
anim = 9900
ctrl = 0
[State 8000, assert]
type = AssertSpecial
trigger1 = 1
flag = NoShadow
flag2 = Invisible
[State 8000, own register]
type = VarSet
trigger1 = time = 0
var(2) = parent,var(14)
[State 8000, side]
type = VarSet
trigger1 = time = 0
var(5) = teamside + numpartner
[State 8000, root register]
type = VarSet
trigger1 = time = 0
var(3) = root,power
[State 8000, publish]
type = ParentVarSet
trigger1 = 1
var(25) = var(2)
[State 8000, add]
type = ParentVarAdd
trigger1 = 1
var(25) = 3
[State 8000, float publish]
type = ParentVarSet
trigger1 = 1
fvar(8) = 0.25
[State 8000, float add]
type = ParentVarAdd
trigger1 = 1
fvar(8) = 0.5
[State 8000, float readback]
type = VarSet
trigger1 = 1
fvar(6) = parent,fvar(8)
[State 8000, own actor ID]
type = VarSet
trigger1 = 1
var(7) = id
[State 8000, self via helper redirect]
type = VarSet
trigger1 = 1
var(10) = helper(8000),var(2)
[State 8000, observed parent hit timer]
type = VarSet
trigger1 = 1
var(9) = root,hitover
[State 8000, own helper flag]
type = VarSet
trigger1 = 1
var(8) = ishelper
[State 8000, same-tick parent read]
type = VarSet
trigger1 = 1
var(4) = parent,var(25)
[State 8000, force later helper refusal]
type = Helper
trigger1 = parent,var(16) = 1
stateno = 8001
[State 8000, remove]
type = DestroySelf
trigger1 = time = 2
[State 8000, tail]
type = ParentVarAdd
trigger1 = 1
var(25) = 100
'''
air=q['EXTRA_AIR']+'\n[Begin Action 9900]\n0,0,0,0,2\n0,0,0,0,-1\n'
file=q['archive'](out/'pair.zip',cmd=cmd,code=code,air=air,author='Local test author')
subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(file.resolve()),'--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(ROOT/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine)],cwd=ROOT/'tools/MugenImporter',check=True)
