"""Synthetic source actor for paid hit/guard and meter pauses."""
import sys,json,importlib.util
from pathlib import Path
from mugen_importer.action_bank import compile_bank,encode
from mugen_importer.command_bank import compile_bank as commands
from mugen_importer.combat import archive_inputs
from mugen_importer.ordered_selection import compile_selection,compile_negative
from mugen_importer.unified_root import compile_manifest,NAMES
here=Path(__file__).resolve().parents[1]
sp=importlib.util.spec_from_file_location("source_fixture",here/"SourceActionRunner"/"fixtures.py")
f=importlib.util.module_from_spec(sp);sp.loader.exec_module(f)
out=Path(sys.argv[1]);out.mkdir(parents=True,exist_ok=True);engine=Path(sys.argv[2]).resolve()
z=out/"synthetic-meter-pause.zip"
if z.exists():z.unlink()
cmd="""
[Command]
name = "wave"
command = x
time = 1
[Statedef -1]
[State -1, wave]
type = ChangeState
trigger1 = ctrl
trigger1 = command = "wave"
value = 9000
"""
code="""
[Statedef -2]
[State -2, after helper payment]
type = Pause
triggerall = var(17) = 14
trigger1 = var(20) = 0
time = 2
[State -2, one request]
type = VarSet
triggerall = var(17) = 14
trigger1 = var(20) = 0
v = 20
value = 1
[State -2, post recovery pause]
type = Pause
triggerall = var(20) = 1
triggerall = StateNo = 0
trigger1 = Time = 8
time = 2
[State -2, second request]
type = VarSet
triggerall = var(20) = 1
triggerall = StateNo = 0
trigger1 = Time = 8
v = 20
value = 2
[Statedef 9000]
type = S
movetype = A
physics = N
anim = 0
ctrl = 0
[State 9000, spawn]
type = Helper
trigger1 = time = 0
name = "test"
id = 77
stateno = 9001
pos = 30,0
postype = p1
helpertype = normal
keyctrl = 0
ownpal = 1
pausemovetime = 1
[State 9000, exit]
type = ChangeState
trigger1 = time >= 18
value = 0
ctrl = 1
[Statedef 9001]
type = S
movetype = A
physics = N
anim = 9001
ctrl = 0
[State 9001, hit]
type = HitDef
trigger1 = time >= 2
persistent = 0
attr = S,SP
hitflag = M
guardflag = M
damage = 60,6
dizzypoints = 200
guardpoints = 150
id = 17
getpower = 42,21
givepower = 16,8
pausetime = 0,0
guard.pausetime = 0,0
ground.hittime = 8
ground.slidetime = 8
ground.velocity = -1,0
guard.velocity = -1
guard.hittime = 6
guard.slidetime = 6
guard.ctrltime = 6
[State 9001, actual target write]
type = ParentVarSet
triggerall = MoveContact = 1
triggerall = NumTarget(17) = 1
trigger1 = Target(17),Alive
v = 17
value = 14
[State 9001, distinct enemy velocity]
type = ParentVarSet
trigger1 = MoveContact = 1
fv = 1
value = Enemy,Vel X
[State 9001, gated unimplemented]
type = TargetState
trigger1 = NumTarget > 0
trigger1 = Target,Alive
trigger1 = Root,Var(20) > 500
value = 5555
[State 9001, target released]
type = ParentVarSet
triggerall = MoveContact > 1
trigger1 = NumTarget = 0
v = 18
value = 1
[State 9001, exit]
type = DestroySelf
trigger1 = time >= 24
"""
air="""
[Begin Action 9001]
Clsn1Default: 1
Clsn1[0] = 0,-45,45,-5
200,0,0,0,32
"""
if "lock" in sys.argv[3:]:
 code=code.replace("dizzypoints = 200","dizzypoints = 1500").replace("guardpoints = 150","guardpoints = 1500")
f.archive(z,cmd=cmd,code=code,air=air,common=True,author="Q341G",base=f.BASE.replace("xscale = 1.25","xscale = 1").replace("yscale = .875","yscale = 1"))
sources,raw_air,gaps,prov=archive_inputs(z,ikemen_root=engine)
assert not gaps,gaps
bank=commands(z,engine,True)
def write(name,data): (out/name).write_bytes(json.dumps(data,ensure_ascii=True,sort_keys=True,separators=(",",":")).encode())
write(NAMES[0],bank)
a=compile_bank(z,engine);(out/NAMES[3]).write_bytes(encode(a))
c=(out/NAMES[0]).read_bytes()
for name,fn in [(NAMES[1],compile_selection),(NAMES[2],compile_negative)]:write(name,fn(sources,raw_air,c,prov["zipSha256"]))
manifest=compile_manifest(*((out/name).read_bytes() for name in NAMES),dict(zipSha256=prov["zipSha256"],definition=a["definition"],definitionSha256=a["definitionSource"]),root_identity={"name":"Local action sample","authorName":"Q341G"})
write("source-unified-root.json",manifest)
print("synthetic full source role compiled")
