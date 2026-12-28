"""Real-source root prefix and same-pass positive body composition; no native actor claim."""
import sys,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.opening_product import digest,rand
from mugen_importer.opening_negative import execute_prefix
from mugen_importer.opening_tail import tail_tick
from mugen_importer.opening_pass import OpeningPass
from mugen_importer.opening_config import config_tick
from mugen_importer.opening_menu import menu_tick
from mugen_importer.opening_command import ai_helper_tick,source_body
from mugen_importer.opening_modes import ModeEffects
from mugen_importer.opening_reserve import reserve_first
prefix,opening,tail,menu,command,reserve,modes=(Path(p).read_bytes() for p in sys.argv[1:])
mp,cp,rp,mop=map(digest,(menu,command,reserve,modes))
command_doc=json.loads(command)
assert len({json.loads(x)['archive'] for x in (prefix,opening,tail,menu,command,reserve,modes)})==1
pp,op,tp=map(digest,(prefix,opening,tail))
host=OpeningPass(prefix,pp,opening,op,tail,tp)
def reject(f):
 try:f()
 except (ValueError,KeyError,TypeError):return
 raise AssertionError('unproved root observation')
def root(pal=1,side=1):
 return dict(pal=pal,side=side,state=5900,time=0,animation=0,air=0,phase=0,life=1000,vars=[0]*60)
IDS=(78412,40000,7600,99999)
cases=visits=0
for pal in (1,4,7,12):
 for side in (1,2):
  for mask in range(16):
   counts={str(i):int(bool(mask&(1<<j)))for j,i in enumerate(IDS)}
   f=root(pal,side);f['vars'][55]=2;f['vars'][1]=8;f['vars'][2]=7;f['vars'][5]=1;f['vars'][9]=4
   f.update(counts=counts,allocations={str(i):True for i in IDS if not counts[str(i)]},lifeReadbacks=[])
   a=host.prefix_tick(f)
   assert a==host.prefix_tick(json.loads(json.dumps(f))) and len(a['visits'])==33
   assert a['vars'][55]==a['vars'][1]==a['vars'][2]==a['vars'][5]==0 and a['vars'][9]==4
   expected=[i for i in IDS if not counts[str(i)]]
   assert [r['id']for r in a['requests'] if r['kind']in ('helper','explod')]==expected
   assert all(a['counts'][str(i)]==1 for i in IDS)
   if mask in (0,15):
    old=execute_prefix(prefix,pp,dict(pal=pal,side=side,existing=mask==15,life=f['life'],vars=f['vars']))
    assert a['vars']==old['vars'] and a['visits']==old['visits']
   for r in a['requests']:
    if r['kind']=='explod':assert r['allocated'] and not r['spritePresent']
   visits+=len(a['visits']);cases+=1
# Explicit missing marker is not assumed to allocate or render.
f=root();f.update(counts={str(i):0 for i in IDS},allocations={str(i):False for i in IDS},lifeReadbacks=[])
a=host.prefix_tick(f);assert not any(a['counts'].values())
assert host.prefix_tick(f)==a
# A later intro phase does not recreate menu7600, but may retry other
# absent helpers; human -1 remains admitted.
f=root();f.update(state=191,time=10,animation=191,air=1,phase=1,counts={str(i):0 for i in IDS},allocations={str(i):True for i in IDS if i!=7600},lifeReadbacks=[])
f['vars'][59]=-1
a=host.prefix_tick(f)
assert a['vars'][59]==-1 and [r['id']for r in a['requests']if r['kind']in ('helper','explod')]==[78412,40000,99999]
f['vars'][39]=1;f['lifeReadbacks']=[249]
assert host.prefix_tick(f)['life']==249
reject(lambda:host.prefix_tick({**f,'lifeReadbacks':[1000]}))
reject(lambda:host.prefix_tick({**f,'allocations':{**f['allocations'],'7600':True}}))
reject(lambda:host.prefix_tick({**f,'phase':2}))
reject(lambda:host.prefix_tick({**f,'state':200}))
reject(lambda:OpeningPass(prefix+b' ',pp,opening,op,tail,tp))

