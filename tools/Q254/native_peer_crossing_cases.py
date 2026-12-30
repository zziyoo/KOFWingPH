"""Private old reference projection: quiet crouching peer across the full
forward jump and landing. Only initial peer end and raw physical input are
in the future host's input domain; intermediate native rows are oracles.
"""
import gzip,hashlib,json,sys
from pathlib import Path
def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','prev','time','anim','animTime','ctrl','face','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def snap(x):return {k:x[k] for k in FIELDS}
def project(root,run,name,manifest):
    p=root/run/(name+'.log.gz');assert h(p.read_bytes())==manifest[p.name]['raw'][int(run[-1])-1]
    subject=int(name[0]);last=411 if name.endswith('shortjump') else 418
    ticks={};first=None;keys=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick'];e=x['event']
            if t>last:break
            if e=='input':
                assert x['subject']==subject and t==len(keys)
                keys.append(x['keys'][0])
                if t>=372:ticks[t]=dict(tick=t,physical=x['keys'][0],sites=[])
                continue
            if x.get('seat')!=subject:continue
            rootrow=x.get('id')==56+subject and x.get('owner')==subject and 'xyvvBits' in x
            if t==371 and rootrow and e=='end':first=snap(x)
            if t<372:continue
            target=ticks[t]
            if not rootrow and e=='controller' and x.get('minus')==0 and x.get('state')==11:
                target['sites'].append(x['site'])
                continue
            if rootrow and e in ('command','prepared','pre-1','body','action','preCollision','postCollision','end'):
                assert e not in target
                target[e]=snap(x)
                if e=='preCollision':
                    target['scale']=x['contactLocalScaleBits'];target['clsn2']=x['clsn2'];target['draw']=x['draw']
    assert first and list(ticks)==list(range(372,last+1))
    assert all(t['physical']==2 and all(k in t for k in ('command','prepared','pre-1','body','action','preCollision','postCollision','end','sites','scale','clsn2','draw')) for t in ticks.values())
    return dict(route=name,subject=subject,frontier=first,physical=keys,ticks=list(ticks.values()))
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b);names=[f'{s}-{n}'for s in(0,1)for n in('turn','shortjump')]
    a=[project(root,'run1',n,m)for n in names];b2=[project(root,'run2',n,m)for n in names];assert a==b2
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a));assert not out.exists();out.write_bytes(d);out.chmod(0o600)
    print(h(d),len(d),sum(len(c['ticks'])for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
