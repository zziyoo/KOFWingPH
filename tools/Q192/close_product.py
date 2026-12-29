"""Bind the existing near/far normal compiler to its ordered X predicate and airborne receiver."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys
import json
import re

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q174'))
from launch_product import PINS,ENGINE,encode,require


def product(engine,peer,normal,air):
    for name,pin in ENGINE.items():
        require(sha256((engine/name).read_bytes()).hexdigest()==pin,'engine drift '+name)
    require(sha256(peer.read_bytes()).hexdigest()==PINS[1][1] and
            sha256(air.read_bytes()).hexdigest()=='4b1009512f65f72e6a539e28166d329eea82c35d7d78507da67375d012744d65',
            'different mixed owner or air reaction')
    profile=json.loads(normal.read_bytes())
    base,_,near=profile['profiles']
    require(profile['actualNormalSet']=='two-far-one-near-session-v1' and base==json.loads(peer.read_bytes())
            and near['archiveSha256']==base['archiveSha256'],'foreign normal set')
    def state(doc,n):
        row,=[s for s in doc['states'] if s['state']==n]
        return row['controllers']
    selects=[c for c in state(near,-1) if c['kind']=='changestate' and
             (c['effect'] or {}).get('value') in (200,201) and
             any(x['kind']=='binary' and x['value']=='=' and x['args'][0]['value']=='command'
                 and x['args'][1]['kind']=='string' and x['args'][1]['value']=='x' for x in c['all'])]
    require([c['effect']['value'] for c in selects]==[201,200],'ambiguous human selection')
    gate,=[x for x in selects[0]['all'] if x['value']=='<=']
    require(gate['kind']=='binary' and gate['args'][0]['value']=='p2bodydist x'
            and gate['args'][1]['kind']=='number','foreign distance predicate')
    hit,end=state(near,201)
    require((hit['kind'],end['kind'])==('hitdef','changestate'),'unlinked near body')
    fields=hit['effect']['payload']
    # These omissions resolve through the pinned HitDef defaults. Retain
    # the actual profile, including its own ground clocks and spark offsets.
    char=(engine/'src/char.go').read_text()
    require('int32(HF_H | HF_L | HF_A | HF_F)' in char and 'hd.air_type = hd.ground_type' in char
            and 'hitflag' not in fields and 'air.type' not in fields and fields['ground.type']=='High'
            and fields['animtype']=='Light' and not {'air.fall','fall','air.animtype','yaccel'}.intersection(fields),
            'unsupported airborne response')
    reaction=json.loads(air.read_bytes())
    require(reaction['hitflag']=='MAF' and reaction['guardflag']==fields['guardflag']
            and reaction['pause']==list(map(int,fields['pausetime'].split(',')))
            and reaction['velocity']==list(map(float,fields['air.velocity'].split(',')))
            and reaction['hitTime']==int(fields['air.hittime'])
            and fields['sparkno'].lower()=='s7000','air clocks or spark differ')
    x,y=map(int,fields['sparkxy'].split(','))
    group,sample=map(int,re.fullmatch(r'[sS](\d+),\s*(\d+)',fields['hitsound']).groups())
    return encode(dict(scope='pursuit-x-v1',normalSet=profile,limit=int(gate['args'][1]['value']),
                       sites=[c['line'] for c in selects],
                       cue=dict(state=201,line=hit['line'],group=group,sample=sample,channel=-1,x=x,y=y),
                       dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','peer','normal','air','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in
                    (Path(__file__).resolve().parents[2],a.engine)),'private output only')
    data=product(a.engine,a.peer,a.normal,a.air)
    with a.out.open('xb') as file:
        file.write(data)
    print('product',sha256(data).hexdigest())
