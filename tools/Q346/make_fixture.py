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
z=out/"synthetic-borrowed-graph.zip"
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
[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[Statedef 9000]
type = S
movetype = A
physics = N
anim = 0
ctrl = 0
[State 9000, hit]
type = HitDef
trigger1 = 1
attr = S,SA
damage = 10
p2stateno = 6000
[State 9000, receiver own]
type = HitDef
trigger1 = 0
attr = S,SA
damage = 10
p2stateno = 7000
p2getp1state = 0
[Statedef 6000]
type = U
movetype = H
physics = N
[State 6000, source animation]
type = ChangeAnim2
trigger1 = 1
value = 0
[State 6000, shake]
type = EnvShake
trigger1 = Time = 0
time = 12
ampl = -6
freq = 90
phase = 90
[State 6000, close]
type = ChangeState
trigger1 = 1
value = 6001
[State 6000, self state]
type = SelfState
trigger1 = 0
value = 6002
[Statedef 6001]
type = A
movetype = H
physics = N
anim = 0
[State 6001, cycle]
type = ChangeState
trigger1 = 1
value = 6000
[Statedef 6002]
type = L
movetype = H
physics = N
anim = 0
[Statedef 7000]
type = A
movetype = H
physics = N
anim = 0
"""
air=""
f.archive(z,cmd=cmd,code=code,air=air,common=True,author="Q346",base=f.BASE.replace("xscale = 1.25","xscale = 1").replace("yscale = .875","yscale = 1"))
sources,raw_air,gaps,prov=archive_inputs(z,ikemen_root=engine)
assert not gaps,gaps
bank=commands(z,engine,True)
def write(name,data): (out/name).write_bytes(json.dumps(data,ensure_ascii=True,sort_keys=True,separators=(",",":")).encode())
write(NAMES[0],bank)
a=compile_bank(z,engine);(out/NAMES[3]).write_bytes(encode(a))
c=(out/NAMES[0]).read_bytes()
for name,fn in [(NAMES[1],compile_selection),(NAMES[2],compile_negative)]:write(name,fn(sources,raw_air,c,prov["zipSha256"]))
manifest=compile_manifest(*((out/name).read_bytes() for name in NAMES),dict(zipSha256=prov["zipSha256"],definition=a["definition"],definitionSha256=a["definitionSource"]),root_identity={"name":"Local action sample","authorName":"Q346"})
write("source-unified-root.json",manifest)
print("synthetic full source role compiled")
