"""Root-tail ordered allocation against pinned capacity/mark/release semantics."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.opening_actor import OpeningActors
from mugen_importer.opening_product import digest,wire
from mugen_importer.opening_slots import RootSlots
from mugen_importer.opening_modes import ModeEffects
from mugen_importer.opening_reserve import reserve_first
tail,cmd,actor,prefix,menu,modes,reserve=(Path(x).read_bytes() for x in sys.argv[1:])
rp=digest(reserve); assert json.loads(reserve)['actor']==digest(actor)
tp,cp,ap,mp=map(digest,(tail,cmd,actor,modes))
def old():
 h=OpeningActors(actor,ap,prefix,menu,3)
 # Source prefix selects modes from actual distinct slots.
 h.create(1,4,-40);h.create(2,1,40)
 for side in (1,2):h.configure(side)
 for t in range(8):
  for side in (1,2):
   q=h.menu(side,t,0 if t<3 else 1,['start'] if t==7 else [],50 if side==1 else -50)
   if t==7:assert q['destroyRequested']
 return h
h=old();counts=visits=steps=restores=refused=reserve_bodies=0
def reject(f):
 global refused
 try:f()
 except (ValueError,KeyError,TypeError):refused+=1;return
 raise AssertionError('unproved slot observation')
for cap in (3,4,5,6):
 x=RootSlots(tail,tp,cmd,cp,h,cap)
 assert x.count(1,7600)==x.count(2,7600)==0
 for side in (1,2):
  # Source root and Config bank from previous actual owner state.
  f=dict(seed=1,state=191,phase=1,time=8,gameTime=30,peerState=191,peerTime=8,peerName='Clone Zero',peerAuthor='ikaruga',peerYaccel=.44,
       power=1000,vars=h._root(side)['bank'],fvars=[0.0]*40,markerCount=0,peerMarkerCount=0,peerHide=0,bodyDistance=80)
  mode=7500 if f['vars'][9]==0 else 7510
  assert mode==(7500 if side==1 else 7510)
  def run():
   global steps,restores,visits,reserve_bodies
   snap=x.snapshot();z=RootSlots(tail,tp,cmd,cp,h,cap);z.restore(snap)
   a=x.root_pass(side,f);b=z.root_pass(side,json.loads(json.dumps(f)))
   assert a==b and x.snapshot()==z.snapshot();steps+=1;restores+=1;visits+=len(a['source']['visits'])
   f.update(vars=a['source']['vars'],fvars=a['source']['fvars'],seed=a['source']['seed'],time=f['time']+1,gameTime=f['gameTime']+1,peerTime=f['peerTime']+1)
   if a['source']['powerRequest'] is not None:f['power']=a['source']['powerRequest']
   if any(q['allocated'] and q['sourceId']==9900 for q in a['allocations']):
    body=reserve_first(reserve,rp,dict(side=side,phase=f['phase'],seed=f['seed'],rootLife=1000,peerLife=1500,parentFvars=f['fvars']))
    assert body['parentFvars'][:38]==f['fvars'][:38] and body['parentFvars'][38:40]==[1.,1.]
    f['fvars']=body['parentFvars'];reserve_bodies+=1
   return a
  a=run()
  if cap<6:reject(lambda:x.root_pass(side,{**f,'gameTime':f['gameTime']-1}))
  assert [q['sourceId']for q in a['allocations']]==[9900,mode,30000]
  assert [q['allocated']for q in a['allocations']]==[cap>=4,cap>=5,cap>=6]
  # DestroySelf has hidden menu from NumHelper already; no slot reuse
  # until explicit later physical pruning (the native kernel proves this).
  assert all(q['slot']!=2 for q in a['allocations'] if q['allocated'])
  if cap==6:assert x.detector_pass(side,[],phase=1)['var59']==0
  token,= [q['token'] for q in json.loads(x.snapshot())['owners'][side-1]['slots'] if q['sourceId']==7600]
  reject(lambda:x.release(side,99999,token))
  reject(lambda:x.release(side,7600,token+999))
  x.release(side,7600,token)
  b=run()
  expected={3:[(9900,True),(mode,False),(30000,False)],
            4:[(mode,True),(30000,False)],5:[(30000,True)],6:[]}[cap]
  assert [(q['sourceId'],q['allocated']) for q in b['allocations']]==expected
  if expected:assert b['allocations'][0]['slot']==2
  if cap>=4:
   # Acquired actual mode source and first body receives the source's hide bit.
   alloc=[q for q in a['allocations']+b['allocations'] if q['sourceId']==mode and q['allocated']]
   m,=alloc
   host=ModeEffects(modes,mp);host.create(side,mode,m['token'])
   body=host.tick(side,0,dict(mode=mode,side=side,rootPower=f['power'],rootGauge=f['fvars'][9],rootHide=b['source']['vars'][37],rootSpecial=0,deniedBirthSites=[]))
   assert body['effects']==[]
  if cap>=5:
   q=x.detector_pass(side,['a','AI'],phase=1)
   assert q['var59']==-1 and not q['destroyRequested']
   c=run();assert c['source']['vars'][59]==-1
   ai=x.detector_pass(side,[],phase=1);assert ai['destroyRequested'] and x.count(side,30000)==0
   d=run();assert d['source']['vars'][59]==-1 and not d['allocations']
   # No recreate because original root no longer needs the detector.
   q,=[q for q in json.loads(x.snapshot())['owners'][side-1]['slots'] if q['sourceId']==30000]
   assert q['status']=='marked'
   x.release(side,30000,q['token'])
   e=run();assert not e['allocations'] and e['source']['vars'][59]==-1
  else:
   reject(lambda:x.detector_pass(side,[],phase=1))
  assert f['fvars'][38:40]==[1.,1.]
  counts+=1
 bad=json.loads(x.snapshot());bad['owners'][0]['slots'][0]['token']=9999
 reject(lambda:RootSlots(tail,tp,cmd,cp,h,cap).restore(wire(bad)))
 bad=json.loads(x.snapshot());bad['owners'][0]['slots'][0]['status']='free'
 reject(lambda:RootSlots(tail,tp,cmd,cp,h,cap).restore(wire(bad)))
print(counts,'owner capacity paths',reserve_bodies,'actual first Reserve bodies',steps,'root passes',visits,'source visits',restores,'checkpoint comparisons',refused,'refusals')
