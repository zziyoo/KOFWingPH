"""Project verified Q182-T dual-run observations into Q178 body-only cases.

Input and output all stay private. No simulation is driven by these rows.
The digest is the previously verified canonical two-run proof.
"""
import argparse
import gzip
import hashlib
import json
import os
from pathlib import Path

DIGEST = '86248d7f070ec07fbbb8553ba8755260e0e696ee776cdbde0aaa58ba4f15e25d'
ROUTES = ('hold', 'tap', 'walk', 'turn', 'shortjump', *(
    k+'-'+m for k in ('x','y','a','b') for m in ('near','far','back','downback')))
STATES = (10, 11, 12)


def demand(ok, why):
    if not ok:
        raise ValueError(why)


def observations(path):
    raw = gzip.decompress(path.read_bytes()).splitlines()
    demand(b'PASS' in raw and sum(l.startswith(b'BIRTH ') for l in raw)==2, 'incomplete native route')
    return b''.join(l+b'\n' for l in raw if l.startswith((b'BIRTH ', b'Q182 ')))


def case(name, before, after, direct, states, animations):
    demand(before['minus']==0 and before['state'] in STATES, 'wrong body owner/phase')
    kinds=[c['kind'] for c in direct]
    demand(all(c['minus']==0 and c['state']==before['state'] for c in direct), 'foreign dispatch in body')
    demand(all(k in ('main.velSet','main.changeState','main.changeAnim') for k in kinds), 'unexpected native controller')
    change_state='main.changeState' in kinds
    change_anim='main.changeAnim' in kinds
    demand(not (change_state and change_anim), 'ambiguous request')
    demand(bool(states)==change_state and (bool(animations) or not change_anim), 'unobserved native transition')
    target=states[0]['state'] if change_state else None
    animation=animations[0]['anim'] if change_anim else None
    immediate=states[0] if change_state else after
    if not change_state:
        demand(immediate['state']==before['state'] and immediate['time']==before['time'], 'body mutated state clock')
        demand(immediate['anim']==(animation if change_anim else before['anim']), 'native animation request mismatch')
    return dict(route=name, seat=before['seat'], tick=before['tick'], seq=before['seq'],
        state=before['state'], time=before['time'], stateType=before['typeText'], physics=before['physicsText'],
        animation=before['anim'], animTime=before['animTime'], control=before['ctrl'],
        velocityX=before['xyvvBits'][2], expectedVelocityX=immediate['xyvvBits'][2],
        expectedControl=immediate['ctrl'], sites=[c['site'] for c in direct], targetState=target, changeAnimation=animation)


def extract(name, raw):
    stacks={0:[],1:[]}
    output=[]
    for line in raw.splitlines():
        if not line.startswith(b'Q182 '): continue
        row=json.loads(line[5:]); side=row.get('seat')
        if side not in stacks: continue
        stack=stacks[side]; event=row['event']
        if event=='body':
            stack.append([row,[],[],[]]);continue
        if event=='postBody':
            demand(stack, 'postBody without body')
            first,controllers,states,anims=stack.pop()
            if first['state'] in STATES:
                output.append(case(name,first,row,controllers,states,anims))
            continue
        if not stack: continue
        _,controllers,states,anims=stack[-1]
        if event=='controller':controllers.append(row)
        elif event=='state':states.append(row)
        elif event=='anim':anims.append(row)
    demand(not any(stacks.values()), 'incomplete native body')
    return sorted(output,key=lambda c:c['seq'])


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('proof',type=Path);ap.add_argument('output',type=Path);args=ap.parse_args()
    os.umask(0o077)
    proof=args.proof.resolve();target=args.output.resolve()
    demand(not target.exists() and not target.is_relative_to(Path(__file__).resolve().parents[2]), 'private fresh output required')
    checks=[];digest=hashlib.sha256()
    expected={f'{seat}-{route}.log.gz' for route in ROUTES for seat in (0,1)}
    for run in ('run1','run2'):
        demand({f.name for f in (proof/run).glob('*.log.gz')}==expected, 'missing or extra native route')
    for route in ROUTES:
        for seat in (0,1):
            name=f'{seat}-{route}.log.gz'
            a,b=(observations(proof/run/name) for run in ('run1','run2'))
            demand(a==b,'native runs differ '+name)
            digest.update(name.encode()+b'\n'+a)
            left,right=extract(name,a),extract(name,b)
            demand(left==right,'projected native bodies differ '+name)
            checks.extend(left)
    demand(digest.hexdigest()==DIGEST,'unproved native proof')
    demand(len(checks)==5506 and {r['state'] for r in checks}==set(STATES), 'incomplete posture evidence')
    with target.open('xb') as stream:
        stream.write(json.dumps(dict(nativeDigest=DIGEST,rounds=2,cases=checks),sort_keys=True,separators=(',',':')).encode())
    print('native body observations per run',len(checks),'two exact independent rounds')


if __name__=='__main__':main()
