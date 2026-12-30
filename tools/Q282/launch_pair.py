"""Extend the private grounded pair product through source launch and borrowed contact."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q281'))
from ground_pair import build as grounded,load,canonical,normalized,need,collision_boxes,chain_product

def build(bank,engine,archive):
    p=grounded(bank,engine,archive)
    states={}
    for n in (0,5000,5001,5030,5035,5050):
        [s]=bank.states[n]
        states[n]=dict(header=dict(s['entries']),controllers=[dict(c['entries']) for c in s['controllers']])
    digest=sha256(canonical(states)).hexdigest()
    need(digest=='9a00666b2848865f859ebf149c6e6a9512303e2054f891d21ce84b14cf1b9a27','unproved launch/return controller inventory')
    [size]=[dict(s['entries']) for s in bank.ir['otherSections'] if s['title']=='size']
    [h]=[dict(c['entries']) for c in bank.states[1551][0]['controllers'] if c['type']=='hitdef' and dict(c['entries']).get('attr')]
    need(h['id']=='50' and h['fall']=='1' and h['air.animtype'].lower()=='back' and
         normalized(h['ground.velocity'])=='-4.5-ifelse(var(40),0.5,0),-6.5-ifelse(var(40),0.5,0)' and
         normalized(h['air.velocity'])==normalized(h['ground.velocity']) and
         normalized(h['pausetime'])=='11+(helper(40000),var(0)),13' and h['ground.cornerpush.veloff']=='0' and h['air.cornerpush.veloff']=='0',
         'unsupported second launch')
    for n in (5030,5035,5050):
        [a]=bank.actions[n];times=[f['time'] for f in a['frames']]
        need(a['loop_start'] is None and all(not f.get('flip') for f in a['frames']) and
             all(t>0 for t in times[:-1]) and (times[-1]>0 or n==5050 and times[-1]==-1),'unsupported launch AIR')
        p['tracks'].append(dict(action=n,durations=times,hurt=collision_boxes(a,2,normalize_edges=True,allow_degenerate=True),attack=[[] for _ in times]))
    need(5060 not in bank.actions,'unproved 5050 one-time alternate animation')
    [a]=bank.actions[1552]
    next(t for t in p['tracks'] if t['action']==1552)['attack']=collision_boxes(a,1,normalize_edges=True,allow_degenerate=False)
    chain=chain_product(bank,engine,[1550,1551,1552],5620)
    p.update(schema='source-grounded-followup-pair-v2',launchControllers=digest,
        airSize=[-int(size['air.back']),-int(size['height']),int(size['air.front']),0],
        launchVX=-4.5,launchVY=-6.5,launchAccel=float(h['yaccel']),launchHitTime=int(h['air.hittime'])+1,
        thirdWindow=chain['states'][2]['hit']['window'])
    return p

if __name__=='__main__':
    parser=ArgumentParser()
    for k in ('archive','engine','out'):parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args();need(not a.out.resolve().is_relative_to(ROOT),'private output only')
    raw=canonical(build(load(a.archive,a.engine),a.engine,a.archive))
    with a.out.open('xb') as f:f.write(raw)
    print(sha256(raw).hexdigest())
