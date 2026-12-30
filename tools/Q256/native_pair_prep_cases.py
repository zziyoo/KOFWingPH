"""Private prior native preparation bridge F365 frontier through F371.
The future input contains just raw keys and initial pair end poses; every
subsequent command, action and collision observation is comparison-only.
"""
import gzip,hashlib,json,sys
from pathlib import Path
def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','prev','time','anim','animTime','ctrl','face','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def snap(x):return {k:x[k] for k in FIELDS}
def project(root,run,route,m):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    subject=int(route[0]);ticks={};frontier={};keys=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick'];e=x['event'];seat=x.get('seat')
            if t>371:break
            if e=='input':
                assert x['subject']==subject and t==len(keys);keys.append(x['keys'])
                if t>=366:ticks[t]=dict(tick=t,physical=x['keys'],peerSites=[],peer={},jump={})
                continue
            name='peer' if seat==subject else 'jump'
            rootrow=seat in (0,1) and x.get('id')==56+seat and x.get('owner')==seat and 'xyvvBits' in x
            if t==365 and rootrow and e=='end':frontier[name]=snap(x)
            if t<366:continue
            if not rootrow and seat==subject and e=='controller' and x.get('minus')==0 and x.get('state')==11:
                ticks[t]['peerSites'].append(x['site']);continue
            if rootrow and e in ('action','preCollision','postCollision','end','command','prepared','pre-1'):
                q=ticks[t][name];assert e not in q
                q[e]=snap(x)
                if e=='preCollision':q['scale']=x['contactLocalScaleBits']
            if rootrow and seat==subject and e=='body':
                ticks[t]['peer']['body']=snap(x)
    assert len(frontier)==2 and len(keys)==372 and list(ticks)==list(range(366,372))
    assert all(tick['physical'][0]==2 and not tick['peerSites'] for tick in ticks.values())
    for tick in ticks.values():
        for name in ('peer','jump'):
            q=tick[name];assert q['scale']==1065353216
            assert q['preCollision']['xyvvBits']==q['postCollision']['xyvvBits']
    return dict(route=route,subject=subject,frontier=frontier,physical=keys,ticks=list(ticks.values()))
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b);routes=[f'{s}-{n}'for s in(0,1)for n in('turn','shortjump')]
    a=[project(root,'run1',r,m)for r in routes];assert a==[project(root,'run2',r,m)for r in routes]
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a));assert not out.exists();out.write_bytes(d);out.chmod(0o600)
    print(h(d),len(d),sum(len(c['ticks'])for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
