"""Direct native guard-distance/control observation; exact parent replay proof."""
import sys,json,hashlib,collections
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];sys.path.insert(0,str(ROOT/'tools/Q188'))
from native_body_cases import observations,demand
PARENT='d137b0afe4dfc93869d93fb94a492edd836f86efdd2e4a83a7d37d2e68dd2a27'
KEYS=('state','time','anim','air','animTime','ctrl','face','prev','xyvvBits','typeText','physicsText','moveText','guard','life','q212GuardFacts')
def snap(d):return {k:d[k]for k in KEYS}
def main():
    old,extended,parent,out=map(Path,sys.argv[1:]);payload=parent.read_bytes();demand(hashlib.sha256(payload).hexdigest()==PARENT,'foreign Q204 parent');doc=json.loads(payload);cases=[];stats=collections.Counter();digest=hashlib.sha256()
    for ep in doc['cases']:
        name=ep['route'];seat=ep['seat'];start=ep['frames'][-1]['tick'];o,o2=(observations(old/run/name)for run in ('run1','run2'));a,z=(observations(extended/run/name)for run in ('run1','run2'));demand(o==o2 and a==z,'native repeats diverge');digest.update(name.encode()+b'\n'+a)
        ol=o.splitlines();nl=a.splitlines();demand(len(ol)==len(nl),'observer changed event count');group=collections.defaultdict(list)
        for x,y in zip(ol,nl):
            if x.startswith(b'BIRTH '):demand(x==y,'birth changed');continue
            prior=json.loads(x[5:]);v=json.loads(y[5:]);c=v.copy();facts=c.pop('q212GuardFacts',None);demand(c==prior,'original native observation changed');stats['rows']+=1
            if facts is not None:stats['guardSamples']+=1
            if v.get('seat')==seat and v['tick'] in (start,start+1):group[v['tick']].append(v)
        seq=[]
        for t in (start,start+1):
            rows=group[t];cmd,=[v for v in rows if v['event']=='command'];buttons={bytes.fromhex(n).decode():count for n,count in cmd['commands']};bodyseq=[];bs=[v for v in rows if v['event']=='body'and v['state']in (130,131,140)];demand(len(bs)in (0,1,2),'unexpected native guard body count')
            for j,b in enumerate(bs):
                bound=bs[j+1]['seq']if j+1<len(bs)else 10**18;later=[v for v in rows if b['seq']<v['seq']<bound];sites=[v['site']for v in later if v['event']=='controller'and v.get('minus')==0 and v['state']==b['state']];tr=next((v for v in later if v['event']=='state'and v['state']==140 and b['state']in (130,131)),None);bodyseq.append(dict(body=snap(b),sites=sites,var59=b['var'][59],var55=b['var'][55],transfer=None if tr is None else snap(tr)));stats['bodies']+=1
            end,=[v for v in rows if v['event']=='end'];pre,=[v for v in rows if v['event']=='preCollision'];demand(pre['xyvvBits']==end['xyvvBits'],'outside push')
            roots=[v for v in rows if v['event']=='state'and v['state']in (20,11,0)];final=roots[0]if roots else None
            phase=None if final is None else 'postbody' if bs and final['seq']>bs[-1]['seq'] else 'prepare'
            seq.append(dict(tick=t,command=snap(cmd),raw=cmd['current'],holdBack=buttons.get('holdback',0)>0,holdDown=buttons.get('holddown',0)>0,bodies=bodyseq,pre=snap(pre),end=snap(end),target=None if final is None else snap(final),phase=phase));stats['ticks']+=1
        first,second=seq;target=ep['frames'][-1]['target'];b=first['bodies'][0]['body'];demand(b['state']==target['state']and b['time']==0 and b['prev']==target['prev'] and b['xyvvBits']==target['xyvvBits']and b['anim']==target['anim']and b['air']==target['air'],'missing Q204 handoff')
        demand(first['end']['state']==140 and second['target']is not None and second['target']['ctrl'],'missing real release')
        stats['prepare'if second['phase']=='prepare'else'postbody']+=1;stats['returns']+=1;cases.append(dict(route=name,seat=seat,entry=target,frames=seq));stats['cases']+=1
    demand(stats['cases']==12 and stats['prepare']==4 and stats['postbody']==8,'scope discrepancy');data=json.dumps(dict(parent=PARENT,native=doc['native'],digest=digest.hexdigest(),stats=dict(stats),cases=cases),sort_keys=True,separators=(',',':')).encode();demand(not out.exists() and not out.resolve().is_relative_to(ROOT),'private fresh output');out.write_bytes(data);out.chmod(0o600);print(dict(stats),hashlib.sha256(data).hexdigest())
if __name__=='__main__':main()
