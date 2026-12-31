"""Synthetic source input to verify shared float register ordering."""
import runpy,sys,subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
q=runpy.run_path(str(ROOT/'tools/Q296/fixtures.py'))
cmd=q['CMD'].replace('[State -1, ordered write]', '''[State -1, float add]
type = VarAdd
triggerall = command = "jab"
trigger1 = fvar(4) = 1.75
fv = 4
value = 0.5
[State -1, ordered write]''').replace('trigger1 = var(3) = 8','trigger1 = var(3) = 8\ntrigger1 = fvar(4) = 2.25')
code=q['CODE'].replace('[Statedef -2]','''[State -3, float set]
type = VarSet
triggerall = roundsexisted = 0
trigger1 = teammode = single
fvar(4) = 1.25
[Statedef -2]''').replace('[Statedef 0]','''[State -2, float add]
type = VarAdd
trigger1 = fvar(4) = 1.25
fvar(4) = 0.5
[Statedef 0]''').replace('[Statedef 74]','''[State 73, float positive]
type = VarAdd
trigger1 = Time = 0
trigger1 = fvar(4) = 2.25
fv = 4
value = 0.125
[Statedef 74]''')
out,engine=map(Path,sys.argv[1:3]);out.mkdir(parents=True,exist_ok=True)
if '--effects' in sys.argv: sys.argv.append('--redirects')
if '--redirects' in sys.argv: sys.argv.append('--rootfacts')
if '--rootfacts' in sys.argv: sys.argv.append('--damage')
labels='--labels' in sys.argv or '--ids' in sys.argv or '--damage' in sys.argv
if labels:
    code=code.replace('[State -2, adds second]',"""[State -2, debug receipt]
type = DisplayToClipboard
trigger1 = 1
text = "float=%f, vx=%f, rand=%d"
params = fvar(4),enemynear,vel X*20,random
[State -2, adds second]""")
    code=code.replace('trigger1 = teammode = single','triggerall = enemy(0),name = "local action sample"\ntriggerall = enemy(0),authorname = "LOCAL TEST AUTHOR"\ntriggerall = p2name = "local action sample"\ntriggerall = numpartner = 0\ntrigger1 = teammode = single')
if '--ids' in sys.argv or '--damage' in sys.argv:
    code=code.replace('[State -2, adds second]',"""[State -2, local flags]
type = AssertSpecial
trigger1 = command = \"jab\"
flag = NoAirGuard
flag2 = NoJuggleCheck
[State -2, adds second]""")
    code=code.replace('trigger1 = teammode = single','triggerall = id = 17\ntriggerall = enemy(0),id = 64\ntriggerall = numtarget(73) = 0\ntrigger1 = teammode = single')
    code=code.replace('[Statedef 73]',"""[State 0, local residual history reset]
type = AfterImage
trigger1 = Time = 0
time = 1
[Statedef 73]""")
    code=code.replace('trigger1 = Time = 0\ntrigger1 = random >= 0\nv = 3','trigger1 = Time = 0\ntrigger1 = id = 17\ntrigger1 = random >= 0\nv = 3')
if '--damage' in sys.argv:
    code=code.replace('[Statedef -2]',"""[State -3, known invalid legacy AIR element]
type = VarSet
triggerall = enemy(0),backedgedist = 90
triggerall = enemy(0),frontedgedist = 230
trigger1 = AnimElem = 100, >= 0
v = 52
value = 99
[Statedef -2]""")
    code=code.replace('[Statedef -2]',"""[State -3, legacy defense]
type = DefenceMulSet
trigger1 = 1
value = 0.5
[Statedef -2]""")
    code=code.replace('[Statedef 0]',"""[State -2, RNG range]
type = VarRandom
trigger1 = command = "jab"
v = 50
range = 95,105
[State -2, owned sound stop]
type = StopSnd
trigger1 = command = "jab"
channel = 28
[State -2, defence override]
type = DefenceMulSet
trigger1 = command = "jab"
value = 0.8
multype = 1
onhit = 0
[Statedef 0]""")
    code=code.replace('[Statedef 74]',"""[State 73, RNG single bound]
type = VarRandom
trigger1 = Time = 0
v = 51
range = 7
[Statedef 74]""")
if '--rootfacts' in sys.argv:
    code=code.replace('[Statedef -2]', '''[State -3, explicit native root observations]
type = VarSet
triggerall = alive
triggerall = enemy(0),alive
triggerall = teamside = 1
triggerall = enemynear(0),teamside = 2
triggerall = enemy(0),gethitvar(damage) = 0
trigger1 = gethitvar(damage) >= 0
v = 53
value = gethitvar(damage)
[Statedef -2]''')
if '--redirects' in sys.argv:
    code=code.replace('[Statedef -2]', '''[State -3, native redirected root facts]
type = VarSet
triggerall = !winko
triggerall = enemynear(0),numexplod(73) = 0
triggerall = enemy(0),backedgebodydist >= 0
trigger1 = 1
ignorehitpause = 1
ignorehitpause = 1
v = 54
value = enemy(0),backedgebodydist
[Statedef -2]''')
if '--effects' in sys.argv:
    code=code.replace('[Statedef -2]', '''[State -3, screen birth]
type = Explod
trigger1 = !numexplod(73)
anim = 401
id = 73
postype = left
pos = ifelse(teamside=1,10,gamewidth-43),gameheight-20
bindtime = -1
ownpal = 1
ontop = 1
ignorehitpause = 1
supermovetime = 999
pausemovetime = 999
[Statedef -2]''')
    code=code.replace('[Statedef 0]', '''[State -2, later sees same frame birth]
type = VarSet
trigger1 = numexplod(73) = 1
v = 55
value = 1
[State -2, remove on input]
type = RemoveExplod
trigger1 = command = "jab"
id = 73
[State -2, persistent world effect]
type = Explod
trigger1 = command = "jab"
trigger1 = numexplod(73) = 0
anim = 401
id = 74
postype = p1
pos = 0,-9999
bindtime = -1
removetime = -1
ownpal = 1
[Statedef 0]''')
    cmd=cmd.replace('trigger1 = var(3) = 8','trigger1 = var(3) = 8\ntrigger1 = numexplod(73) = 0\ntrigger1 = numexplod(74) = 1')
    code=code.replace('[Statedef 74]', '''[State 73, positive observes prior effects]
type = VarSet
trigger1 = Time = 0
trigger1 = numexplod(74) = 1
v = 56
value = 1
[Statedef 74]''')
archive=q['samples']['archive'](out/'float-unified.zip',cmd=cmd,code=code,author='Local test author' if labels else None)
subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive.resolve()),'--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(ROOT/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine)],cwd=ROOT/'tools/MugenImporter',check=True)
