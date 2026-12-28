"""Bounded actual original menu source and command observation tests."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening,digest
from mugen_importer.opening_negative import compile_prefix,config_prefix
from mugen_importer.opening_menu import compile_menu,menu_tick
archive,engine,out=map(Path,sys.argv[1:])
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a)
opening=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
prefix=compile_prefix(ir,opening,engine,s.sprite_source)
product=compile_menu(ir,prefix,opening,engine);pin=digest(product)
assert compile_menu(ir,prefix,opening,engine)==product
d=json.loads(product)
assert {x['name'] for x in d['commands']}=={'Grant','Kain','start','fwd','back'}
config=config_prefix(prefix,digest(prefix),[0]*60,[0]*60)['local']
ticks=0;paths=0;voices=0;exits=0
for side in (1,2):
 for pal in range(1,13):
  for mode in ('start','timeout','round2','toggle'):
   root=[0]*60;local=[0]*60;counts=[];done=False
   for t in range(310):
    phase=0 if t<3 else (2 if mode=='round2' and t==6 else 1)
    commands=[]
    if mode=='start' and t==6:commands=['start']
    if mode=='toggle':
     if t==4:commands=['fwd']
     if t==5:commands=['back']
     if t==6:commands=['Grant']
     if t==7:commands=['Kain']
     if t==8:commands=['start']
    facts=dict(side=side,pal=pal,time=t,roundstate=phase,rootX=20 if side==1 else -20,p2dist=50 if side==1 else -50,commands=commands,explods=counts,config=config,root=root,local=local)
    a=menu_tick(product,pin,facts)
    assert a==menu_tick(product,pin,json.loads(json.dumps(facts))) and len(a['visits'])==29
    root=a['root'];local=a['local'];ticks+=1
    if t==1:
     assert root[9]==int(pal in (1,2,3,7,8,9))
     assert root[10]==int(pal>=7)
    if mode=='toggle':
     if t==4:assert root[9]==1-int(pal in (1,2,3,7,8,9))
     if t==5:assert root[9]==int(pal in (1,2,3,7,8,9))
     if t==6 and pal>=7:assert root[10]==2 and local[3]==1
     if t==7 and pal>=7:assert root[10]==1 and local[3]==1
    # Explicit hypothetical success observations for next isolated tick.
    # This ledger is test-side, not native engine allocation.
    for r in a['requests']:
     if r['kind']=='explod':
      assert r['id'] not in counts;counts.append(r['id'])
     if r['kind']=='removeexplod' and r['id'] in counts:counts.remove(r['id'])
     if r['kind']=='playsnd':voices+=1
    if a['destroyRequested']:
     assert t=={'start':6,'timeout':304,'round2':6,'toggle':8}[mode],(mode,t)
     assert counts==[7562]
     assert a['requests'][-1]['kind']=='destroyself'
     assert [x['kind'] for x in a['requests'][-5:]]==['playsnd','removeexplod','removeexplod','explod','destroyself']
     done=True;exits+=1;break
   assert done;paths+=1
def reject(fn):
 try:fn()
 except (ValueError,KeyError,TypeError):return
 raise AssertionError('expected refusal')
reject(lambda:menu_tick(product,pin,{**facts,'commands':['not-source']}))
reject(lambda:menu_tick(product,pin,{**facts,'explods':[1234]}))
reject(lambda:menu_tick(product,pin,{**facts,'config':[0]*60}))
reject(lambda:menu_tick(product,pin,{**facts,'pal':13}))
reject(lambda:menu_tick(product+b' ',pin,facts))
out.write_bytes(product)
print(paths,'paths',ticks,'body observations',ticks*29,'controller visits',exits,'destroy requests',voices,'sound requests',pin)
