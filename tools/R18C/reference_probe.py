"""Replay physical Power Charge inputs on the same signed original audit engine as R18-A/B.

No state/position writes, no derived samples. For MOW, establish the real wall-clock
of each link from a preceding trace (hitpause can delay it). Keep all raw JSONL and
failed cases. This driver needs the separate, prepared Windows research runtime.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
EXPECTED = '16b6d55f3e5cfc70e0923c92d04dd8ff6db0ee63a6351793086d0abaa01218e9'
OWN = {1500,1510,1550,1560,1551,1561,1552}

def require(value,msg):
    if not value:
        raise ValueError(msg)

def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def only_charge_states(rows, seat):
    found=[]
    for row in rows:
        s=row['chars'][seat]['state']
        if s in OWN and (not found or found[-1]!=s):
            found.append(s)
    return found

def frame_for_age(rows,seat,state,age):
    # Audit emits chars post-controller; StateTime is one-based there. A physical
    # press at the following tick sees next age; pick an interior capture frame.
    xs=[r['frame'] for r in rows if r['chars'][seat]['state']==state and r['chars'][seat]['time']==age+1]
    require(xs,f'Source state {state} effective age {age} never observed')
    return xs[0]

def half_circle(kick):
    return [[10,13,'B'],[12,17,'D'],[16,19,'F'],[18,18,kick]]

def double_forward(frame,kick):
    return [[frame-2,frame-2,'F'],[frame,frame,'F+'+kick]]

def run(a,out,name,mode,seat,dist,k,other):
    schedule={f'P{seat+1}':k,f'P{2-seat}':other}
    cmd=[sys.executable,str(ROOT/'tools/Stage33Validation/native_dual_probe.py'),
         '--engine',str(a.engine),'--output',str(out),'--case',f'{mode}-standing-heavy-kick-r18c-{name}',
         '--distance',str(dist),'--inputs',json.dumps(schedule),'--last-frame','210',
         '--p1-pal','10' if mode=='mode2' else '4','--p2-pal','10' if mode=='mode2' else '4','--all-seats','--name',name]
    with (out/(name+'-driver.log')).open('w') as log:
        subprocess.run(cmd,stdout=log,stderr=subprocess.STDOUT,check=True,timeout=320)
    path=out/(name+'.jsonl')
    data=[json.loads(s) for s in path.read_text(encoding='utf-8').splitlines()]
    rows=[r for r in data if r['phase']=='after-collision' and 'chars' in r]
    require(rows and all(r['chars'][seat]['vars']['var10']==(0 if mode=='default' else 2)
                         for r in rows if r['chars'][seat]['state'] in OWN),'mode or trace mismatch')
    return rows,sha(path)

def inspect(rows,seat,expected):
    observed=only_charge_states(rows,seat)
    require(observed==expected,f'Expected {expected}, got {observed}')
    targets=[r['chars'][1-seat] for r in rows]
    guarded=any(t['guarded'] for t in targets)
    drop=targets[0]['life']-min(t['life'] for t in targets)
    return {'chain':observed,'guarded':guarded,'targetDamage':drop,
            'forcedStates':[s for s in (5620,5621,5622) if any(t['state']==s for t in targets)]}

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--engine',type=Path,required=True);p.add_argument('--output',type=Path,required=True)
    a=p.parse_args();exe=a.engine/'Ikemen_GO.exe'
    require(exe.is_file() and sha(exe)==EXPECTED,'Exact R18-A/B prepared audit executable required')
    a.output.mkdir(parents=True,exist_ok=False);report={'engineSha256':EXPECTED,'cases':[]}
    for mode in ('default','mode2'):
        for seat in (0,1):
            for i,kick in enumerate(('a','b')):
                state=(1500 if mode=='default' else 1550)+10*i
                for outcome in ('whiff','hit','guard'):
                    name=f'{mode}-{state}-p{seat+1}-{outcome}'
                    dist=300 if outcome=='whiff' else 68
                    # Only hold guard after the launcher begins, to avoid changing spacing before command entry.
                    other=[[19,205,'B']] if outcome=='guard' else []
                    root=half_circle(kick)
                    row={'name':name,'status':'FAILED','stages':{}}
                    try:
                        def probe(suffix,keys,chain):
                            rows,h=run(a,a.output,name+'-'+suffix,mode,seat,dist,keys,other)
                            e=inspect(rows,seat,chain);e['traceSha256']=h;row['stages'][suffix]=e
                            return rows,e
                        baseline,e=probe('root',root,[state])
                        require((e['targetDamage']==0 if outcome=='whiff' else e['targetDamage']>0) and e['guarded']==(outcome=='guard'),'contact control failed')
                        if mode=='mode2':
                            first=frame_for_age(baseline,seat,state,7 if i==0 else 10)
                            wrong=root+double_forward(first,'a' if i else 'b')
                            probe('wrong-button',wrong,[state])
                            # Press beyond source latch, with neutral frames separating it from the initial half-circle.
                            late=frame_for_age(baseline,seat,state,18 if i==0 else 25)
                            probe('late',root+double_forward(late,kick),[state])
                            keys=root+double_forward(first,kick)
                            link,_=probe('one-follow',keys,[state,state+1])
                            second=frame_for_age(link,seat,state+1,6)
                            _,e=probe('two-follow',keys+double_forward(second,kick),[state,state+1,1552])
                            if outcome=='hit':
                                # A missed finisher must fail, rather than accepting the first-hit-only hit flag.
                                require(e['forcedStates']==[5620,5621,5622],'finisher did not reproduce original three target states')
                            if outcome!='hit':
                                require(not e['forcedStates'],'unexpected forced target in control')
                        row['status']='verified'
                    except (OSError,ValueError,subprocess.SubprocessError) as error:
                        row['reason']=str(error)
                    report['cases'].append(row)
                    (a.output/'summary.json').write_text(json.dumps(report,indent=2)+'\n')
                    print(name,row['status'],row.get('reason',''),flush=True)
    return int(any(c['status']!='verified' for c in report['cases']))

if __name__=='__main__':
    raise SystemExit(main())
