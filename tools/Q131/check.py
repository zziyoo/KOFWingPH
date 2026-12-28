"""Owner-scoped local object scheduling against actual original menu source."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening,digest
from mugen_importer.opening_negative import compile_prefix
from mugen_importer.opening_menu import compile_menu
from mugen_importer.opening_actor import compile_actor,OpeningActors
archive,engine,out=map(Path,sys.argv[1:])
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a)
opening=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
prefix=compile_prefix(ir,opening,engine,s.sprite_source)
menu=compile_menu(ir,prefix,opening,engine)
product=compile_actor(ir,opening,prefix,menu,engine);pin=digest(product)
assert compile_actor(ir,opening,prefix,menu,engine)==product
paths=restores=events=refusals=0
def reject(fn):
 global refusals
 try:fn()
 except (ValueError,KeyError,TypeError):refusals+=1;return
 raise AssertionError('expected refusal')
def host(limit=4):return OpeningActors(product,pin,prefix,menu,limit)
for pal in (1,4,7,12):
 for starter in (1,2):
  for mode in ('start','timeout','round2'):
   h=host()
   h.create(1,pal,-40); h.create(2,pal,40)
   for side in (1,2):
    assert h.count(side,7600)==1 and h.count(side,9900)==0
    assert not h.reserve(side)
    assert h.configure(side)==9
    assert h.reserve(side)
    assert not h.reserve(side)
    assert not h.transfer_ready(side,191,4)
   for t in range(310):
    for side in (starter,3-starter):
     if not h.count(side,7600):continue
     phase=0 if t<3 else (2 if mode=='round2' and t==7+side else 1)
     commands=['start'] if mode=='start' and t==7+side else []
     if t==4:commands=['fwd']
     if t==5:commands=['back']
     if t==6:commands=['Grant']
     before=h.snapshot()
     copy=host();copy.restore(before)
     step=h.menu(side,t,phase,commands,50 if side==1 else -50)
     assert step==copy.menu(side,t,phase,commands,50 if side==1 else -50)
     assert h.snapshot()==copy.snapshot()
     restores+=1;events+=len(step['requests'])
     if step['destroyRequested']:
      for state in (191,192,193):
       assert h.transfer_ready(side,state,4) and not h.transfer_ready(side,state,3)
      assert h.count(side,7600)==0 and h.count(3-side,40000)==1
      assert h.explods(side,7600)==[7562]
      reject(lambda:h.menu(side,t+1,phase,[],50))
     else:assert not h.transfer_ready(side,191,4)
    if not h.count(1,7600) and not h.count(2,7600):break
   assert not h.count(1,7600) and not h.count(2,7600)
   assert h.count(1,9900)==h.count(2,9900)==1
   paths+=1
# Native capacity refusal: three initial helpers fill selected local limit.
h=host(3);h.create(1,1,-40);h.configure(1);assert not h.reserve(1)
reject(lambda:h.create(1,1,-40))
reject(lambda:h.menu(2,0,0,[],50))
b=json.loads(h.snapshot());b['actors'][0]['owner']=3;reject(lambda:host(3).restore(json.dumps(b).encode()))
reject(lambda:OpeningActors(product+b' ',pin,prefix,menu,4))
b=json.loads(h.snapshot());b['actors'][0]['bank'][1]=4;reject(lambda:host(3).restore(json.dumps(b).encode()))
b=json.loads(h.snapshot());b['roots']['1']['bank'][56]=5;reject(lambda:host(3).restore(json.dumps(b).encode()))
b=json.loads(h.snapshot());b['actors'][1]['bank'][50]=1;reject(lambda:host(3).restore(json.dumps(b).encode()))
out.write_bytes(product)
print(paths,'dual seat paths',restores,'local scheduler restores',events,'source requests',refusals,'refusals',pin)
