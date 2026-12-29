"""Extend exact native Q208 proof with direct observer-only sysvar samples."""
import sys,json,hashlib,collections
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/Q188'))
from native_body_cases import observations,demand
PARENT='7ddbf4a309dd0154f13fa6749fa64da4c099917a3b0053c5e0d1f0df99dcd2a4'
KEYS=('state','time','anim','air','animTime','ctrl','face','prev','rng','xyvvBits','typeText','physicsText','moveText','life','q210SysVars')
def snap(d):return {k:d[k]for k in KEYS}
def main():
    original,extended,parent,out=map(Path,sys.argv[1:]);payload=parent.read_bytes();demand(hashlib.sha256(payload).hexdigest()==PARENT,'foreign Q208 parent')
    doc=json.loads(payload);stats=collections.Counter();cases=[];dig=hashlib.sha256()
    for ep in doc['cases']:
        name=ep['route'];seat=ep['seat'];start=ep['frames'][-1]['tick'];old,old2=(observations(original/run/name)for run in ('run1','run2'));a,z=(observations(extended/run/name)for run in ('run1','run2'));demand(old==old2 and a==z,'native repetition mismatch');dig.update(name.encode()+b'\n'+a)
        oldlines=old.splitlines();newlines=a.splitlines();demand(len(oldlines)==len(newlines),'observer changed native event count');grouped=collections.defaultdict(list)
        for l,m in zip(oldlines,newlines):
            if l.startswith(b'BIRTH '):demand(l==m,'observer changed character birth');continue
            o=json.loads(l[5:]);v=json.loads(m[5:]);content=v.copy();sysvars=content.pop('q210SysVars',None);demand(content==o,'observer changed original native facts');stats['originalRows']+=1
            if sysvars is not None:stats['sysvarSamples']+=1
            if v.get('seat')==seat and start<=v['tick']<start+70:grouped[v['tick']].append(v)
        seq=[]
        for t in range(start,start+70):
            rows=grouped[t];bs=[d for d in rows if d['event']=='body'and d['state']in (5110,5120)];demand(len(bs)in (1,2,3),'foreign down body count');bodies=[]
            for i,b in enumerate(bs):
                state=b['state'];bk=b['seq'];bound=bs[i+1]['seq']if i+1<len(bs)else 10**18;later=[d for d in rows if bk<d['seq']<bound];sites=[d['site']for d in later if d['event']=='controller'and d.get('minus')==0 and d['state']==state];draws=[d for d in later if d['event']=='random'and d.get('minus')==0 and d['state']==state];target=next((d for d in later if d['event']=='state'and d['state']in (5110,5120,0)and d['state']!=state),None)
                demand(not draws,'unexpected source-local RNG');bodies.append(dict(body=snap(b),sites=sites,target=None if target is None else snap(target)));stats['bodies']+=1
            pre,=[d for d in rows if d['event']=='preCollision'];end,=[d for d in rows if d['event']=='end'];demand(pre['xyvvBits']==end['xyvvBits'],'outside motion');seq.append(dict(tick=t,bodies=bodies,pre=snap(pre),end=snap(end)));stats['ticks']+=1
            if bodies[-1]['target'] is not None and bodies[-1]['target']['state']==0:
                demand(end['state']==0 and end['ctrl'],'missing standing control');stats['returns']+=1;break
        else:raise ValueError('unclosed original down/getup')
        q208=ep['frames'][-1]['bodies'][-1]['target'];first=seq[0]['bodies'][0]['body'];demand(first['state']==5110 and first['time']==0 and first['prev']==5101 and first['xyvvBits']==q208['xyvvBits']and first['anim']==q208['anim']and first['air']==q208['air'],'missing Q208 handoff')
        cases.append(dict(route=name,seat=seat,frames=seq));stats['cases']+=1
    demand(stats['cases']==4 and stats['returns']==4,'foreign down count');result=json.dumps(dict(parent=PARENT,native=doc['native'],extendedDigest=dig.hexdigest(),stats=dict(stats),cases=cases),sort_keys=True,separators=(',',':')).encode();demand(not out.exists()and not out.resolve().is_relative_to(ROOT),'private fresh output');out.write_bytes(result);out.chmod(0o600);print(dict(stats),hashlib.sha256(result).hexdigest())
if __name__=='__main__':main()
