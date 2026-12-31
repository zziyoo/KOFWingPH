"""Self-authored source for one unified root phase transaction."""
import runpy,sys,json,subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
samples=runpy.run_path(str(ROOT/'tools/SourceActionRunner/fixtures.py'))
CMD='''[Command]
name = "jab"
command = x
time = 1
[Command]
name = "bad"
command = y
time = 1
[Statedef -1]
[State -1, ordered write]
type = VarAdd
triggerall = command = "jab"
trigger1 = var(3) = 3
trigger1 = random >= 0
v = 3
value = 5
[State -1, selected]
type = ChangeState
triggerall = command = "jab"
trigger1 = var(3) = 8
value = 73
[State -1, refused body]
type = ChangeState
trigger1 = command = "bad"
value = 74
'''
CODE='''[Statedef -3]
[State -3, adds first]
type = VarAdd
trigger1 = random >= 0
v = 3
value = 1
[Statedef -2]
[State -2, adds second]
type = VarAdd
trigger1 = random >= 0
v = 3
value = 2
[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[Statedef 73]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
[State 73, adds last]
type = VarAdd
trigger1 = Time = 0
trigger1 = random >= 0
v = 3
value = 4
[Statedef 74]
type = S
movetype = A
physics = N
anim = 401
ctrl = 0
[State 74, unsupported helper]
type = Helper
trigger1 = 1
stateno = 900
'''
if __name__=='__main__':
    out,engine=map(Path,sys.argv[1:3]);out.mkdir(parents=True,exist_ok=True);file=samples['archive'](out/'unified.zip',cmd=CMD,code=CODE)
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(file.resolve()),'--policy',str(ROOT/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(ROOT/'tests/fixtures/whole-import/domain.json'),'--fighter-id','Proof','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine),'--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine)],cwd=ROOT/'tools/MugenImporter',check=True)
