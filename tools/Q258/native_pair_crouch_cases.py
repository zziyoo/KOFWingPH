"""Project paired source crouch entry and quiet standing before Q256."""
import gzip, hashlib, json, sys
from pathlib import Path

def h(b): return hashlib.sha256(b).hexdigest()
def wire(x): return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','prev','time','anim','animTime','ctrl','face','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def snap(x): return {k:x[k] for k in FIELDS}

def project(root,run,route,m):
    p=root/run/(route+'.log.gz')
    assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    subject=int(route[0]); ticks={}; frontier={}; keys=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '): continue
            x=json.loads(line[5:]); t=x['tick']; e=x['event']; seat=x.get('seat')
            if t>365: break
            if e=='input':
                assert x['subject']==subject and t==len(keys); keys.append(x['keys'])
                if t>=342: ticks[t]=dict(tick=t,physical=x['keys'],peer=dict(bodies=[],sites=[]),jump=dict(bodies=[],sites=[]))
                continue
            if seat not in (0,1): continue
            name='peer' if seat==subject else 'jump'
            rootrow=x.get('id')==56+seat and x.get('owner')==seat and 'xyvvBits' in x
            if t==341 and rootrow and e=='end': frontier[name]=snap(x)
            if t<342: continue
            q=ticks[t][name]
            if e=='controller' and not rootrow and x.get('minus')==0 and x.get('state') in (0,10,11):
                q['sites'].append([x['state'],x['site']]); continue
            if not rootrow: continue
            if e=='body': q['bodies'].append(snap(x))
            elif e in ('action','preCollision','postCollision','end','command','prepared','pre-1'):
                assert e not in q; q[e]=snap(x)
                if e=='preCollision': q['scale']=x['contactLocalScaleBits']
    assert len(frontier)==2 and len(keys)==366 and list(ticks)==list(range(342,366))
    for tick in ticks.values():
        assert tick['physical']==[2,0]
        for name in ('peer','jump'):
            q=tick[name]; assert q['scale']==1065353216 and q['preCollision']['xyvvBits']==q['postCollision']['xyvvBits']
            assert q['bodies'] and q['action']['rng']==q['bodies'][-1]['rng']
        assert not tick['jump']['sites']
    assert [t['tick'] for t in ticks.values() if t['peer']['sites']]==[342,346]
    return dict(route=route,subject=subject,frontier=frontier,physical=keys,ticks=list(ticks.values()))

def main(root,out):
    b=(root/'manifest.json').read_bytes(); m=json.loads(b); routes=[f'{s}-{n}' for s in (0,1) for n in ('turn','shortjump')]
    a=[project(root,'run1',r,m) for r in routes]
    assert a==[project(root,'run2',r,m) for r in routes]
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a))
    assert not out.exists(); out.write_bytes(d); out.chmod(0o600)
    print(h(d),len(d),sum(len(c['ticks']) for c in a))
if __name__=='__main__': main(*map(Path,sys.argv[1:]))
