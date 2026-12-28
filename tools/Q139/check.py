"""Actual ADV/EX mode bodies, owner-local logical effects and creator persistence."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import digest,wire
from mugen_importer.opening_tail import tail_tick,f32
from mugen_importer.opening_modes import compile_modes,ModeEffects
archive,engine,tail,out=map(Path,sys.argv[1:]);tail=tail.read_bytes();tp=digest(tail)
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a);product=compile_modes(ir,tail,tp,engine,p['zipSha256']);pin=digest(product)
assert product==compile_modes(ir,tail,tp,engine,p['zipSha256'])
D=json.loads(product)
assert [len(x['rows']) for x in D['bodies']]==[31,12]
assert [x['site'] for x in D['creators']]==[19,20]
def rejects(fn):
 try:fn()
 except (ValueError,KeyError,TypeError):return
 raise AssertionError('unproved mode observation accepted')
def source_facts(mode):
 v=[0]*60;v[9]=int(mode==7510)
 return dict(seed=1,state=5900,phase=1,time=0,gameTime=30,peerState=5900,peerTime=0,peerName='Clone Zero',peerAuthor='ikaruga',peerYaccel=.44,
    power=1000,vars=v,fvars=[0.0]*40,config=[0]*60,menuLive=False,reserveLive=False,modeLive=False,aiHelperLive=True,aiHelperAfter=True,aiHelperVar59=0,
    markerCount=0,peerMarkerCount=0,peerHide=0,bodyDistance=80)
def effects(q):return {x['id']:x for x in q['effects']}
def query(mode,side,power,gauge=0,hide=0,special=0,deny=()):
 return dict(mode=mode,side=side,rootPower=power,rootGauge=gauge,rootHide=hide,rootSpecial=special,deniedBirthSites=list(deny))
visits=restores=births=denied=removed=modifies=retired=0
for mode,site in ((7500,19),(7510,20)):
 for side in (1,2):
  f=source_facts(mode)
  # Pinned CNS compiler ignores persistent in negative statedefs. The
  # same creator must retry if the child was not allocated; live count
  # suppresses only the selected creator on the subsequent pass.
  r=tail_tick(tail,tp,f)
  c,=[x for x in r['requests'] if x['kind']=='helper' and x['id']==mode]
  assert c['site']==site and c['params']['persistent']=='0'
  f.update(vars=r['vars'],fvars=r['fvars'],seed=r['seed'])
  n=tail_tick(tail,tp,f)
  c,=[x for x in n['requests'] if x['kind']=='helper' and x['id']==mode]
  assert c['site']==site
  live=tail_tick(tail,tp,{**f,'modeLive':True})
  assert not any(x['kind']=='helper' and x['id']==mode for x in live['requests'])
  host=ModeEffects(product,pin);host.create(side,mode,side)
  # First root-tied body actually observes var37=1 and emits no effects.
  q=host.tick(side,0,query(mode,side,r['powerRequest'] if r['powerRequest'] is not None else f['power'],hide=r['vars'][37]))
  assert q['effects']==[] and not q['retired']
  visits+=len(q['visits'])
  # Visible-HUD observations below are deliberate isolated source body
  # tests, not inferred as a native continuation of intro.
  for t,(power,gauge,hide,special) in enumerate([(0,0,0,0),(999,999,0,0),(1000,1000,0,0),(1999,500,0,0),
        (2000,750,0,0),(2999,999,0,0),(3000,1000,0,0),(450,0,0,0),(450,125,1,0),(450,250,0,0),
        (450,500,0,1)],1):
   # Fail allocation of the first meter in the first visible body, then
   # retry from actual NumExplod == 0 on the next body.
   deny=((6 if side==1 else 7) if mode==7500 else (7 if side==1 else 8),) if t==1 else ()
   f2=query(mode,side,power,gauge,hide,special,deny)
   old=host.snapshot();alt=ModeEffects(product,pin);alt.restore(old)
   a=host.tick(side,t,f2);b=alt.tick(side,t,json.loads(json.dumps(f2)))
   assert a==b and host.snapshot()==alt.snapshot();restores+=1;visits+=len(a['visits'])
   E=effects(a);meter=7501 if mode==7500 else 7512
   for e in a['requests']:
    if e['kind']=='explod' and e['effect']['id']==meter:assert e['effect']['scale']==[0.,1.]
   if hide:assert not E
   if special and mode==7510:assert not E and a['retired'];retired+=1
   elif not hide:
    if t==1:assert meter not in E
    else:
     assert meter in E
     if mode==7500:assert E[meter]['scale']==[f32((power%1000)/1000),1.]
     elif gauge<1000:assert E[meter]['scale']==[f32(gauge/1000),1.]
     elif t in (3,7):assert E[meter]['scale']==[f32(.999),1.] # source EX does not clamp/modify at >=1000
    if mode==7500:
     assert all((7502+10*i in E)==(power<1000*(i+1)) for i in range(3))
     assert all((7503+10*i in E)==(power>=1000*(i+1)) for i in range(3))
    deco=7504 if mode==7500 else 7514
    assert (deco in E)==(not special)
    if deco in E:assert E[deco]['anim']==deco+(side==2)
   births+=sum(x['kind']=='explod' and x['allocated'] for x in a['requests'])
   denied+=sum(x['kind']=='explod' and not x['allocated'] for x in a['requests'])
   removed+=sum(len(x['removed']) for x in a['requests'] if x['kind']=='removeexplod')
   modifies+=sum(x['kind']=='modifyexplod' and x['changed'] for x in a['requests'])
  if mode==7510:rejects(lambda:host.tick(side,12,query(mode,side,0)))
# EX threshold is not clamped to one: on a fresh full gauge, the
# original scale=0 stays zero because the modify predicate is false.
for side in (1,2):
 u=ModeEffects(product,pin);u.create(side,7510,side)
 a=u.tick(side,0,query(7510,side,0,1000))
 assert effects(a)[7512]['scale']==[0.,1.] and not any(r['kind']=='modifyexplod'for r in a['requests'])
 assert not u.tick(side,1,query(7510,side,0,1000,special=1))['retired']
 assert u.tick(side,2,query(7510,side,0,1000,special=1))['retired']
 u=ModeEffects(product,pin);u.create(side,7510,side)
 assert not u.tick(side,0,query(7510,side,0,special=1))['retired']
 assert not u.tick(side,1,query(7510,side,0,special=1))['retired']
 assert u.tick(side,2,query(7510,side,0,special=1))['retired']
# Two owners, same IDs; remove-all cannot prune the opposite owner.
h=ModeEffects(product,pin);h.create(1,7500,11);h.create(2,7500,12)
a=h.tick(1,0,query(7500,1,1250));b=h.tick(2,0,query(7500,2,1250))
h.tick(1,1,query(7500,1,1250,hide=1))
snap=json.loads(h.snapshot());assert snap['owners'][0]['effects']==[] and snap['owners'][1]['effects']==b['effects']
rejects(lambda:h.tick(1,1,query(7500,1,1250)))
rejects(lambda:h.tick(1,2,query(7500,2,1250)))
rejects(lambda:h.tick(1,2,query(7510,1,1250)))
rejects(lambda:h.tick(1,2,query(7500,1,3001)))
rejects(lambda:h.create(1,7500,13))
rejects(lambda:ModeEffects(product+b' ',pin))
bad=json.loads(h.snapshot());bad['owners'][1]['effects'][0]['ownerToken']=11
rejects(lambda:ModeEffects(product,pin).restore(wire(bad)))
bad=json.loads(h.snapshot());bad['owners'][1]['effects'][0]['anim']=1234
rejects(lambda:ModeEffects(product,pin).restore(wire(bad)))
bad=json.loads(h.snapshot());bad['owners'][1]['effects'][0]['scale']=[-1.,1.]
rejects(lambda:ModeEffects(product,pin).restore(wire(bad)))
out.write_bytes(product)
print(visits,'source visits',restores,'checkpoint replays',births,'allocations',denied,'denials',removed,'removals',modifies,'scale writes',retired,'retirements',pin)
