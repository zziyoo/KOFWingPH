"""Self-authored root diagnostic and raw constant test subject."""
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
name = "attack"
command = /a
time = 1
[Command]
name = "bad"
command = /y
time = 1
[Statedef -1]
[State -1, root attack]
type = ChangeState
triggerall = !ishelper
trigger1 = command = "attack"
value = 8100
[State -1, helper count]
type = VarAdd
triggerall = ishelper(8000)
trigger1 = random >= 0
v = 6
value = 1
[State -1, enemy live posture]
type = VarSet
triggerall = ishelper(8000)
trigger1 = EnemyNear(0),StateType = S
v = 11
value = EnemyNear(0),Time
[State -1, create nested]
type = Helper
triggerall = ishelper(8000)
trigger1 = !numhelper(8003)
id = 8003
stateno = 8003
postype = p1
pos = 7,3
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
[State -3, nonattacking A helper]
type = Helper
trigger1 = !numhelper(8004)
id = 8004
stateno = 8004
[Statedef -2]
[State -2, native execution order]
type = VarSet
trigger1 = 1
v = 15
value = var(14)
[State -2, original helper float]
type = VarSet
trigger1 = 1
fv = 30
value = helper(8000),fvar(7)
[State -2, escaped diagnostic]
type = DisplayToClipboard
trigger1 = 1
text = "attack=%d, rand=%d, float=%f,\\n"
params = (var(23) := const(data.attack)),random,(fvar(23) := .75)
[State -2, legacy identity]
type = VarSet
trigger1 = enemy,authorname != "\u0087H"
v = 34
value = 1
[State -2, native match limit]
type = VarSet
trigger1 = 1
v = 31
value = matchover
[State -2, peer current hit acceleration]
type = VarSet
trigger1 = 1
fv = 26
value = enemynear(0),gethitvar(yaccel)
[State -2, peer hit count]
type = VarSet
trigger1 = 1
v = 32
value = enemynear(0),gethitvar(hitcount)
[State -2, peer guarded]
type = VarSet
trigger1 = 1
v = 33
value = enemynear(0),gethitvar(guarded)
[State -2, raw defence]
type = VarSet
trigger1 = 1
v = 24
value = enemynear(0),const(data.defence)
[State -2, scale]
type = VarSet
trigger1 = 1
fv = 24
value = const(size.xscale)
[State -2, height]
type = VarSet
trigger1 = 1
fv = 25
value = enemynear(0),const(size.height)
[State -2, expression writes even when false]
type = Null
trigger1 = (var(28) := 0)
[State -2, float expression]
type = Null
trigger1 = (fvar(28) := 2.5)
[State -2, enemy native team]
type = VarSet
trigger1 = enemy,teammode = single
v = 26
value = 1
[State -2, enemy command]
type = VarSet
trigger1 = enemy,command = "jab"
v = 27
value = 1
[State -2, active native hit attribute]
type = VarSet
trigger1 = enemynear(0),hitdefattr = SCA,AT
v = 30
value = 1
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
[State 8000, protected slot]
type = NotHitBy
trigger1 = time = 0
value = SCA
time = 3
[State 8000, second slot]
type = HitBy
trigger1 = time = 1
value2 = S,NA
time = 1
[State 8000, presentation]
type = AssertSpecial
trigger1 = time = 0
flag = NoShadow
flag2 = Invisible
flag3 = NoBarDisplay
[State 8000, bind genuine]
type = BindToRoot
trigger1 = 1
pos = 10,5
[State 8000, positive win read]
type = VarSet
trigger1 = 1
v = 8
value = winko
[State 8000, real root alive and maximum life]
type = VarSet
trigger1 = root,alive
v = 10
value = root,lifemax
[State 8000, peer root time]
type = VarSet
trigger1 = 1
v = 9
value = enemy,time
[State 8000, own float]
type = VarSet
trigger1 = 1
fv = 7
value = time + 2.5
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
[Statedef 8003]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 8003, legacy empty positive slot]
type = HitBy
trigger1 = 1
value =
value2 =
[State 8003, attack distance]
type = AttackDist
trigger1 = 1
value = 0
[State 8003, direct missing element numeric comparison]
type = VarSet
trigger1 = AnimelemTime(9999) >= 0
trigger1 = 0 = AnimelemTime(9999)
v = 13
value = 9
[State 8003, direct missing element negative comparison]
type = VarSet
trigger1 = AnimelemTime(9999) < 0
v = 13
value = 99
[State 8003, legacy missing element comparison must not trigger]
type = VarSet
trigger1 = Animelem = 9999
v = 13
value = 88
[State 8003, legacy missing element other comparison]
type = VarSet
trigger1 = Animelem = 9999, >= 0
v = 13
value = 77
[State 8003, different parent and root]
type = VarSet
trigger1 = 1
v = 10
value = Parent,ID
[State 8003, root id]
type = VarSet
trigger1 = 1
v = 11
value = Root,ID
[State 8003, parent writes]
type = ParentVarAdd
trigger1 = time = 0
v = 12
value = 3
[State 8003, parent binding]
type = BindToParent
trigger1 = 1
pos = 4,2
[Statedef 8004]
type = S
movetype = A
physics = N
anim = 0
ctrl = 0
[State 8004, no contact distance]
type = AttackDist
trigger1 = 1
value = 0
[State 8004, native same-frame occupied slot]
type = DestroySelf
trigger1 = Root,Command = "back"
[State 8004, root write]
type = ParentVarAdd
trigger1 = 1
v = 14
value = 1
[Statedef 8100]
type = S
movetype = A
physics = N
anim = 0
ctrl = 0
[State 8100, attack]
type = HitDef
trigger1 = time = 0
attr = S, NT
damage = 25,0
hitflag = M
guardflag = M
'''
file=q['archive'](out/'pair.zip',cmd=cmd,code=code,air=q['EXTRA_AIR'],base=q["BASE"].replace("[Data]","[Data]\nattack = 81\ndefence = 127"),author='Local raw constant diagnostic test')
subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(file.resolve()),'--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(ROOT/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine)],cwd=ROOT/'tools/MugenImporter',check=True)
