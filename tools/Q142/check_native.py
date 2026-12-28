"""Verify private real native traces and digest, not a replay driver."""
from pathlib import Path
import sys,json,hashlib,collections,re
base,first,current,repeat=map(Path,sys.argv[1:])
prefixes=('BIRTH ','STEP ','Q142 ','Q142LIFE ','Q142VAR59 ','Q142READY ')
def lines(path,which):return [s.rstrip('\r\n') for s in path.open(encoding='utf-8',errors='replace') if s.startswith(which)]
def hrows(paths,which):
 h=hashlib.sha256()
 for p in sorted(paths):
  for s in lines(p,which):h.update((s+'\n').encode())
 return h.hexdigest()
assert hrows(base.glob('control-*.log'),('BIRTH ','STEP '))=='638d714f3097527350b96639c3b4367ad359f8b2e60b459c929d17d9cfcece51'
assert hrows(base.glob('terry-*.log'),('BIRTH ','STEP '))=='05054cda88612d695c66e38121b8a08b8b5f61a137168f981f67bc997a04bb1b'
paths=sorted(current.glob('*.log'));assert len(paths)==8
all_ticks=projection=hook_comparisons=transient_count=0
report=[]
for p in paths:
 slot,seat,route=p.stem.split('-');slot=int(slot);seat=int(seat)
 assert lines(p,prefixes)==lines(repeat/p.name,prefixes),'repeat instrumented trace diverged'
 # Independent first build, before the var59/queue hooks were installed.
 orig=[json.loads(s[5:])for s in lines(first/p.name,'Q142 ')]
 full=[json.loads(s[5:])for s in lines(p,'Q142 ')]
 assert len(full)==len(orig)==420*3
 for a,b in zip(orig,full):assert a=={k:v for k,v in b.items()if k!='queue'}
 assert lines(first/p.name,'Q142LIFE ')==lines(p,'Q142LIFE ')
 hook_comparisons+=len(full)
 stages={k:[a for a in full if a['stage']==k]for k in ('pre','finish','tick')}
 for k,rs in stages.items():assert [a['tick']for a in rs]==list(range(420)),k
 ticks=stages['tick'];finish=stages['finish'];all_ticks+=len(ticks)
 if route=='idle':
  q=base/f'terry-{slot}-{seat}.log';assert lines(q,'BIRTH ')==lines(p,'BIRTH ')
  old=lines(q,'STEP ');assert len(old)==360
  for r,s in zip(ticks,old):
   t,ka,kd,seed,*actors=s.split()[1:];assert (r['tick'],r['input'],r['rand'])==(int(t),[int(ka),int(kd)],int(seed))
   for a,raw in zip(r['roots'],actors):
    b=raw.split('/')
    assert len(b)==12
    expected=(int(b[0]),int(b[1]),int(b[2]),b[3]=='true',int(b[4],16),int(b[5],16),int(b[6]),int(b[7]),int(b[8]),int(b[9]),float(b[11]))
    assert tuple(a[k]for k in ('state','time','anim','ctrl','x','vx','life','power','v59','slot','facing'))==expected
   projection+=1
 # Actual root lifeSet transient, no KO at actionFinish.
 life=lines(p,'Q142LIFE ');assert len(life)==(2 if route=='idle'else 3)
 # Values and actual winType arrays on each return.
 for i,s in enumerate(life[:2]):
  m=re.fullmatch(r'Q142LIFE (\d+) (\d+) (\d+) (\d+) (\d+) (\d+) (\d+) (\d+) (\d+) (true|false) (true|false) \[(\d+) (\d+)\] \[(\d+) (\d+)\]',s)
  assert m
  v=list(map(int,m.groups()[:9]))
  assert v==[0,seat,5900,0,0,1000,0,1000,0] if i==0 else v==[0,seat,5900,0,1000,0,1000,0,1000]
  assert m.group(10)==m.group(11)=='true'
  before=[int(m.group(12)),int(m.group(13))];after=[int(m.group(14)),int(m.group(15))]
  win=[0,0];win[1-seat]=6
  assert before==([0,0] if i==0 else win) and after==win
 assert finish[0]['roots'][0]['alive'] and finish[0]['roots'][0]['life']==1000 and finish[0]['roots'][0]['red']==1000
 assert all(q['roots'][0]['alive'] and q['roots'][1]['alive'] for q in finish)
 a=[r['roots'][0]for r in ticks];trans=[(i,x['state'])for i,x in enumerate(a)if i==0 or x['state']!=a[i-1]['state']]
 assert a[0]['marker']==1 and all(x['marker']==1 for x in a)
 first_ctrl=next(i for i,x in enumerate(a)if x['ctrl'])
 assert trans[:2]==[(0,190),(1,193)]
 mode=7510 if slot==1 else 7500
 ui=set();detector={};parents=collections.Counter();reserve=[];transient=[]
 for r in finish:
  idmap={h['id']:h['helperId'] for h in r['helpers']or[] if h['seat']==seat}
  idmap[r['roots'][0]['id']]=0
  for h in r['helpers']or[]:
   if h['seat']!=seat:continue
   if not h['destroyed'] and h['index']>=1 and h['helperId']==9900:reserve.append((r['tick'],h['state'],h['time']))
   if not h['destroyed']:ui.add(h['helperId'])
   if h['helperId']==30000 and h['id']not in detector:
    parent=idmap[h['parent']];detector[h['id']]=(r['tick'],parent,h['destroyed'],h['index'])
    parents[parent]+=1
    if h['destroyed']:transient.append(r['tick'])
 assert set((40000,7600,99999,9900,30000,mode,8100))<=ui
 assert (7530 in ui)==(mode==7500)
 assert reserve[0]==(1,9900,1)
 if route=='idle':
  assert first_ctrl==307 and trans==[(0,190),(1,193),(303,0)]
  assert not transient and parents=={0:1}
  assert all(r[1]==9900 for r in reserve)
  assert not lines(p,'Q142VAR59 ')
 else:
  assert first_ctrl==168 and trans==[(0,190),(1,193),(164,0),(170,200),(193,0)]
  assert a[3]['v59']==0 and a[4]['v59']==-1 and all(x['v59']==-1 for x in a[4:])
  assert ticks[173]['roots'][1]['life']==1500 and ticks[174]['roots'][1]['life']==1454
  assert ticks[-1]['roots'][0]['power']==(46 if slot==4 else 0) and ticks[-1]['roots'][1]['power']==15
  assert [(t,s)for i,(t,s,_) in enumerate(reserve)if i==0 or s!=reserve[i-1][1]]==[(1,9900),(174,9901),(225,9900)]
  assert transient==list(range(5,420)) and parents=={0:1,7600:3,99999:412}
  transient_count+=len(transient)
  v=[list(map(int,s.split()[1:])) for s in lines(p,'Q142VAR59 ')]
  assert len(v)==2 and all(x[0]==4 and x[1]==seat and x[-2:]==[0,-1]for x in v)
  assert v[0][3]==30000 and v[0][6]==0 and v[1][3]==0 and v[1][6]==-1
  q=finish[4]['queue']
  assert q[0]['helperId']==30000 and q[0]['moveType']==131072 and q[1]['helperId']==0
  assert v[0][2]==q[0]['id'] and v[1][2]==finish[4]['roots'][0]['id']
  # Marked detectors are excluded from live counts but their actual slots
  # physically become -1 only during subsequent charUpdate pruning.
  for t in range(5,420):
   fs=[h for h in finish[t]['helpers']or[] if h['seat']==seat and h['helperId']==30000 and h['destroyed']and h['index']>=0]
   tick={h['id']:h for h in ticks[t]['helpers']or[] if h['seat']==seat}
   assert fs and all(tick[h['id']]['index']==-1 for h in fs)
 report.append(dict(slot=slot,seat=seat,route=route,ctrl=first_ctrl,transitions=trans,detectors=len(detector),transient=len(transient)))
assert all_ticks==3360 and projection==1440 and hook_comparisons==10080 and transient_count==1660
out=dict(original_control_ticks=2104,original_terry_ticks=2880,observed_ticks=all_ticks,baseline_projection_ticks=projection,
         common_hook_snapshots=hook_comparisons,repeat_digest=hrows(paths,prefixes),transient_detectors=transient_count,routes=report)
print(json.dumps(out,ensure_ascii=False,indent=2))
