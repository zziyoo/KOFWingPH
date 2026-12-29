"""Private independent projection of actual controlled state-11 root -1 envelopes."""
import gzip,hashlib,json,sys
from pathlib import Path

def h(b):return hashlib.sha256(b).hexdigest()
def wire(x):return json.dumps(x,sort_keys=True,separators=(',',':')).encode()
def one(root,run,route,manifest):
    p=root/run/(route+'.log.gz')
    assert h(p.read_bytes())==manifest[p.name]['raw'][int(run[-1])-1]
    live={};out=[]
    with gzip.open(p,'rt') as f:
        for line in f:
            if not line.startswith('Q182 '):continue
            x=json.loads(line[5:]);t=x['tick']
            if t>366:break
            seat=x.get('seat')
            if x['event']=='pre-1' and x['state']==11 and x['ctrl']:
                assert seat in (0,1) and seat not in live and x['owner']==seat
                assert x['typeText']=='C' and x['moveText']=='I' and not x['pause'] and not x['frozen']
                assert x['selectorRound']==2 and x['selectorHelper']==[0,0,0,0]
                assert len(x['var'])==60 and len(x['fvarBits'])==40 and x['selectorVar59']==x['var'][59] and x['selectorVar2']==x['var'][2]
                live[seat]=[x,[]]
            elif x['event']=='controller' and seat in live and x['minus']==-1:
                live[seat][1].append(x['site'])
            elif x['event']=='post-1' and seat in live:
                b,sites=live.pop(seat);assert b['tick']==t
                early=[s for s in sites if s<=77]
                assert len(early)<=1 and all(74<=s<=77 for s in early)
                if early:assert x['state']==[400,410,430,440][early[0]-74] and x['time']==0
                else:assert x['state']==11
                out.append(dict(tick=t,seat=seat,rootId=b["id"],face=b['face'],state=b['state'],time=b['time'],ctrl=b['ctrl'],type=b['typeText'],
                    x=b['xyvvBits'][0],y=b['xyvvBits'][1],vx=b['xyvvBits'][2],vy=b['xyvvBits'][3],life=b['life'],power=b['power'],
                    round=b['selectorRound'],bank=b['var'],helperLow=b['selectorHelper'],
                    names=sorted({bytes.fromhex(c[0]).decode('latin1') for c in b['commands']}),
                    early=early,postState=x['state'],later=[s for s in sites if s>77]))
    assert not live
    return dict(route=route,frames=out)
def run(root):
    manifest=json.loads((root/'manifest.json').read_bytes())
    routes=[f'{s}-{b}-{d}' for s in range(2) for b in 'xyab' for d in ('near','far','back','downback')]
    a=[one(root,'run1',r,manifest) for r in routes];b=[one(root,'run2',r,manifest) for r in routes]
    assert a==b
    frames=[x for c in a for x in c['frames']]
    assert len(frames)==640 and sum(bool(x['early']) for x in frames)==32
    return wire(dict(format=1,rounds=2,nativeManifest=h((root/'manifest.json').read_bytes()),cases=a))
if __name__=='__main__':
    root,out=map(Path,sys.argv[1:]);raw=run(root);assert not out.exists();out.write_bytes(raw);out.chmod(0o600);print(h(raw),640,32,608)
