"""Private projection from Q254 paired landing return until peer crouch release."""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','prev','time','anim','animTime','ctrl','face','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def snap(x):return {k:x[k] for k in FIELDS}

def project(root,run,route,m):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    subject=int(route[0]);start=411 if route.endswith('shortjump') else 418;ticks={};frontier={};keys=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick'];e=x['event'];seat=x.get('seat')
            if t>490:break
            if e=='input':
                assert x['subject']==subject and t==len(keys);keys.append(x['keys'])
                if t>start:ticks[t]=dict(tick=t,physical=x['keys'],peer=dict(bodies=[],sites=[]),jump=dict(bodies=[],sites=[]))
                continue
            if seat not in (0,1):continue
            name='peer' if seat==subject else 'jump';rootrow=x.get('id')==56+seat and x.get('owner')==seat and 'xyvvBits' in x
            if t==start and rootrow and e=='end':frontier[name]=snap(x)
            if t<=start:continue
            q=ticks[t][name]
            if e=='controller' and not rootrow and x.get('minus')==0 and x.get('state') in (0,11,12):
                q['sites'].append([x['state'],x['site']]);continue
            if not rootrow:continue
            if e=='body':q['bodies'].append(dict(pose=snap(x),human=x['var'][59],mode=x['var'][10]))
            elif e in ('command','prepared','pre-1','action','preCollision','postCollision','end'):
                assert e not in q;q[e]=snap(x)
                if e=='preCollision':q['scale']=x['contactLocalScaleBits']
    assert len(frontier)==2 and len(keys)==491 and list(ticks)==list(range(start+1,491))
    loops=0
    for tick in ticks.values():
        assert tick['physical']==([2,0] if tick['tick']<486 else [0,0])
        for name in ('peer','jump'):
            q=tick[name];assert q['scale']==1065353216 and q['preCollision']['xyvvBits']==q['postCollision']['xyvvBits']
            assert all(b['human']==-1 and b['mode']==0 for b in q['bodies'])
        if tick['jump']['action']['animTime']==0:loops+=1
        assert not tick['jump']['sites']
        assert tick['peer']['sites']==([[12,0],[0,0],[0,1],[0,4]] if tick['tick']==490 else [])
    assert loops==1
    return dict(route=route,subject=subject,start=start,frontier=frontier,physical=keys,ticks=list(ticks.values()))
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b);routes=[f'{s}-{n}' for s in (0,1) for n in ('turn','shortjump')]
    a=[project(root,'run1',r,m) for r in routes];assert a==[project(root,'run2',r,m) for r in routes]
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a));assert not out.exists();out.write_bytes(d);out.chmod(0o600)
    print(h(d),len(d),sum(len(c['ticks'])for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
