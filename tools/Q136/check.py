"""Ordered quiet root/detector local lifecycle and composed Q134/Q135 source."""
import json,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.opening_tail import tail_tick
from mugen_importer.opening_command import ai_helper_tick
from mugen_importer.opening_product import digest
tail,cmd=(Path(s).read_bytes() for s in sys.argv[1:])
auth,bound=json.loads(tail),json.loads(cmd)
assert auth['prefix']==bound['prefix'] and auth['archive']==bound['archive']
assert auth['negative'][1]['rows'][86]==bound['creators'][1]
facts=dict(seed=1,state=5900,phase=0,time=0,gameTime=30,peerState=5900,peerTime=0,peerName='Clone Zero',peerAuthor='ikaruga',peerYaccel=0.44,
           power=1000,vars=[0]*60,fvars=[0.0]*40,config=[0]*60,menuLive=True,reserveLive=False,modeLive=False,
           aiHelperLive=True,aiHelperAfter=True,aiHelperVar59=-1,markerCount=0,peerMarkerCount=0,peerHide=0,bodyDistance=80)
def rejects(f):
    try:f()
    except (ValueError,KeyError,TypeError):return
    raise AssertionError('unqualified human bank accepted')
# Q134 continues to reject the newly admitted -1 domain by default.
rejects(lambda:tail_tick(tail,digest(tail),facts))
# Actual source detector writes -1 on human + AI-name same pass,
# actual root readback is on the following root visit.
a=ai_helper_tick(cmd,digest(cmd),['a','AI'],0,0,0)
assert a['var59']==-1 and not a['destroyRequested']
b=tail_tick(tail,digest(tail),facts,allow_human_detector=True)
assert b['vars'][59]==-1
assert [r['site'] for r in b['requests'] if r['state']==-1 and r['kind']=='varset' and r.get('slot')==59]==[95]
assert len(b['visits'])==411 and len(b['draws'])==3
a=ai_helper_tick(cmd,digest(cmd),[],0,a['var59'],b['vars'][59])
assert a['destroyRequested']
c=tail_tick(tail,digest(tail),{**facts,'vars':b['vars'],'fvars':b['fvars'],'seed':b['seed'],'aiHelperLive':False,
                           'aiHelperAfter':False,'aiHelperVar59':0},allow_human_detector=True)
assert c['vars'][59]==-1
assert not any(r['kind']=='helper' and r.get('id')==30000 for r in c['requests'])
for change in ({'aiHelperVar59':1},{'aiHelperLive':False,'aiHelperAfter':True,'aiHelperVar59':-1},{'aiHelperLive':False,'aiHelperAfter':False,'aiHelperVar59':-1}):
    rejects(lambda:tail_tick(tail,digest(tail),{**facts,**change},allow_human_detector=True))
print('Q136 root readback and detector retirement; legacy strict domain unchanged')
# Allocation success/failure precedes the helper body. Child absence is
# an observation, not a synthetic native actor. A retry after capacity
# denial must not consume a detector result in the same root pass.
cycles=visits=0
for seed in (1,2,3,191702):
 for phase in (0,1):
  for failed in (False,True):
   f={**facts,'phase':phase,'seed':seed,'aiHelperLive':False,
      'aiHelperAfter':not failed,'aiHelperVar59':0}
   x=tail_tick(tail,digest(tail),f,allow_human_detector=True)
   req,=[r for r in x['requests'] if r['kind']=='helper' and r.get('id')==30000]
   assert req['observedCountAfterRequest']==int(not failed) and x['vars'][59]==0
   visits+=len(x['visits'])
   if failed:
    f.update(vars=x['vars'],fvars=x['fvars'],seed=x['seed'],aiHelperAfter=True)
    x=tail_tick(tail,digest(tail),f,allow_human_detector=True)
    assert x['vars'][59]==0
    visits+=len(x['visits'])
   q=ai_helper_tick(cmd,digest(cmd),['/command'],phase,0,0)
   assert q['var59']==-1
   f.update(vars=x['vars'],fvars=x['fvars'],seed=x['seed'],aiHelperLive=True,aiHelperAfter=True,aiHelperVar59=q['var59'])
   y=tail_tick(tail,digest(tail),f,allow_human_detector=True)
   assert y['vars'][59]==-1 and ai_helper_tick(cmd,digest(cmd),[],phase,-1,-1)['destroyRequested']
   visits+=len(y['visits'])
   f.update(vars=y['vars'],fvars=y['fvars'],seed=y['seed'],aiHelperLive=False,aiHelperAfter=False,aiHelperVar59=0)
   z=tail_tick(tail,digest(tail),f,allow_human_detector=True)
   assert z['vars'][59]==-1 and not any(r['kind']=='helper' and r.get('id')==30000 for r in z['requests'])
   assert z==tail_tick(tail,digest(tail),json.loads(json.dumps(f)),allow_human_detector=True)
   rejects(lambda:tail_tick(tail,digest(tail),{**f,'aiHelperAfter':True},allow_human_detector=True))
   visits+=len(z['visits']);cycles+=1
print(cycles,'strict source logical cycles,',visits,'root visits with deterministic readback')
