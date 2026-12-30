"""Private projection of the actual leading two-root approach before Q258."""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','prev','time','anim','air','draw','animTime','ctrl','face','guard','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def snap(x):return {k:x[k] for k in FIELDS}
def project(root,run,route,m):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    subject=int(route[0]);ticks={};frontier={};keys=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick'];e=x['event'];seat=x.get('seat')
            if t>341:break
            if e=='input':
                assert x['subject']==subject and t==len(keys);keys.append(x['keys'])
                if t>=309:ticks[t]=dict(tick=t,physical=x['keys'],peer=dict(bodies=[],sites=[]),jump=dict(bodies=[],sites=[]))
                continue
            if seat not in (0,1):continue
            name='peer' if seat==subject else 'jump'
            rootrow=x.get('id')==56+seat and x.get('owner')==seat and 'xyvvBits' in x
            if t==308 and rootrow and e=='end':frontier[name]=snap(x)
            if t<309:continue
            q=ticks[t][name]
            if e=='controller' and not rootrow and x.get('minus')==0 and x.get('state') in (0,20):
                q['sites'].append([x['state'],x['site']]);continue
            if not rootrow:continue
            if e=='body':q['bodies'].append(dict(pose=snap(x),banks=[x['var'][n] for n in (59,55,10,57)]+[x['roundState']]))
            elif e in ('action','preCollision','postCollision','end','command','prepared','pre-1'):
                assert e not in q;q[e]=snap(x)
                if e=='preCollision':q['scale']=x['contactLocalScaleBits'];q['clsn2']=x['clsn2']
    assert len(frontier)==2 and len(keys)==342 and list(ticks)==list(range(309,342))
    push=[]
    for tick in ticks.values():
        assert tick['physical'][0]==0 and tick['physical'][1] in (0,4,8)
        for name in ('peer','jump'):
            q=tick[name];assert q['scale']==1065353216 and len(q['bodies'])==1 and not q['bodies'][0]['pose']['frozen']
            assert q['bodies'][0]['banks'][1:]==[0,0,6,2]
            assert q['action']['rng']==q['bodies'][0]['pose']['rng']
        if any(tick[n]['preCollision']['xyvvBits']!=tick[n]['postCollision']['xyvvBits'] for n in ('peer','jump')):push.append(tick['tick'])
    assert push==[324,325,326,327],push
    return dict(route=route,subject=subject,frontier=frontier,physical=keys,ticks=list(ticks.values()))
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b);routes=[f'{s}-{n}' for s in (0,1) for n in ('turn','shortjump')]
    a=[project(root,'run1',r,m) for r in routes];assert a==[project(root,'run2',r,m) for r in routes]
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a));assert not out.exists();out.write_bytes(d);out.chmod(0o600)
    print(h(d),len(d),sum(len(c['ticks'])for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
