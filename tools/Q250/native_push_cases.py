"""Project prior native collision boundaries for the scoped forward jump.
Only peer preCollision input is external; both postCollision poses are oracles.
"""
import gzip,hashlib,json,sys
from pathlib import Path
from native_flight_cases import snap,h,wire

def project(root,run,route,manifest):
    p=root/run/(route+'.log.gz')
    assert h(p.read_bytes())==manifest[p.name]['raw'][int(run[-1])-1]
    jumper=1-int(route[0]); landing=400 if route.endswith('shortjump') else 407
    rows={}
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '): continue
            x=json.loads(line[5:]); t=x['tick']; seat=x.get('seat'); event=x['event']
            if t>=landing:break
            if t<372 or seat not in (0,1) or x.get('id')!=56+seat or x.get('owner')!=seat or event not in ('preCollision','postCollision'):continue
            r=rows.setdefault(t,{})
            name=('jump' if seat==jumper else 'peer')+event
            assert name not in r
            r[name]=dict(pose=snap(x),scale=x['contactLocalScaleBits'],clsn2=x.get('clsn2',[]),draw=x['draw'],noContact=not x['contact'] and not x['gettingHit'] and not x['hitPause'])
    assert list(rows)==list(range(372,landing))
    assert all(len(r)==4 for r in rows.values())
    return dict(route=route,ticks=[dict(tick=t,**r) for t,r in rows.items()])
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b)
    routes=[f'{s}-{n}'for s in (0,1)for n in ('turn','shortjump')]
    a=[project(root,'run1',n,m)for n in routes]
    assert a==[project(root,'run2',n,m)for n in routes]
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a))
    assert not out.exists()
    out.write_bytes(d);out.chmod(0o600);print(h(d),len(d),sum(len(c['ticks']) for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
