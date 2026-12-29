"""Authenticate the already captured Terry forward-jump preparation window.
Private product: both real seats, tap/hold, physical input history, root body
entries and controller order. No native recapture or future-bank injection.
"""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b):return hashlib.sha256(b).hexdigest()
def canonical(d):return json.dumps(d,sort_keys=True,separators=(',',':')).encode()
fields=('state','prev','time','anim','animTime','ctrl','face','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def project(root,run,route,m):
    p=root/run/(route+'.log.gz'); assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    subj=int(route[0]);seat=1-subj;latest={};keys=[];ticks={};scales=set()
    with gzip.open(p,'rt') as f:
        for l in f:
            if not l.startswith('Q182 '):continue
            x=json.loads(l[5:]);t=x['tick'];e=x['event'];s=x.get('seat')
            if t>371:break
            if e=='input':
                assert x['subject']==subj and t==len(keys);keys.append(x['keys'][1]);continue
            isroot=s in (0,1) and x.get('id')==56+s and x.get('owner')==s and 'xyvvBits' in x
            if isroot and e=='preCollision' and 366<=t<=371:
                assert x['contactLocalScaleBits']==0x3f800000 and (t,s) not in scales;scales.add((t,s))
            if isroot and e in ('prepared','pre-3','pre-2','pre-1','body','postBody','action','end'):
                latest[s]=x
            if t<365 or s!=seat:continue
            if not isroot and e=='controller' and x.get('minus')==0 and x.get('state') in (40,50,55) and t>=366:
                ticks[t]['positive'].append([x['state'],x['site']]);continue
            if not isroot:continue
            if t==365 and e=='end':ticks[t]=dict(end={k:x[k] for k in fields});continue
            if t<366:continue
            if e=='pre-1':
                assert x['state']==40 and x['time']==t-366
                y=latest[subj];assert y['tick']==t
                ticks[t]=dict(pre={k:x[k] for k in fields},names=sorted({bytes.fromhex(q[0]).decode('latin1') for q in x['commands']}),human=x['var'][59],directionVar=x['var'][16],peer={k:y[k] for k in fields},positive=[],bodies=[])
            if t not in ticks:continue
            if e=='body':ticks[t]['bodies'].append({k:x[k] for k in fields})
            elif e in ('action','end'):ticks[t][e]={k:x[k] for k in fields}
    assert len(scales)==12
    assert len(keys)==372 and all(k&~15==0 for k in keys)
    assert list(ticks)==list(range(365,372))
    assert ticks[365]['end']['state']==0 and all(ticks[t]['bodies'][0]['state']==40 for t in range(366,372))
    assert len(ticks[371]['bodies'])==2 and ticks[371]['bodies'][1]['state']==(50 if route.endswith('turn') else 55)
    assert all(len(ticks[t]['bodies'])==1 for t in range(366,371))
    return dict(route=route,jumper=seat,physical=keys,frontier=ticks[365]['end'],ticks=[dict(tick=t,**ticks[t]) for t in range(366,372)])
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b);routes=[f'{i}-{r}' for i in (0,1) for r in ('turn','shortjump')];a=[project(root,'run1',r,m) for r in routes];b2=[project(root,'run2',r,m) for r in routes];assert a==b2
    d=canonical(dict(format=1,nativeManifest=h(b),rounds=2,cases=a));out.write_bytes(d);print(h(d),len(d),sum(len(c['physical']) for c in a),sum(len(c['ticks']) for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
