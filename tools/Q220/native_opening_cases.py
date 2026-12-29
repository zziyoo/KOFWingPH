"""Two independent actual native opening runs. No later pose is a model input."""
import sys,json,gzip,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
PIN='c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f'
def digest(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','time','anim','air','draw','face','typeText','physicsText','moveText','ctrl','guard','xyvvBits')
def snap(r):return {k:r[k]for k in FIELDS}
def project(root,epochs):
    result=[]
    for ep in epochs:
        e=ep['entry'];name=ep['frames'][0]['native']['route'];who=e['seat'];start=308;stop=e['tick'];assert stop==366
        events={t:[]for t in range(start,stop+1)}
        for l in gzip.open(root/name,'rt',errors='replace'):
            if l.startswith('Q182 '):
                r=json.loads(l[5:]);t=r.get('tick')
                if t in events:events[t].append(r)
        def one(rs,k,seat):
            v=[r for r in rs if r['event']==k and r.get('seat')==seat]
            if len(v)!=1:raise ValueError((name,k,seat,len(v)))
            return v[0]
        frames=[]
        for t in range(start,stop):
            rs=events[t];actors=[]
            inp=[r for r in rs if r['event']=='input'];assert len(inp)==1 and inp[0]['subject']==who
            keys=inp[0]['keys'];assert all(k>=0 and k & ~15==0 for k in keys)
            for seat in (0,1):
                cmd=one(rs,'command',seat);pre=one(rs,'preCollision',seat);end=one(rs,'end',seat)
                if any(r.get('seat')==seat and r['event']=='controller' and any(k in r.get('kind','').lower() for k in ('width','height','playerpush','pushpriority','posadd','posset','sizepush')) for r in rs):raise ValueError('foreign geometry modifier')
                raw=cmd['current'];assert not any(x>0 for x in raw[3:])
                bs=[r for r in rs if r.get('seat')==seat and r['event']=='body' and r['minus']==0]
                if not bs:raise ValueError('missing positive actor body')
                bodies=[]
                for r in bs:
                    if r['state'] not in (0,10,11,20):raise ValueError('foreign opening source body')
                    sites=[x['site']for x in rs if x.get('seat')==seat and x['event']=='controller' and x.get('minus')==0 and x.get('state')==r['state']]
                    bodies.append(dict(before=snap(r),sites=sites,var59=r['var'][59],var55=r['var'][55],var10=r['var'][10],var57=r['var'][57],roundState=r['roundState']))
                actors.append(dict(raw=raw,physical=keys[0 if seat==who else 1],command=snap(cmd),bodies=bodies,pre=snap(pre),hurt=pre['clsn2'],end=snap(end)))
            frames.append(dict(tick=t,actors=actors))
        handoff=[snap(one(events[stop],'command',seat))for seat in (0,1)]
        result.append(dict(route=name,attackerSeat=who,start=start,stop=stop,initial=[v['command']for v in frames[0]['actors']],frames=frames,handoff=handoff))
    return result
if __name__=='__main__':
    r1,r2,src,out=map(Path,sys.argv[1:]);b=src.read_bytes()
    if digest(b)!=PIN:raise ValueError('unreviewed exchange input')
    epochs=json.loads(b)['epochs'];x=project(r1,epochs);y=project(r2,epochs)
    if x!=y or out.exists()or out.resolve().is_relative_to(ROOT):raise ValueError('independent private projections diverge')
    v=wire(dict(format=1,rounds=2,exchangePin=PIN,cases=x));out.write_bytes(v);out.chmod(0o600)
    print(digest(v),len(x),sum(len(q['frames'])for q in x),sum(len(a['bodies'])for q in x for f in q['frames']for a in f['actors']))
