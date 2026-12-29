"""Private paired physical input witness; no future bank values are used."""
import gzip,hashlib,json,sys
from pathlib import Path
def sha(b):return hashlib.sha256(b).hexdigest()
def read(root,run,case,manifest):
    route=case['route'];p=root/run/(route+'.log.gz');assert sha(p.read_bytes())==manifest[p.name]['raw'][int(run[-1])-1]
    upto=case['ticks'][-1]['tick'];a=int(route[0]);rr=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick']
            if t>upto:break
            if x['event']=='input':
                assert x['subject']==a and len(x['keys'])==2 and t==len(rr)
                rr.append(x['keys'][1]);assert rr[-1]&~15==0
    assert len(rr)==upto+1
    return dict(route=route,receiver=1-a,physical=rr)
def run(root,tail):
    m=(root/'manifest.json').read_bytes();manifest=json.loads(m)
    raw=tail.read_bytes();assert sha(raw)=='a2c316f2f352ba60851c95c9d4a55f14799c22eedd9ddeb8af574fac2167a938'
    d=json.loads(raw);assert d['rounds']==2 and len(d['cases'])==14
    a=[read(root,'run1',c,manifest) for c in d['cases']];b=[read(root,'run2',c,manifest) for c in d['cases']];assert a==b
    print('receiver directional samples',sum(len(c['physical']) for c in a))
    return json.dumps(dict(format=1,rounds=2,nativeManifest=sha(m),tail=sha(raw),cases=a),sort_keys=True,separators=(',',':')).encode()
if __name__=='__main__':
    root,tail,out=map(Path,sys.argv[1:]);p=run(root,tail);assert not out.exists();out.write_bytes(p);out.chmod(0o600);print(sha(p),len(p))
