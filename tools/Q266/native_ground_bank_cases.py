"""Private grounded posture root-bank, physical detector, and chronology evidence."""
import gzip,hashlib,json,sys
from pathlib import Path
def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
POSE=('state','prev','time','anim','animTime','ctrl','face','typeText','physicsText','moveText','xyvvBits','life','power','rng','frozen','hitPause')
def snap(x):return {k:x[k]for k in POSE}
def bank(x):return dict(pose=snap(x),vars=x['var'],floats=x['fvarBits'])
def one(root,run,route,m):
    p=root/run/(route+'.log.gz');assert h(p.read_bytes())==m[p.name]['raw'][int(run[-1])-1]
    subject=int(route[0]);stop=347 if route.endswith('tap') else 490;initial={};latest={};ends={};active={};rows={};keys=[];order=[]
    with gzip.open(p,'rt') as f:
        for l in f:
            if not l.startswith('Q182 '):continue
            x=json.loads(l[5:]);t=x['tick'];s=x.get('seat');e=x['event']
            if t>stop:break
            if e=='input':
                assert t==len(keys) and x['subject']==subject;keys.append(x['keys']);continue
            if s not in (0,1):continue
            rootrow=x.get('owner')==s and x.get('id')==56+s and 'xyvvBits' in x
            if t>=309 and rootrow and e=='pre-3':
                assert s in ends and ends[s]['tick']==t-1 and s not in active and x['state'] in (0,10,11,12,20) and x['ctrl']
                old=ends[s];other=latest[1-s]
                z=dict(tick=t,seat=s,pre=snap(x),peer=snap(other),peerEvent=other['event'],prior=bank(old),sites3=[],sites2=[],sites1=[],draws=[],bodies=[])
                active[s]=z;rows[t,s]=z;order.append([t,s])
            if (t,s) in rows:
                z=rows[t,s]
                if e=='controller' and x.get('minus') in (-3,-2,-1):z['sites'+str(-x['minus'])].append(x['site'])
                elif e=='random' and x.get('minus') in (-3,-2):z['draws'].append([x['minus'],x['before'],x['after']])
                elif rootrow and e=='pre-1':
                    assert 'pre1' not in z;z['pre1']=bank(x);z['commands']=sorted({bytes.fromhex(c[0]).decode('latin1')for c in x['commands']});z['round']=x['selectorRound'];z['helper']=x['selectorHelper']
                elif rootrow and e=='body':z['bodies'].append(bank(x))
                elif rootrow and e=='end':z['end']=bank(x);active.pop(s)
            if rootrow and e in ('pre-3','post-3','pre-2','post-2','pre-1','post-1','action','end'):
                # Source chronology compare action as well as pre/post negatives.
                latest[s]=x
                if e=='end':
                    ends[s]=x
                    if t==308:initial[s]=bank(x)
    assert len(initial)==2 and len(keys)==stop+1 and not active
    assert order==[[t,s]for t in range(309,stop+1)for s in (0,1)]
    for z in rows.values():
        assert z['round']==2 and len(z['draws'])==3 and z['sites1'] in ([96,103],[95,96,103])
        assert z['bodies'] and len(z['end']['vars'])==60 and len(z['end']['floats'])==40
    return dict(route=route,subject=subject,physical=keys,initial=initial,roots=list(rows.values()))
def main(root,out):
    b=(root/'manifest.json').read_bytes();m=json.loads(b);routes=[f'{s}-{n}'for s in (0,1)for n in ('hold','tap','walk')]
    a=[one(root,'run1',r,m)for r in routes];assert a==[one(root,'run2',r,m)for r in routes]
    d=wire(dict(format=1,rounds=2,nativeManifest=h(b),cases=a));assert not out.exists();out.write_bytes(d);out.chmod(0o600)
    print(h(d),len(d),sum(len(c['roots'])for c in a))
if __name__=='__main__':main(*map(Path,sys.argv[1:]))
