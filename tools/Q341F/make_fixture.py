"""Synthetic source actor for native Projectile pause budgets."""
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
z=out/"synthetic-projectile-pause.zip"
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
[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
"""
contact="contact" in sys.argv[3:]
for id,b in ([(105,-1)] if contact else [(101,None),(102,0),(103,2),(104,-1),(105,-2)]):
 code+=f"""
[State 0, source wave {id}]
type = Projectile
triggerall = TeamSide = 1
trigger1 = Time = 1
projid = {id}
projanim = 8000
projremove = 1
projremovetime = 10
velocity = 1,0
offset = {54 if contact else id-101},0
attr = S,SP
hitflag = MAF
guardflag = MA
damage = 10,1
pausetime = 0,0
guard.pausetime = 0,0
ground.type = High
ground.hittime = 10
ground.velocity = -3
air.velocity = -2,-2
"""
 if b is not None:code+=f"pausemovetime = {b}\n"
code+="""
[Statedef 9000]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
"""
f.RETURN_AIR=f.RETURN_AIR.replace("[Begin Action 0]\n200,0,0,0,3","[Begin Action 0]\nClsn2Default: 1\nClsn2[0] = -2,-20,2,0\n200,0,0,0,3")
air="""[Begin Action 8000]
Clsn1Default: 1
Clsn1[0] = -1,-20,1,0
Clsn2Default: 1
Clsn2[0] = -1,-20,1,0
200,0,0,0,4
"""
f.archive(z,cmd=cmd,code=code,air=air,common=True,author="Q341F",base=f.BASE.replace("xscale = 1.25","xscale = 1").replace("yscale = .875","yscale = 1"))
sources,raw_air,gaps,prov=archive_inputs(z,ikemen_root=engine)
assert not gaps,gaps
bank=commands(z,engine,True)
def write(name,data): (out/name).write_bytes(json.dumps(data,ensure_ascii=True,sort_keys=True,separators=(",",":")).encode())
write(NAMES[0],bank)
a=compile_bank(z,engine);(out/NAMES[3]).write_bytes(encode(a))
c=(out/NAMES[0]).read_bytes()
for name,fn in [(NAMES[1],compile_selection),(NAMES[2],compile_negative)]:write(name,fn(sources,raw_air,c,prov["zipSha256"]))
manifest=compile_manifest(*((out/name).read_bytes() for name in NAMES),dict(zipSha256=prov["zipSha256"],definition=a["definition"],definitionSha256=a["definitionSource"]),root_identity={"name":"Local action sample","authorName":"Q341F"})
write("source-unified-root.json",manifest)
print("synthetic full source role compiled")
