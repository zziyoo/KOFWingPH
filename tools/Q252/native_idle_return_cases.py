"""Retain independently captured prior native state zero bank and boundary.
This does not prove the full root negative state scheduler.
"""
import gzip,json,hashlib,sys
from pathlib import Path
def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def project(root,run,route,m):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    seat=1-int(route[0]);landing=400 if route.endswith('shortjump') else 407;ret=landing+11
    out=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick']
            if t>ret:break
            if t<landing or x.get('seat')!=seat or x.get('id')!=56+seat or x.get('owner')!=seat:continue
            if x['event']=='body' and x['state']==0:
                assert t==ret
                out.append(dict(tick=t,mode=x['var'][10],human=x['var'][59],life=x['life'],previous=x['prev'],anim=x['anim'],animTime=x['animTime'],ctrl=x['ctrl']))
    assert len(out)==1
    return dict(route=route,bank=out[0])
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b)
    routes=[f'{s}-{n}'for s in (0,1)for n in ('turn','shortjump')]
    a=[project(root,'run1',n,m)for n in routes];assert a==[project(root,'run2',n,m)for n in routes]
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a));assert not out.exists();out.write_bytes(d);out.chmod(0o600);print(h(d),len(d))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
