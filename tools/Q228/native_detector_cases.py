"""Project root latch input/output and round phase from both authorized actual runs."""
from pathlib import Path
import gzip,json,hashlib,sys

def h(b):return hashlib.sha256(b).hexdigest()
def one(root,run,route,manifest):
    path=root/run/(route+'.log.gz');assert h(path.read_bytes())==manifest[path.name]['raw'][int(run[-1])-1]
    ticks={}
    with gzip.open(path,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick'];s=x.get('seat');ev=x['event']
            if t>=366:break
            if t<308:continue
            if s not in (0,1) or x.get('owner')!=s or x.get('id')not in (56,57):continue
            k=t,s
            if ev=='pre-1':
                assert k not in ticks;ticks[k]=dict(tick=t,seat=s,phase=x['selectorRound'],prior=x['var'][59])
            elif ev=='end':
                assert k in ticks and 'after' not in ticks[k];ticks[k]['after']=x['var'][59]
    out=[ticks[t,s]for t in range(308,366)for s in (0,1)];assert len(ticks)==116 and all('after'in z for z in out)
    return dict(route=route,frames=out)
def run(root):
    m=(root/'manifest.json').read_bytes();manifest=json.loads(m);routes=[f'{s}-{b}-{d}'for s in range(2)for b in 'xyab'for d in ('near','far','back','downback')]
    a=[one(root,'run1',r,manifest)for r in routes];b=[one(root,'run2',r,manifest)for r in routes];assert a==b
    return json.dumps(dict(format=1,rounds=2,nativeManifest=h(m),cases=a),sort_keys=True,separators=(',',':')).encode()
if __name__=='__main__':
    root,out=map(Path,sys.argv[1:]);b=run(root);assert not out.exists();out.write_bytes(b);out.chmod(0o600);print(h(b),len(b))
