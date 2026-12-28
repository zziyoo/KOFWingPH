"""Original Config 40000 quiet intro, owner-scoped source requests and ledger."""
import sys,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening,digest
from mugen_importer.opening_negative import compile_prefix
from mugen_importer.opening_menu import compile_menu
from mugen_importer.opening_actor import compile_actor,OpeningActors
from mugen_importer.opening_config import config_tick
archive,engine,out=map(Path,sys.argv[1:])
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a);opening=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
prefix=compile_prefix(ir,opening,engine,s.sprite_source);menu=compile_menu(ir,prefix,opening,engine)
actor=compile_actor(ir,opening,prefix,menu,engine);pin=digest(actor)
paths=visits=restores=created=refusals=0
def reject(fn):
 global refusals
 try:fn()
 except (ValueError,KeyError,TypeError):refusals+=1;return
 raise AssertionError('expected refusal')
def host():return OpeningActors(actor,pin,prefix,menu,4)
for pal in (1,4,7,12):
 for first in (1,2):
  h=host()
  h.create(1,pal,-40);h.create(2,pal,40)
  for side in (first,3-first):assert not h.reserve(side)
  for t in range(12):
   for side in (first,3-first):
    snap=h.snapshot();replay=host();replay.restore(snap)
    state=5900 if t==0 else 190 if t<=2 else 191
    q=h.config_full(side,state,state,t,t)
    z=replay.config_full(side,state,state,t,t)
    assert q==z and h.snapshot()==replay.snapshot()
    assert len(q['visits'])==42 and q['local'][10]==1 and q['root'][56]==q['root'][57]==6
    visits+=len(q['visits']);restores+=1
    if t==0:assert h.reserve(side)
    elif t>0:assert not h.reserve(side)
    ids=[e['id']for e in q['requests']if e['kind']=='explod']
    assert ids==([7600] if t==0 else [])
    created+=len(ids)
    assert h.explods(side,40000)==[7600]
    if t in (1,2):
     assert h.menu(side,t-1,0,[],50 if side==1 else -50)['destroyRequested'] is False
     assert h.explods(side,40000)==[7600] and h.explods(side,7600)==[7561 if t==2 and pal in (1,7) else 7560]
  paths+=1
# Reachable quiet scope must refuse opponent hit/unsupported state, and owner confusion.
reject(lambda:h.config_full(1,191,5000,12,12))
reject(lambda:h.config_full(1,191,191,12,99))
b=json.loads(h.snapshot());b['effects'][0]['ownerToken']=2;reject(lambda:host().restore(json.dumps(b).encode()))
b=json.loads(h.snapshot());del b['quietConfigFull'];reject(lambda:host().restore(json.dumps(b).encode()))
# Separate explicit authored HUD branch observations, not a fabricated menu root write.
r=[0]*60;r[37]=1
q=config_tick(prefix,digest(prefix),dict(side=1,root=r,local=[0]*60,explods=[7600],rootState=191,peerState=191,time=0,peerTime=0))
assert any(x['kind']=='assertspecial' and x['site']==11 for x in q['requests'])
assert any(x['kind']=='removeexplod' and x['id']==7600 for x in q['requests'])
assert not any(x['kind']=='explod' for x in q['requests'])
out.write_bytes(prefix)
print(paths,'dual paths',visits,'actual source sites',restores,'logical checkpoint comparisons',created,'Config effect births',refusals,'rejections')
