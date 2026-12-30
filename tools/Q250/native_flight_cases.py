"""Private prior-reference flight and landing trace. No fresh native execution.
Retains the real physics-to-52 intermediate event before landing body header.
"""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b):return hashlib.sha256(b).hexdigest()
def wire(d):return json.dumps(d,sort_keys=True,separators=(',',':')).encode()
FIELDS=('state','prev','time','anim','animTime','ctrl','face','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def snap(x):return {k:x[k] for k in FIELDS}
def project(root,run,route,m):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    subj=int(route[0]);seat=1-subj;short=route.endswith('shortjump');landing=400 if short else 407;stop=411 if short else 418
    latest={};keys=[];ticks={};first=None
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick'];e=x['event'];s=x.get('seat')
            if t>stop:break
            if e=='input':assert x['subject']==subj and t==len(keys);keys.append(x['keys'][1]);continue
            rootrow=s in (0,1) and x.get('id')==56+s and x.get('owner')==s and 'xyvvBits' in x
            if rootrow and e in ('prepared','pre-3','pre-2','pre-1','body','postBody','action','end'):latest[s]=x
            if s!=seat:continue
            if t==371 and rootrow and e=='end':first=snap(x);continue
            if t<372:continue
            if not rootrow and e=='controller' and x.get('minus')==0 and x.get('state') in (50,55,52,53,0):
                assert t in ticks;ticks[t]['sites'].append([x['state'],x['site']]);continue
            if not rootrow:continue
            if e=='pre-1':
                assert latest[subj]['tick']==t
                ticks[t]=dict(pre=snap(x),names=sorted({bytes.fromhex(q[0]).decode('latin1')for q in x['commands']}),human=x['var'][59],peer=snap(latest[subj]),sites=[],bodies=[],transitions=[])
            if t not in ticks:continue
            if e=='body':ticks[t]['bodies'].append(snap(x))
            elif e=='state':ticks[t]['transitions'].append(snap(x))
            elif e in ('action','end'):ticks[t][e]=snap(x)
    assert first and len(keys)==stop+1 and list(ticks)==list(range(372,stop+1))
    assert all(not ticks[t]['sites'] and len(ticks[t]['bodies'])==1 and ticks[t]['bodies'][0]['state']==(55 if short else 50) for t in range(372,landing))
    a=ticks[landing];assert a['transitions'][0]['state']==52 and a['bodies'][1]['state']==52 and a['bodies'][2]['state']==53
    assert ticks[stop]['end']['state']==0
    return dict(route=route,jumper=seat,physical=keys,frontier=first,landing=landing,endTick=stop,ticks=[dict(tick=t,**ticks[t]) for t in ticks])
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b);r=[f'{s}-{n}'for s in(0,1)for n in('turn','shortjump')]
    a=[project(root,'run1',n,m)for n in r];b2=[project(root,'run2',n,m)for n in r];assert a==b2
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a));out.write_bytes(d);out.chmod(0o600)
    print(h(d),len(d),sum(c['landing']-371 for c in a),sum(len(c['ticks']) for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
