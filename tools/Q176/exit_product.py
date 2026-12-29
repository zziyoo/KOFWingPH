"""Resolve the receiver-owned idle crouch missing from the common guard handoff."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q175'))
from route_product import (PINS,ENGINE,archive_inputs,build_ir,compile_library,select,
                           encode,require,tracks,_expr)


def compile_exit(archives,engine,routes):
    proof=routes.read_bytes()
    require(sha256(proof).hexdigest()=='a944a6f37dafa955f635404579e15b4bb8a37dfdb584263cac5080c0eca83f71',
            'unknown guard library')
    guard=json.loads(proof)
    for file,pin in {**ENGINE,'src/anim.go':'6ad177a0286b2b432af76c08f688e7747e1ac53548a0dff70887d959defa7bd2'}.items():
        require(sha256((engine/file).read_bytes()).hexdigest()==pin,'different source VM')
    require(guard['receiver']==PINS[0][0],'receiver drift')
    paths=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==guard['receiver']]
    require(len(paths)==1,'ambiguous or absent authorized owner')
    src,air,missing,prov=archive_inputs(paths[0],ikemen_root=engine,act_request='1')
    require(not missing,'missing source dependency')
    ir=build_ir(src,air)
    lib=compile_library(src,air,ir,standing_only=True)
    rise,=[c for c in guard['crouch'] if c['state']==12]
    require(11 not in lib['selected'] and 12 in lib['selected'] and rise['owner']==lib['sha256']
            and rise['line']==lib['declarations']['12'],'different posture ownership')
    idle=select(ir,prov,11)
    header=dict(idle['entries'])
    require(header==dict(type='C',physics='C',anim='11',sprpriority='0'),'unverified own crouch header')
    actions=[]
    for c in idle['controllers']:
        fields=dict(c['entries'])
        require(len(fields)==len(c['entries']),'duplicate crouch field')
        kind=fields.pop('type').lower()
        trigger=_expr(fields.pop('trigger1'))
        require((kind=='velset' and set(fields)=={'x'}) or
                (kind=='changeanim' and set(fields)=={'value'}),'unlinked crouch effect')
        actions.append(dict(line=c['line'],kind=kind,trigger=trigger,
                            effect={k:_expr(v) for k,v in fields.items()}))
    require([a['kind'] for a in actions]==['velset','changeanim'],'incomplete idle body')
    track,=tracks(ir,src,(int(header['anim']),))
    require(track['durations']==[-1] and not any(track['attack']),'unverified held animation')
    return encode(dict(scope='held-guard-exit-v1',receiver=guard['receiver'],line=idle['line'],
                       source=ir['sourceFiles'][idle['file']],common=rise['owner'],header=header,
                       controllers=actions,animation=track,dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','routes','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),
            'private output only')
    wire=compile_exit(a.archives,a.engine,a.routes)
    with a.out.open('xb') as out:
        out.write(wire)
    print('product',sha256(wire).hexdigest())
