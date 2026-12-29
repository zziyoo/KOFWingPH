"""Compile the missing guard resources and receipt for a parent-bound helper."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT/'tools/Q133'),str(ROOT/'tools/Q138')]
from parent_cast import compile_cast, PIN, select
from session_product import archive_inputs, build_ir, encode, identity, read_sff, require


def product(args):
    raw = compile_cast(args.archives,args.engine,args.pair)
    require(sha256(raw).hexdigest()=='0890fd83947370d9c24d091dabda8d96206b33b97c7a61611ac6c37084f82672',
            'unverified cast source')
    session = args.session.read_bytes()
    require(sha256(session).hexdigest()=='65ef7bbd51d28bec78d9d0b71e7c46ebcafa3b60b71aa2fd18d0d34339d3efcd',
            'unverified receiver source')
    owner, peer = json.loads(session)['roots']
    path, = [p for p in args.archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PIN]
    src,air,missing,prov = archive_inputs(path,ikemen_root=args.engine,act_request='1')
    require(not missing and src.sprite_source,'missing resources')
    ir = build_ir(src,air)
    state = select(ir,prov,2020)
    index, = [i for i,c in enumerate(state['controllers']) if c['type']=='hitdef']
    hit = json.loads(raw)['states'][2]['controllers'][index]
    e = hit['effect']
    require(e['guardflag']=='M' and e['getpower']=='0' and e['fall']=='1' and
            not any(k.startswith('guard.') and k!='guard.sparkno' or k=='givepower' for k in e),
            'different guard defaults')
    cue = tuple(map(int,e['guardsound'][1:].split(',')))
    number = int(e['guard.sparkno'][1:])
    spark, = [a for a in ir['actions'] if a['action']==number]
    sprites = Counter((s.group,s.image) for s in read_sff(src.sprite_source[1]))
    require(all(sprites[f['group'],f['image']]==1 for f in spark['frames']),'missing guard sprite')
    durations = [f['time'] for f in spark['frames']]
    require(spark['loop_start'] is None and min(durations)>0,'unbounded spark')
    # Pre-Ikemen guard defaults, char.go 931-943 and 1042.
    motion = {k:v for k,v in peer['incoming'].items() if k.startswith('receiver') or k.endswith('Friction')}
    pause,shake = map(int,e['pausetime'].split(','))
    slide = int(e['ground.slidetime'])
    receipt = dict(**motion,state=state['number'],controllerIndex=index,attackerLine=hit['line'],
                   attackerFile=state['file'],attackerSha256=ir['sourceFiles'][state['file']],
                   attackerPause=pause,shakeTime=shake,hitTime=slide,slideTime=slide,ctrlTime=slide,
                   guardVelocity=float(e['ground.velocity'].split(',')[0]))
    return encode(dict(scope='parent-recast-v1',owner=identity(path,prov,{cue}),
                       receiver=peer['owner']['archiveSha256'],receipt=receipt,
                       sound=cue,animation=number,durations=durations,
                       dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for key in ('archives','engine','pair','session','out'):
        p.add_argument('--'+key,type=Path,required=True)
    args=p.parse_args()
    require(not any(args.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,args.archives,args.engine)),
            'private output required')
    data=product(args)
    with args.out.open('xb') as stream:
        stream.write(data)
    print('recast',sha256(data).hexdigest())
