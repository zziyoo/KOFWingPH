"""Lower a source root's BB, airborne retreat and landing for the guard session."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q174'))
from launch_product import (PINS,ENGINE,archive_inputs,build_ir,select,identity,encode,require,
                            tracks,_expr,section)


def product(archives,engine,subject):
    for name,expected in ENGINE.items():
        require(sha256((engine/name).read_bytes()).hexdigest()==expected,'different engine')
    wire=subject.read_bytes()
    require(sha256(wire).hexdigest()=='d75e83a6b9bdb50dac77dbac8abd0afdc70e0009743ab4c789354f991b9fe896',
            'unverified root')
    root=json.loads(wire)
    path,=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PINS[0][0]]
    src,air,missing,prov=archive_inputs(path,ikemen_root=engine,act_request='1')
    require(not missing and src.sprite_source and root['archiveSha256']==PINS[0][0],'owner or resource')
    ir=build_ir(src,air)
    cmd,=[r for r in ir['commands'] if dict(r['entries']).get('name')=='"BB"']
    keys=dict(cmd['entries'])
    require(keys['command']=='B, B' and set(keys)=={'name','command','time'},'unexpected direction command')
    route,=[c for s in root['states'] if s['state']==-1 for c in s['controllers']
            if c['kind']=='changestate' and c['effect']=={'value':105}]
    require(route['sha256']==ir['sourceFiles'][cmd['file']] and
            route['groups']==[[_expr('command = "BB"'),_expr('statetype = S'),_expr('ctrl')]],
            'priority or command source')
    speed=list(map(float,section(ir,'velocity')['run.back'].split(',')))
    accel=float(section(ir,'movement')['yaccel'])
    sounds=set()
    bodies=[]
    for n,expected in ((105,['playsnd','velset','changestate']),
                       (106,['playsnd','velset','posset','makedust','changestate'])):
        state=select(ir,prov,n)
        header=dict(state['entries'])
        posture='A' if n==105 else 'S'
        require(header['type']==header['physics']==posture and header['ctrl']=='0' and
                int(header['anim'])==n,'unlinked retreat posture')
        ops=[]
        for c in state['controllers']:
            # Repeated trigger1 fields are an ordered AND, never a dictionary.
            terms=[_expr(v) for k,v in c['entries'] if k in ('triggerall','trigger1')]
            fields=[(k,v) for k,v in c['entries'] if k not in ('triggerall','trigger1')]
            e=dict(fields)
            require(terms and len(e)==len(fields),'unverified controller')
            kind=e.pop('type').lower()
            if kind=='playsnd':
                value=re.fullmatch(r'[sS](\d+),\s*(\d+)',e.pop('value'))
                pair=tuple(map(int,value.groups()))
                sounds.add(pair)
                effect=dict(sound=pair)
            elif kind=='makedust':
                effect=dict(offset=list(map(int,e.pop('pos').split(','))),spacing=int(e.pop('spacing')))
            else:
                names={'velset':['x','y'],'posset':['y'],'changestate':['value'] if n==105 else ['value','ctrl']}
                effect={k:_expr(e.pop(k)) for k in names[kind]}
            require(not e,'unlinked controller parameter')
            ops.append(dict(line=c['line'],kind=kind,terms=terms,effect=effect))
        require([c['kind'] for c in ops]==expected and (n!=105 or len(ops[-1]['terms'])==3),'control order')
        bodies.append(dict(state=n,header=header,line=state['line'],source=ir['sourceFiles'][state['file']],controllers=ops))
    return encode(dict(scope='guard-retreat-v1',owner=identity(path,prov,sounds),site=route['line'],
        command=cmd['line'],window=int(keys['time']),speed=speed,gravity=accel,bodies=bodies,
        animations=tracks(ir,src,(105,106)),dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','archives','subject','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),'private output only')
    data=product(a.archives,a.engine,a.subject)
    with a.out.open('xb') as file:
        file.write(data)
    print('product',sha256(data).hexdigest())
