"""Original Reserve's first quiet body; no native actor/render claim."""
import sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs
from mugen_importer.source_ir import build_ir
from mugen_importer.opening_product import digest
from mugen_importer.opening_reserve import compile_reserve,reserve_first
from mugen_importer.opening_tail import tail_tick
archive,engine,actor,out,tail=map(Path,sys.argv[1:])
tail=tail.read_bytes()
s,a,g,p=archive_inputs(archive,act_request='1');assert not g
ir=build_ir(s,a);actor=actor.read_bytes()
product=compile_reserve(ir,actor,engine,p['zipSha256']);pin=digest(product)
assert product==compile_reserve(ir,actor,engine,p['zipSha256'])
for side in (1,2):
 for phase in (0,1):
  for seed in (1,191702):
   f=dict(side=side,phase=phase,seed=seed,rootLife=1000,peerLife=1500,parentFvars=[0.]*40)
   q=reserve_first(product,pin,f)
   assert len(q['visits'])==59 and q['seed']==seed and q['draws']==[]
   assert q['vars'][1:9]==[4,0,5,0,0,0,6,0]
   assert q['vars'][33]==q['vars'][22]==1
   assert q['vars'][41:45]==([4,0,5,0] if side==1 else [0,0,6,0])
   assert q['vars'][10:12]==[1500,1000]
   assert q['parentFvars'][30:40]==[0.]*8+[1.,1.]
   assert [x['site'] for x in q['requests'] if x['kind']=='parentvarset']==[30,31]
   assert [x['anim'] for x in q['requests'] if x['kind']=='explod']==([30050,30040] if side==1 else [30060,30000])
   assert [x['pos'] for x in q['requests'] if x['kind']=='explod']==[[-70 if side==1 else 70,0],[0,0]]
   assert [x['site'] for x in q['requests'] if x['kind']=='turn']==([41] if side==1 else [])
   assert q['requests'][-1]['site']==57
# Parent already ran its source negative body; the child must preserve
# all its pre-existing float factors rather than replace the parent's bank.
facts=dict(seed=1,state=5900,phase=0,time=0,gameTime=30,peerState=5900,peerTime=0,peerName='Clone Zero',peerAuthor='ikaruga',peerYaccel=.44,
   power=1000,vars=[0]*60,fvars=[0.0]*40,config=[5 if i==1 else 1 if i in (2,3,10) else 0 for i in range(60)],
   menuLive=True,reserveLive=False,modeLive=False,aiHelperLive=True,aiHelperAfter=True,aiHelperVar59=0,
   markerCount=0,peerMarkerCount=0,peerHide=0,bodyDistance=80)
root=tail_tick(tail,digest(tail),facts)
assert [r['id'] for r in root['requests'] if r['kind']=='helper']==[9900]
child=reserve_first(product,pin,dict(side=1,phase=0,seed=root['seed'],rootLife=1000,peerLife=1500,parentFvars=root['fvars']))
assert child['parentFvars'][:38]==root['fvars'][:38]
follow={**facts,'vars':root['vars'],'fvars':child['parentFvars'],'seed':root['seed'],'reserveLive':True}
try:tail_tick(tail,digest(tail),follow)
except ValueError:pass
else:raise AssertionError('legacy admitted Reserve flags')
next_root=tail_tick(tail,digest(tail),follow,allow_reserve_flags=True)
assert next_root['fvars'][38:40]==[1.,1.] and len(next_root['visits'])==411
assert not any(r['kind']=='helper' and r.get('id')==9900 for r in next_root['requests'])
def reject(f):
    try:f()
    except (ValueError,KeyError,TypeError):return
    raise AssertionError('unproved Reserve scope accepted')
f=dict(side=1,phase=0,seed=1,rootLife=1000,peerLife=1500,parentFvars=[0.]*40)
for change in ({'side':3},{'phase':2},{'rootLife':0},{'peerLife':0},{'parentFvars':[0.]*38+[1.,1.]}):
    reject(lambda:reserve_first(product,pin,{**f,**change}))
reject(lambda:reserve_first(product+b' ',pin,f))
reject(lambda:compile_reserve(ir,actor,engine,'0'*64))
reject(lambda:tail_tick(tail,digest(tail),{**follow,'reserveLive':False},allow_reserve_flags=True))
out.write_bytes(product)
print('9 actual Reserve first bodies,531 source visits,18 parent flag writes,18 effect requests,0 RNG draws,8 refusals',pin)
