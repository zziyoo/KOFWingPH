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
z=out/"synthetic-nested-helper-pause.zip"
if z.exists():z.unlink()
cmd="""
[Command]
name = "buffered"
command = x
time = 1
buffer.time = 5
[Statedef -1]
[State -1, nested helper]
type = Helper
triggerall = IsHelper(92)
trigger1 = Time = 2
trigger1 = NumHelper(93) = 0
id = 93
name = "Nested"
stateno = 9003
helpertype = normal
keyctrl = 1
pausemovetime = 2
[State -1, buffered]
type = ChangeState
trigger1 = ctrl
trigger1 = command = "buffered"
value = 9000
"""
code="""
[Statedef -2]
[State -2, native pause]
type = Pause
triggerall = TeamSide = 1
triggerall = StateNo = 0
trigger1 = Time = 2
trigger2 = Time = 4
time = 2
movetime = 0
pausebg = 1
endcmdbuftime = 0
[State -2, verify same-tick continuation]
type = VarAdd
trigger1 = 1
v = 1
value = 1
[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[State 0, frozen helper]
type = Helper
triggerall = TeamSide = 1
trigger1 = Time = 1
id = 91
name = "Frozen"
stateno = 9001
helpertype = normal
keyctrl = 0
pausemovetime = 0
[State 0, allowed helper]
type = Helper
triggerall = TeamSide = 1
trigger1 = Time = 1
id = 92
name = "Allowed"
stateno = 9002
helpertype = normal
keyctrl = 1
pausemovetime = 1
[Statedef 9001]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 9001, parent count]
type = ParentVarAdd
trigger1 = 1
v = 21
value = 1
[Statedef 9002]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 9002, parent count]
type = ParentVarAdd
trigger1 = 1
v = 22
value = 1
[Statedef 9003]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 9003, birth count]
type = VarAdd
trigger1 = 1
v = 23
value = 1
[Statedef 9000]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
"""
if len(sys.argv)>3 and sys.argv[3]=="zero":
 cmd=cmd.replace("pausemovetime = 2","pausemovetime = 0")
if len(sys.argv)>3 and sys.argv[3]=="no-key":
 cmd=cmd.replace("keyctrl = 1","keyctrl = 0")
air=""
f.archive(z,cmd=cmd,code=code,air=air,common=True,author="Q343",base=f.BASE.replace("xscale = 1.25","xscale = 1").replace("yscale = .875","yscale = 1"))
sources,raw_air,gaps,prov=archive_inputs(z,ikemen_root=engine)
assert not gaps,gaps
bank=commands(z,engine,True)
def write(name,data): (out/name).write_bytes(json.dumps(data,ensure_ascii=True,sort_keys=True,separators=(",",":")).encode())
write(NAMES[0],bank)
a=compile_bank(z,engine);(out/NAMES[3]).write_bytes(encode(a))
c=(out/NAMES[0]).read_bytes()
for name,fn in [(NAMES[1],compile_selection),(NAMES[2],compile_negative)]:write(name,fn(sources,raw_air,c,prov["zipSha256"]))
manifest=compile_manifest(*((out/name).read_bytes() for name in NAMES),dict(zipSha256=prov["zipSha256"],definition=a["definition"],definitionSha256=a["definitionSource"]),root_identity={"name":"Local action sample","authorName":"Q343"})
write("source-unified-root.json",manifest)
print("synthetic full source role compiled")
