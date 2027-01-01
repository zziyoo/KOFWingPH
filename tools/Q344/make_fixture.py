"""Synthetic source actor for positive native Pause."""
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
z=out/"synthetic-finite-bind.zip"
if z.exists():z.unlink()
cmd="""
[Command]
name = "buffered"
command = x
time = 1
buffer.time = 5
[Statedef -1]
[State -1, buffered]
type = ChangeState
trigger1 = ctrl
trigger1 = command = "buffered"
value = 9000
"""
code="""
[Statedef -2]
[State -2, normal clock]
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
[Statedef 9000]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 9000, finite positive P1 binding]
type = Explod
trigger1 = Time = 0
anim = 0
id = 73
postype = p1
pos = 3,-2
bindtime = 3
removetime = 20
ownpal = 1
pausemovetime = 0
ignorehitpause = 0
[State 9000, duration write before pause]
type = VarSet
trigger1 = Time = 1
v = 5
value = 2
[State 9000, source positive pause]
type = Pause
trigger1 = Time = 1
time = var(5)
movetime = 0
pausebg = 1
endcmdbuftime = 0
[State 9000, same tick continuation]
type = VarAdd
trigger1 = Time = 1
trigger1 = PauseTime = 0
v = 2
value = 1
[State 9000, real displacement]
type = PosAdd
trigger1 = 1
x = 1
[State 9000, recovery]
type = ChangeState
trigger1 = Time = 5
value = 0
ctrl = 1
"""
if 'overflow' in sys.argv[3:]:code=code.replace('bindtime = 3','bindtime = 3601')
if 'peer' in sys.argv[3:]:code=code.replace('postype = p1','postype = p2')
air=""
f.archive(z,cmd=cmd,code=code,air=air,common=True,author="Q344",base=f.BASE.replace("xscale = 1.25","xscale = 1").replace("yscale = .875","yscale = 1"))
sources,raw_air,gaps,prov=archive_inputs(z,ikemen_root=engine)
assert not gaps,gaps
bank=commands(z,engine,True)
def write(name,data): (out/name).write_bytes(json.dumps(data,ensure_ascii=True,sort_keys=True,separators=(",",":")).encode())
write(NAMES[0],bank)
a=compile_bank(z,engine);(out/NAMES[3]).write_bytes(encode(a))
c=(out/NAMES[0]).read_bytes()
for name,fn in [(NAMES[1],compile_selection),(NAMES[2],compile_negative)]:write(name,fn(sources,raw_air,c,prov["zipSha256"]))
manifest=compile_manifest(*((out/name).read_bytes() for name in NAMES),dict(zipSha256=prov["zipSha256"],definition=a["definition"],definitionSha256=a["definitionSource"]),root_identity={"name":"Local action sample","authorName":"Q344"})
write("source-unified-root.json",manifest)
print("synthetic full source role compiled")
