"""Private native input/geometry and expected posture endpoints for Q189.

The runtime receives physical down and world geometry, never observed state or
animation clocks after entry. Expected rows are used only by the test driver.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q188'))
from native_body_cases import demand,observations

MANIFEST='7b76c0df851e26ed3148c8efd543e48abf90c4f82c601fdd971609fcd9e4cd19'
ROUTES=('hold','tap','walk','turn','shortjump')


def sha(data):return hashlib.sha256(data).hexdigest()


def route(label,seat,raw):
    inputs={};ends={0:{},1:{}}
    for line in raw.splitlines():
        if not line.startswith(b'Q182 '):continue
        r=json.loads(line[5:]); event=r['event']
        if event=='input':
            demand(r['subject']==seat,'foreign native input owner')
            inputs[r['tick']]=r['keys'][0]
        if event=='end':ends[r['seat']][r['tick']]=r
    down=sorted(t for t,v in inputs.items() if v&2)
    demand(down,'no native crouch input');start=down[0]
    initial=ends[seat][start-1]
    demand(initial['state'] in (0,20) and initial['ctrl'],'invalid native standing boundary')
    active=[]
    for t in range(start,max(inputs)+1):
        cur=ends[seat][t]; a,b=(ends[x][t-1] for x in (seat,1-seat))
        demand(cur['state'] in (0,10,11,12),'native posture escaped route')
        active.append(dict(tick=t,down=bool(inputs[t]&2),ownX=a['xyvvBits'][0],opponentX=b['xyvvBits'][0],
            state=cur['state'],time=cur['time'],animation=cur['anim'],animTime=cur['animTime'],
            velocityX=cur['xyvvBits'][2],control=cur['ctrl'],facing=int(cur['face'])))
        if cur['state']==0:break
    demand(active[-1]['state']==0,'native return missing')
    return dict(label=label,seat=seat,initialState=initial['state'],initialControl=initial['ctrl'],
        initialFacing=int(initial['face']),initialVelocityX=initial['xyvvBits'][2],steps=active)


def main():
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('proof',type=Path);ap.add_argument('output',type=Path);a=ap.parse_args()
    os.umask(0o077);target=a.output.resolve()
    demand(not target.exists() and not target.is_relative_to(Path(__file__).resolve().parents[2]),'private fresh output required')
    manifest=(a.proof/'manifest.json').read_bytes();demand(sha(manifest)==MANIFEST,'unproved Q182 manifest');m=json.loads(manifest)
    cases=[]
    for label in ROUTES:
        for seat in (0,1):
            name=f'{seat}-{label}.log.gz';paths=[a.proof/run/name for run in ('run1','run2')]
            demand([sha(p.read_bytes()) for p in paths]==m[name]['raw'],'raw native route changed')
            left,right=map(observations,paths)
            demand(left==right and sha(left)==m[name]['observed'],'native routes differ')
            cases.append(route(label,seat,left))
    payload=json.dumps(dict(manifest=MANIFEST,rounds=2,routes=cases),sort_keys=True,separators=(',',':')).encode()
    with target.open('xb')as f:f.write(payload)
    print('native routes',len(cases),'posture ticks',sum(len(r['steps'])for r in cases),'projection',sha(payload))

if __name__=='__main__':main()