# Compose actual root negative phases with the native-positive transfer
# boundary: 5900->190 time0 executes in the *same* observed root pass;
# 190 time1->191/192/193 time0 also executes in that same positive pass.
# Root and peer observations stay explicit. Caller chooses menu release
# observation, not an inferred native schedule.
steps=draws=positive=voices=returns=replays=all_cfg=all_menu=all_cmd=all_mode=all_ai=reserve_bodies=0
states=set()
for seed in (1,2,3):
 for side in (1,2):
  f=root(1 if side==2 else 4,side);f.update(seed=seed,power=1000,fvars=[0.]*40)
  counts={str(i):0 for i in IDS};menu_release=None;config=[0]*60;config_effects=[];menu_local=[0]*60;menu_effects=[];reserve_live=mode_live=ai_live=False;ai_local=0;config_visits=menu_visits=0;cmd_vars=[0]*60;cmd_fvars=[0.]*40;mode_host=None;mode_time=0
  for t in range(400):
   f['phase']=0 if t<3 else 1
   allocations={str(i):True for i in IDS if counts[str(i)]==0 and (i!=7600 or f['phase']==0)}
   x={**f,'counts':counts,'allocations':allocations,'lifeReadbacks':[],
       'gameTime':t,'peerState':191,'peerTime':t,'peerName':'Clone Zero','peerAuthor':'ikaruga','peerYaccel':.44,
       'config':config,
       'reserveLive':reserve_live,'modeLive':mode_live,'aiHelperLive':ai_live,'aiHelperAfter':ai_live or f['vars'][59]==0,'aiHelperVar59':ai_local if ai_live else 0,
       'peerMarkerCount':0,'peerHide':0,'bodyDistance':80,'explod78000':0,'enemy24':0,
       'positiveLifeReadbacks':[0,1000] if f['state']==5900 else []}
   if x['state']==0:break
   if t==0 and seed==1 and side==1:
    reject(lambda:host.root_pass({**x,'unproved':True}))
    reject(lambda:host.root_pass({**x,'config':[5 if i==1 else 1 if i in (2,3,10) else 0 for i in range(60)]}))
    reject(lambda:host.root_pass({**x,'positiveLifeReadbacks':[1,1000]}))
    reject(lambda:host.root_pass({**x,'allocations':{**x['allocations'],'40000':False}}))
   q=host.root_pass(x)
   if t<3 or t%16==0 or q['positive']['terminal']:
    r=host.root_pass(json.loads(json.dumps(x)));assert q==r;replays+=1
   assert len(q['prefix']['visits'])==33 and len(q['tail']['visits'])==411
   rr=f['seed']
   for lo,hi in ((0,2),(0,999),(0,999)):rr,_=rand(rr,lo,hi)
   assert q['tail']['seed']==rr and len(q['tail']['draws'])==3
   states.update(p['state']for p in q['positive']['bodies'])
   if t==0:
    assert [p['state'] for p in q['positive']['bodies']]==[5900,190]
    assert q['after']['state']==190 and q['after']['time']==1
   if t==1:
    assert len(q['positive']['bodies'])==2 and q['positive']['bodies'][0]['state']==190 and q['after']['state'] in (191,192,193) and q['after']['time']==1
   assert q['after']['life']==1000
   counts=q['prefix']['counts'];f=q['after']
   steps+=1;draws+=len(q['tail']['draws'])+len(q['positive']['draws'])
   positive+=sum(len(p['visits']) for p in q['positive']['bodies'])
   voices+=sum(r['kind']=='playsnd'for p in q['positive']['bodies']for r in p['requests'])
   if q['positive']['terminal']:
    assert menu_release is not None and t>=menu_release and f['state']==0 and f['time']==0
    returns+=1;break
   # Exercise the actual already-proven ordered source bodies after the
   # root's positive pass, with explicit successful request observations.
   # This is a bounded logical scheduler, not a native CharList.
   configq=config_tick(prefix,pp,dict(side=side,root=f['vars'],local=config,explods=config_effects,rootState=f['state'],peerState=191,time=t,peerTime=t),allow_human_detector=True)
   config=configq['local'];f['vars']=configq['root'];config_visits+=len(configq['visits']);all_cfg+=len(configq['visits'])
   for e in configq['requests']:
    if e['kind']=='explod':config_effects.append(e['id'])
    elif e['kind']=='removeexplod' and e['id'] in config_effects:config_effects.remove(e['id'])
   if counts['7600']:
    mq=menu_tick(menu,mp,dict(side=side,pal=f['pal'],time=t,roundstate=f['phase'],rootX=-40 if side==1 else 40,p2dist=80 if side==1 else -80,commands=['start'] if t==7 else [],explods=menu_effects,config=config,root=f['vars'],local=menu_local))
    f['vars']=mq['root'];menu_local=mq['local'];menu_visits+=len(mq['visits']);all_menu+=len(mq['visits'])
    for e in mq['requests']:
     if e['kind']=='explod':menu_effects.append(e['id'])
     elif e['kind']=='removeexplod' and e['id'] in menu_effects:menu_effects.remove(e['id'])
    if mq['destroyRequested']:counts['7600']=0;menu_release=t
   assert counts['99999']==1
   cq=source_body(command_doc,command_doc['commandBody'],cmd_vars,cmd_fvars,['a'] if t==4 else [],-40 if side==1 else 40,80 if side==1 else -80,f['phase'],f['vars'][59])
   cmd_vars=cq['vars'];cmd_fvars=cq['fvars'];all_cmd+=len(cq['visits'])
   for e in q['tail']['requests']:
    if e['kind']!='helper':continue
    if e['id']==9900:
     assert not reserve_live;reserve_live=True
     rq=reserve_first(reserve,rp,dict(side=side,phase=f['phase'],seed=f['seed'],rootLife=f['life'],peerLife=1500,parentFvars=f['fvars']))
     f['fvars']=rq['parentFvars'];reserve_bodies+=1
    elif e['id'] in (7500,7510):
     assert not mode_live and not counts['7600'];mode_live=True
     mode_host=ModeEffects(modes,mop);mode_host.create(side,e['id'],side)
    elif e['id']==30000:
     assert not ai_live and e['observedCountAfterRequest']==1;ai_live=True
   if mode_live:
    assert mode_host is not None
    mode=7500+10*f['vars'][9]
    hq=mode_host.tick(side,mode_time,dict(mode=mode,side=side,rootPower=f['power'],rootGauge=f['fvars'][9],rootHide=f['vars'][37],rootSpecial=f['vars'][40],deniedBirthSites=[]))
    assert hq['effects']==[] and not hq['retired'];mode_time+=1;all_mode+=len(hq['visits'])
   if ai_live:
    aq=ai_helper_tick(command,cp,['a','AI'] if t==4 else [],f['phase'],ai_local,f['vars'][59])
    ai_local=aq['var59'];all_ai+=len(aq['visits'])
    if aq['destroyRequested']:ai_live=False;ai_local=0
  else:raise AssertionError('no source return')
  assert menu_release==7 and f['vars'][59]==-1 and reserve_live and mode_live
  print('source path',seed,side,'terminal',t,'config',config_visits,'menu',menu_visits,flush=True)
assert returns==6 and voices==6 and states=={5900,190,191,192,193}
print(cases,'prefix observation cases',visits,'prefix visits',steps,'composed root passes',steps*444,'negative site visits',positive,'positive sites',draws,'shared-source draws',voices,'voices',returns,'terminal requests')

print(replays,'sampled deterministic input replays',all_cfg,'Config sites',all_menu,'menu sites',all_cmd,'command helper sites',all_mode,'mode sites',all_ai,'detector sites',reserve_bodies,'actual Reserve first bodies')
