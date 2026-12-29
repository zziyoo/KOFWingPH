"""Private native body/host observations after the exact Q206 landing handoff."""
import sys,json,hashlib,collections
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/Q188'))
from native_body_cases import observations,demand
PARENT='20ca847638b40a7043390e97a6c1c21ae7f6c3d878e41b349f03cd7c10b83f17'
KEYS=('state','time','anim','air','animTime','ctrl','face','prev','rng','xyvvBits','typeText','physicsText','moveText','life')
def snap(d):return {k:d[k]for k in KEYS}
def main():
    proof,parent,out=map(Path,sys.argv[1:]);data=parent.read_bytes();demand(hashlib.sha256(data).hexdigest()==PARENT,'foreign Q206 parent')
    doc=json.loads(data);cases=[];stats=collections.Counter();dig=hashlib.sha256()
    for ep in doc['cases']:
        name=ep['route'];seat=ep['seat'];start=ep['frames'][-1]['tick'];a,z=(observations(proof/run/name)for run in ('run1','run2'));demand(a==z,'native repeat mismatch');dig.update(name.encode()+b'\n'+a)
        grouped=collections.defaultdict(list)
        for line in a.splitlines():
            if not line.startswith(b'Q182 '):continue
            d=json.loads(line[5:]);t=d['tick']
            if d.get('seat')==seat and start<=t<start+40:grouped[t].append(d)
        seq=[]
        for t in range(start,start+40):
            rows=grouped[t];bodies=[]
            bs=[d for d in rows if d['event']=='body'and d['state']in (5100,5101)];demand(len(bs)in (1,2),'foreign source landing body count')
            for b in bs:
                state=b['state'];bk=b['seq'];later=[d for d in rows if d['seq']>bk];sites=[d['site']for d in later if d['event']=='controller'and d.get('minus')==0 and d['state']==state];draws=[d for d in later if d['event']=='random'and d.get('minus')==0 and d['state']==state];target=next((d for d in later if d['event']=='state' and d['state']==(5101 if state==5100 else 5110)),None)
                demand(not draws,'unexpected source-local RNG');bodies.append(dict(body=snap(b),sites=sites,var4=b['var'][4],target=None if target is None else snap(target)));stats['bodies']+=1
            pre,=[d for d in rows if d['event']=='preCollision'];end,=[d for d in rows if d['event']=='end'];demand(pre['xyvvBits']==end['xyvvBits'],'external motion intervention')
            seq.append(dict(tick=t,bodies=bodies,pre=snap(pre),end=snap(end)));stats['ticks']+=1
            if bodies[-1]['target'] is not None:
                demand(bodies[-1]['target']['state']==5110 and end['state']==5110,'missing second landing');stats['returns']+=1;break
        else:raise ValueError('unclosed landing/bounce')
        q206=ep['frames'][-1]['target'];first=seq[0]['bodies'][0]['body'];demand(first['state']==5100 and first['time']==0 and first['prev']==5071 and first['xyvvBits']==q206['xyvvBits']and first['anim']==q206['anim'] and first['air']==q206['air'],'missing Q206 handoff')
        cases.append(dict(route=name,seat=seat,frames=seq));stats['cases']+=1
    demand(stats['cases']==4 and stats['returns']==4,'foreign bounce count')
    payload=json.dumps(dict(parent=PARENT,native=doc['native'],subsetDigest=dig.hexdigest(),stats=dict(stats),cases=cases),sort_keys=True,separators=(',',':')).encode();demand(not out.exists()and not out.resolve().is_relative_to(ROOT),'private fresh output');out.write_bytes(payload);out.chmod(0o600);print(dict(stats),hashlib.sha256(payload).hexdigest())
if __name__=='__main__':main()
