"""Privately project physical levels and independent root command observations from both Q198 native runs."""
import gzip,hashlib,json,sys
from pathlib import Path
def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def one(root,run,route,manifest):
    path=root/run/(route+'.log.gz')
    assert h(path.read_bytes())==manifest[path.name]['raw'][int(run[-1])-1]
    inputs={}; commands={}; facings={}
    with gzip.open(path,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick']
            if t>366:continue
            seat=x.get('seat')
            if x['event']=='input':
                assert t not in inputs
                assert x['subject']==int(route[0])
                inputs[t]=x['keys'] if x['subject']==0 else x['keys'][::-1]
            if x['event']=='end' and seat in (0,1):
                assert (t,seat) not in facings
                facings[t,seat]=x['face']
            if x['event']=='command':
                assert (t,seat) not in commands and t>=308 and x['owner']==seat
                assert not x['frozen'] and not x['pause']
                assert all(c[1]==1 for c in x['commands'])
                commands[t,seat]=dict(face=x['face'],current=x['current'],previous=x['previous'],
                    active=sorted({bytes.fromhex(c[0]).decode('ascii') for c in x['commands']}))
    assert set(inputs)==set(range(367))
    assert len(commands)==118
    assert all(inputs[t]==[0,0] for t in range(308))
    assert len(facings)==734 and all(f==[1,-1][s] for (t,s),f in facings.items())
    assert all(x['face']==[1,-1][s] for (t,s),x in commands.items())
    return dict(route=route,levels=[inputs[t] for t in range(367)],initialFacing=[1,-1],
                observations=[[commands[t,s] for s in range(2)] for t in range(308,367)])
def run(root):
    manifest=json.loads((root/'manifest.json').read_bytes())
    routes=[f'{s}-{b}-{d}' for s in range(2) for b in 'xyab' for d in ('near','far','back','downback')]
    a=[one(root,'run1',r,manifest) for r in routes]
    b=[one(root,'run2',r,manifest) for r in routes]
    assert a==b
    return wire(dict(format=1,rounds=2,nativeManifest=h((root/'manifest.json').read_bytes()),cases=a))
if __name__=='__main__':
    root,out=map(Path,sys.argv[1:])
    raw=run(root);assert not out.exists();out.write_bytes(raw);out.chmod(0o600);print(h(raw),32*367*2,32*59*2)
