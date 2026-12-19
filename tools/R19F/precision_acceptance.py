"""Original source graph for deterministic motion. Uses the unified whole importer."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import SourceInputs,compile_character


def source():
    old=(ROOT/'tests/fixtures/r19-f21/action.cns').read_text()
    return old[:old.index('[Statedef 803]')]+'''
[Statedef 803]
type=A
movetype=I
physics=N
anim=1801
velset=1.23456789,-2.1000001
[State 803, a later velocity setter]
type=VelSet
trigger1=time=1
x=0.987654321
[State 803, accelerate down]
type=VelAdd
trigger1=1
y=0.37500003
[State 803, scale the actual velocity]
type=VelMul
trigger1=time=2
x=0.9
y=1.1
[State 803, inherit trajectory in a new state]
type=ChangeState
trigger1=time=3
value=804
[Statedef 804]
type=U
movetype=U
physics=U
anim=1801
[State 804, accelerate inherited vertical velocity]
type=VelAdd
trigger1=1
y=0.37500003
[State 804, source floor crossing]
type=ChangeState
trigger1=pos y>=0 && vel y>0
value=805
[Statedef 805]
type=S
movetype=I
physics=N
anim=1801
velset=+0.0000000000000,-0.0000000000000
[State 805, source landing placement]
type=PosSet
trigger1=time=0
y=0
[State 805, final lifecycle]
type=DestroySelf
trigger1=time=3
'''


def generate(out):
    code=source()
    air=(ROOT/'tests/fixtures/r19-f9/global.air').read_text()
    policy=json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())
    domain=json.loads((ROOT/'tests/fixtures/r19-f9/domain.json').read_text())
    f,b,r=compile_character(SourceInputs({'original.cns':code},info={'mugenversion':'1.0','localcoord':'320'}),air,policy,'PrecisionOwned','precision-owned',source_domain=domain)
    assert not r['gaps'],r['gaps']
    out.mkdir(parents=True,exist_ok=False)
    for name,obj in [('fighter',f),('source-object-plan',r['sourceObjectPlan'])]:
        (out/(name+'.json')).write_text(json.dumps(obj,indent=2))
    (out/'motion.cns').write_text(code)
    return f,b,r

if __name__=='__main__':generate(Path(sys.argv[1]))
