"""Private paired held/tap/walk-to-crouch projection from original native captures."""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','prev','time','anim','air','draw','animTime','ctrl','face','guard','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def snap(x):return {k:x[k] for k in FIELDS}

def project(root,run,route,m):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    subject=int(route[0]);stop=347 if route.endswith('tap') else 490;ticks={};frontier={};keys=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick'];e=x['event'];seat=x.get('seat')
            if t>stop:break
            if e=='input':
                assert x['subject']==subject and t==len(keys);keys.append(x['keys'])
                if t>=309:ticks[t]=dict(tick=t,physical=x['keys'],actor=dict(bodies=[],sites=[]),peer=dict(bodies=[],sites=[]))
                continue
            if seat not in (0,1):continue
            name='actor' if seat==subject else 'peer';rootrow=x.get('id')==56+seat and x.get('owner')==seat and 'xyvvBits' in x
            if t==308 and rootrow and e=='end':frontier[name]=snap(x)
            if t<309:continue
            q=ticks[t][name]
            if e=='controller' and not rootrow and x.get('minus')==0 and x.get('state') in (0,10,11,12,20):
                q['sites'].append([x['state'],x['site']]);continue
            if not rootrow:continue
            if e=='body':q['bodies'].append(dict(pose=snap(x),banks=[x['var'][n] for n in (59,55,10,57)]+[x['roundState']]))
            elif e in ('command','prepared','pre-1','action','preCollision','postCollision','end'):
                assert e not in q;q[e]=snap(x)
                if e=='preCollision':q['scale']=x['contactLocalScaleBits'];q['clsn2']=x['clsn2']
    assert len(frontier)==2 and len(keys)==stop+1 and list(ticks)==list(range(309,stop+1))
    push=[]
    for t in ticks.values():
        assert t['physical'][1]==0
        for n in ('actor','peer'):
            q=t[n];assert q['scale']==1065353216 and q['bodies']
            assert all(b['banks'][1:]==[0,0,6,2] and b['banks'][0] in (-1,0) for b in q['bodies'])
        if any(t[n]['preCollision']['xyvvBits']!=t[n]['postCollision']['xyvvBits'] for n in ('actor','peer')):push.append(t['tick'])
        assert not t['peer']['sites']
    assert push==([339,340,341] if route.endswith('walk') else []),push
    assert ticks[stop]['actor']['end']['state']==0 and ticks[stop]['peer']['end']['state']==0
    return dict(route=route,subject=subject,frontier=frontier,physical=keys,ticks=list(ticks.values()))
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b);routes=[f'{s}-{n}' for s in (0,1) for n in ('hold','tap','walk')]
    a=[project(root,'run1',r,m) for r in routes];assert a==[project(root,'run2',r,m) for r in routes]
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a));assert not out.exists();out.write_bytes(d);out.chmod(0o600)
    print(h(d),len(d),sum(len(c['ticks'])for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
