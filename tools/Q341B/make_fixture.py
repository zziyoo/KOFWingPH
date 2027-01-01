"""Original synthetic actor used only to validate the shared helper payment host."""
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
z=out/"synthetic-reaction-pause.zip"
if z.exists():z.unlink()
cmd="""
[Command]
name = "strike"
command = x
time = 1
[Statedef -1]
[State -1, strike]
type = ChangeState
trigger1 = ctrl
trigger1 = command = "strike"
value = 9000
"""
code="""
[Statedef -2]
[State -2, pause paid reaction]
type = Pause
triggerall = StateNo = 9000
trigger1 = MoveContact = 2
time = 2
movetime = 0
pausebg = 1
endcmdbuftime = 0
[Statedef 9000]
type = S
movetype = A
physics = N
anim = 9000
ctrl = 0
[State 9000, hit]
type = HitDef
trigger1 = time = 3
attr = S,NA
hitflag = M
guardflag = M
damage = 60,6
getpower = 42,21
givepower = 16,8
pausetime = 0,5
guard.pausetime = 0,4
ground.hittime = 12
ground.slidetime = 12
ground.velocity = -1,0
guard.velocity = -1
guard.hittime = 9
guard.slidetime = 9
guard.ctrltime = 9
[State 9000, exit]
type = ChangeState
trigger1 = time >= 20
value = 0
ctrl = 1
"""
if len(sys.argv)>3 and sys.argv[3]=="baseline":
 code=code.replace("type = Pause\ntriggerall = StateNo = 9000\ntrigger1 = MoveContact = 2\ntime = 2\nmovetime = 0\npausebg = 1\nendcmdbuftime = 0","type = Null\ntrigger1 = 0")
air="""
[Begin Action 9000]
Clsn1Default: 1
Clsn1[0] = 0,-45,95,-5
Clsn2Default: 1
Clsn2[0] = -15,-45,15,0
200,0,0,0,25
"""
f.archive(z,cmd=cmd,code=code,air=air,common=True,author="Q341B",base=f.BASE.replace("xscale = 1.25","xscale = 1").replace("yscale = .875","yscale = 1"))
sources,raw_air,gaps,prov=archive_inputs(z,ikemen_root=engine)
assert not gaps,gaps
bank=commands(z,engine,True)
def write(name,data): (out/name).write_bytes(json.dumps(data,ensure_ascii=True,sort_keys=True,separators=(",",":")).encode())
write(NAMES[0],bank)
a=compile_bank(z,engine);(out/NAMES[3]).write_bytes(encode(a))
c=(out/NAMES[0]).read_bytes()
for name,fn in [(NAMES[1],compile_selection),(NAMES[2],compile_negative)]:write(name,fn(sources,raw_air,c,prov["zipSha256"]))
manifest=compile_manifest(*((out/name).read_bytes() for name in NAMES),dict(zipSha256=prov["zipSha256"],definition=a["definition"],definitionSha256=a["definitionSource"]),root_identity={"name":"Local action sample","authorName":"Q341B"})
write("source-unified-root.json",manifest)
print("synthetic full source role compiled")
