"""Synthetic source test only; never modifies or reconstructs original character archives."""
import sys
import importlib.util
from pathlib import Path
from mugen_importer.action_bank import compile_bank, encode

here=Path(__file__).resolve().parents[1]
sp=importlib.util.spec_from_file_location("source_fixture",here/"SourceActionRunner"/"fixtures.py")
f=importlib.util.module_from_spec(sp)
sp.loader.exec_module(f)
code="""
[Statedef 9000]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 9000, default target]
type = VarSet
trigger1 = NumTarget > 0
trigger1 = Target,Alive
v = 1
value = 11
[State 9000, hit id]
type = VarSet
trigger1 = NumTarget(17) > 0
trigger1 = Target(17),StateNo = 55
v = 2
value = 22
[State 9000, wrong id]
type = VarSet
trigger1 = NumTarget(99) > 0
trigger1 = Target(99),Alive
v = 3
value = 33
[State 9000, velocity]
type = VarSet
trigger1 = 1
fv = 4
value = Enemy,Vel X
[State 9000, unguardable]
type = AssertSpecial
trigger1 = Target,Alive
flag = unguardable
[State 9000, guarded unimplemented]
type = TargetState
trigger1 = NumTarget > 0
trigger1 = Target,Alive
trigger1 = var(20) > 500
value = 1234

[Statedef 9001]
type = S
movetype = I
physics = N
anim = 0
ctrl = 0
[State 9001, invalid target]
type = VarSet
trigger1 = Target(99),Alive
v = 2
value = 22
"""
out=Path(sys.argv[1])
out.mkdir(parents=True,exist_ok=True)
z=out/"synthetic-target.zip"
if z.exists(): z.unlink()
f.archive(z,code=code,common=False)
bank=compile_bank(z,Path(sys.argv[2]))
(out/"source-action-bank.json").write_bytes(encode(bank))
assert any(x["state"]==9000 for x in bank["states"]),bank["rejected"]
print("synthetic fixture compiled")
