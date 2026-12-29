"""Bind two original normal variants to the *same* mixed session and verified size rules."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q138'))
from session_product import ROOT,PINS,compile_session,archive_inputs,build_ir,require,encode


def compile_close(a):
    raw=compile_session(a.archives,a.engine,[a.subject,a.peer])
    require(sha256(raw).hexdigest()=='65ef7bbd51d28bec78d9d0b71e7c46ebcafa3b60b71aa2fd18d0d34339d3efcd',
            'unverified mixed session')
    session=json.loads(raw)
    roots=session['roots']
    source=(a.engine/'src/char.go').read_text()
    require('cs.weight = 100\n' in source and 'cs.pushfactor = 1\n' in source,'push defaults')
    packages={sha256(p.read_bytes()).hexdigest():p for p in a.archives.glob('*.zip')}
    for pin,_ in PINS:
        src,air,missing,_=archive_inputs(packages[pin],ikemen_root=a.engine,act_request='1')
        ir=build_ir(src,air)
        require(not missing and not any(k.lower() in ('weight','pushfactor','pushpriority')
                for row in ir['otherSections'] for k,_ in row['entries'] if row['title']=='size')
                and not any(c['type'] in ('width','playerpush') for s in ir['states']
                            if s['number'] in (-3,-2,-1,0,20,205) for c in s['controllers']),
                'unverified size or player push override')

    normal=a.normal.read_bytes()
    require(sha256(normal).hexdigest()=='82d7c36c12ee3a18c21b4770924763e7e235277d26e8bacee9721d7c490dfc65',
            'unverified normal set')
    profiles=json.loads(normal)
    far,near=profiles['profiles']
    require(far==json.loads(a.subject.read_bytes()) and far['archiveSha256']==near['archiveSha256'],
            'unrelated normal variants')

    def site(program,state):
        body,=[s for s in program['states'] if s['state']==state]
        hit,=[c for c in body['controllers'] if c['kind']=='hitdef']
        return hit,hit['effect']['payload'],body['controllers'].index(hit)
    _,old,_=site(far,200)
    c,new,index=site(near,205)
    require({k for k in old.keys()|new.keys() if old.get(k)!=new.get(k)}=={'sparkxy','ground.velocity'},
            'independent guard response needed')
    strike=roots[0]['attack']
    strike.update(state=205,controllerIndex=index,attackerFile=c['file'],attackerLine=c['line'],
                  attackerSha256=c['sha256'],guardVelocity=float(new['ground.velocity'].split(',')[0]))
    roots[1]['incoming'].update(strike)
    x,y=map(int,new['sparkxy'].split(','))
    roots[0]['spark']['offset']=[x,y]
    group,sample=map(int,re.fullmatch(r'[sS](\d+),\s*(\d+)',new['hitsound']).groups())
    cue=dict(state=205,line=c['line'],group=group,sample=sample,channel=-1,x=x,y=y)

    def track(doc,n):
        air,=[s for s in doc['normalAttack']['contactGeometry']['actions'] if s['action']==n]
        return air
    box,=[b for frame in track(near,205)['attack'] for b in frame]
    idle=track(json.loads(a.peer.read_bytes()),0)['hurt']
    limits=[max(b[2]+box[2] for b in frame if b[3]>=box[1] and b[1]<=box[3]) for frame in idle]
    require(len(limits)==15 and min(limits)==53,'unproved stationary reach')
    return encode(dict(scope='mixed-retry-close-v1',normalSet=profiles,roots=roots,engine=session['engine'],
                       cue=cue,weight=100,pushFactor=1,dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('archives','engine','subject','peer','normal','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    args=parser.parse_args()
    require(not any(args.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,args.engine,args.archives)),
            'private output only')
    result=compile_close(args)
    with args.out.open('xb') as stream:
        stream.write(result)
    print('close',sha256(result).hexdigest())
