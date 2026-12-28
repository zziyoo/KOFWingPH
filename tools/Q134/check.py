"""Actual source post-birth negative tail and guarded human quiet command phase."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import compile_opening,digest,rand
from mugen_importer.opening_negative import compile_prefix
from mugen_importer.opening_tail import compile_tail,tail_tick
archive,engine,out=map(Path,sys.argv[1:])
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a);opening=compile_opening(ir,p['zipSha256'],p['definitionSha256'],engine,[5900,190,191,192,193])
prefix=compile_prefix(ir,opening,engine,s.sprite_source)
product=compile_tail(ir,opening,prefix,engine);pin=digest(product)
assert compile_tail(ir,opening,prefix,engine)==product
cases=visits=draws=refusals=0
for seed in (1,2,3,191702):
 for state in (5900,190,191,192,193):
  for phase in (0,1):
   for variant in (0,1):
    for configured in (False,True):
     for menu in (False,True):
      v=[0]*60;v[9]=variant
      c=[0]*60
      if configured:c[1]=5;c[2]=1;c[3]=1;c[10]=1
      facts=dict(seed=seed,state=state,phase=phase,time=0,gameTime=30,peerState=191,peerTime=0,peerName='Clone Zero',peerAuthor='ikaruga',peerYaccel=0.44,
          power=1000,vars=v,fvars=[0.0]*40,config=c,menuLive=menu,reserveLive=False,modeLive=False,aiHelperLive=True,aiHelperAfter=True,aiHelperVar59=0,markerCount=0,peerMarkerCount=0,peerHide=0,bodyDistance=80)
      a=tail_tick(product,pin,facts)
      b=tail_tick(product,pin,json.loads(json.dumps(facts)))
      assert a==b
      assert len(a['visits'])==175+236
      assert a['vars'][37]==1
      rr,sample=rand(seed,0,2);rr,_=rand(rr,0,999);rr,_=rand(rr,0,999)
      assert a['seed']==rr and a['vars'][21]==sample and len(a['draws'])==3
      births=[x['id']for x in a['requests']if x['kind']=='helper']
      assert births==([9900] if configured else [])+([7500 if variant==0 else 7510] if phase==1 and not menu else [])
      assert a['fvars'][1]==1 and a['fvars'][2]==1 and a['fvars'][3]==1
      assert a['powerRequest']==(0 if variant else (1000 if phase==1 and not configured else None))
      cases+=1;visits+=len(a['visits']);draws+=len(a['draws'])
# Explicit creation success/failure observation after site86; no child
# controller execution inferred, even if the allocation is visible.
for succeed in (False,True):
 f={**facts,'aiHelperLive':False,'aiHelperAfter':succeed}
 a=tail_tick(product,pin,f)
 e,=[x for x in a['requests']if x['kind']=='helper' and x['id']==30000]
 assert e['state']==-1 and e['site']==86 and e['observedCountAfterRequest']==int(succeed)
 assert a['vars'][59]==0
 # Its first body need not have executed for a successful allocation to count.
 assert len(a['visits'])==411
cases+=2;visits+=2*411;draws+=6
# Sequential quiet root requests read the prior float bank before refreshing it.
a=tail_tick(product,pin,{**facts,'state':191,'phase':0,'vars':[0]*60,'fvars':[0.0]*40,'peerMarkerCount':1,'peerHide':1})
b=tail_tick(product,pin,{**facts,'state':191,'phase':0,'vars':a['vars'],'fvars':a['fvars'],'seed':a['seed'],'peerMarkerCount':1,'peerHide':1})
assert a['vars'][36]==b['vars'][36]==1
assert next(x['value']for x in a['requests']if x['kind']=='attackmulset')==0
assert abs(next(x['value']for x in b['requests']if x['kind']=='attackmulset')-0.8)<1e-6
cases+=2;visits+=2*411;draws+=6
def reject(fn):
 global refusals
 try:fn()
 except (ValueError,KeyError,TypeError):refusals+=1;return
 raise AssertionError('expected refusal')
reject(lambda:tail_tick(product,pin,{**facts,'phase':2}))
reject(lambda:tail_tick(product,pin,{**facts,'peerName':'Gouki'}))
reject(lambda:tail_tick(product,pin,{**facts,'vars':[0]*59+[1]}))
reject(lambda:tail_tick(product+b' ',pin,facts))
out.write_bytes(product)
print(cases,'quiet cases',visits,'original controller visits',draws,'ordered logical RNG calls',refusals,'refusals',pin)
