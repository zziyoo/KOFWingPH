"""Project chronological native attack epochs with independent frame-end observations.
Selectors and first-body inputs were authenticated in Q192; subsequent body
clocks are expected outcomes, not step inputs. Raw evidence and output private."""
import json,sys,hashlib
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q188'))
from native_body_cases import ROUTES,observations,demand
PROJECTION='7e64ef6c267a0a74e557fc0bea9219bc7f94f72337e6646a7713c78d189c7ef1'
BODY='6336a2625333e9bc9feb962f5228bff5f17485a96e12910491e7d3b036465e10'
NATIVE='2a8db25523aee4b7ee8008b3ebe0e7aee92f2ddae67f97511ee12b5fbb6528d1'
def sha(b):return hashlib.sha256(b).hexdigest()
def main():
    proof,selector,body,out=map(Path,sys.argv[1:])
    demand(not out.exists() and not out.resolve().is_relative_to(Path(__file__).resolve().parents[2]),'private output')
    s,b=selector.read_bytes(),body.read_bytes();demand(sha(s)==PROJECTION and sha(b)==BODY,'unverified prior projection')
    entries={(x['route'],x['seat'],x['expected']['bodySeq']):x for x in json.loads(s)['cases']if x['expected']is not None}
    bodies={}
    for c in json.loads(b)['cases']:bodies.setdefault((c['route'],c['seat']),[]).append(c)
    epochs=[];digest=hashlib.sha256();ticks=0;frozen=0
    for route in ROUTES:
        for seat in (0,1):
            name=f'{seat}-{route}.log.gz'
            a,z=(observations(proof/run/name)for run in ('run1','run2'));demand(a==z,'independent native observations differ')
            digest.update(name.encode()+b'\n'+a)
            records=[json.loads(l[5:])for l in a.splitlines()if l.startswith(b'Q182 ')]
            ends={(x['seat'],x['tick']):x for x in records if x['event']=='end'}
            lookup={x['seq']:x for x in records if x['event']=='body'}
            for side in (0,1):
                current=None
                for c in sorted(bodies.get((name,side),[]),key=lambda c:c['seq']):
                    actual=lookup[c['seq']]
                    if c['time']==0:
                        demand(current is None and (name,side,c['seq'])in entries,'foreign attack epoch')
                        current=dict(entry=entries.pop((name,side,c['seq'])),frames=[])
                    demand(current is not None,'body missing selector epoch')
                    if current['frames']:demand(c['tick']==current['frames'][-1]['native']['tick']+1,'unproved scheduling gap')
                    e=ends[(side,c['tick'])]
                    demand(actual['state']==c['state'] and actual['time']==c['time'] and actual['air']==c['air'],'foreign body observation')
                    end={k:e[k]for k in ('state','time','anim','air','animTime','moveText','typeText','physicsText','ctrl','frozen')}
                    frame=dict(native=c,end=end)
                    current['frames'].append(frame);ticks+=1;frozen+=int(c['hitpause'])
                    if c['expectedState']==11:
                        demand(e['state']==11,'unproved posture return')
                        epochs.append(current);current=None
                demand(current is None,'unfinished epoch')
    demand(not entries and len(epochs)==32 and ticks==1048 and frozen==264 and digest.hexdigest()==NATIVE,'unproved native full attack trace')
    data=json.dumps(dict(nativeDigest=NATIVE,parentSelector=PROJECTION,parentBody=BODY,rounds=2,epochs=epochs),sort_keys=True,separators=(',',':')).encode()
    with out.open('xb')as f:f.write(data)
    out.chmod(0o600);print('epochs',len(epochs),'body ticks',ticks,'frozen ticks',frozen,'SHA',sha(data))
if __name__=='__main__':main()
