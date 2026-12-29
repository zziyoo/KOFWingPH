"""Bind one owned aerial normal to the compiled negative states and landing program."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q174'))
from launch_product import PINS,ENGINE,archive_inputs,build_ir,identity,select,section,tracks,encode,require


def product(archives,engine,subject,air):
    for name,pin in ENGINE.items():
        require(sha256((engine/name).read_bytes()).hexdigest()==pin,'engine drift '+name)
    archive,expected=PINS[0]
    require(sha256(subject.read_bytes()).hexdigest()==expected and
            sha256(air.read_bytes()).hexdigest()=='4b1009512f65f72e6a539e28166d329eea82c35d7d78507da67375d012744d65',
            'different quiet owner or landing')
    package,=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==archive]
    src,animations,missing,prov=archive_inputs(package,ikemen_root=engine,act_request='1')
    root=json.loads(subject.read_bytes())
    require(not missing and archive==root['archiveSha256']==json.loads(air.read_bytes())['receiver']['archiveSha256'],
            'unbound owner')
    command,=[s for s in root['states'] if s['state']==-1]
    edge,=[c for c in command['controllers'] if c['kind']=='changestate' and c['effect']=={'value':600}]
    require(any(t['value']=='=' and t['args'][0]['value']=='command' and t['args'][1]['value']=='x'
                for t in edge['all']),'missing physical X')
    ir=build_ir(src,animations)
    state=select(ir,prov,edge['effect']['value'])
    header=dict(state['entries'])
    require(header==dict(type='A',movetype='A',physics='A',anim='600',ctrl='0',juggle='8',
                         poweradd='0',sprpriority='2') and len(header)==len(state['entries']),'different state')
    ops=[]
    sounds=set()
    for c in state['controllers']:
        fields=dict(c['entries'])
        require(len(fields)==len(c['entries']),'duplicate field')
        kind=fields.pop('type').lower()
        clock,at=fields.pop('trigger1').lower().replace(' ','').split('=')
        if kind=='playsnd':
            group,sample=map(int,fields.pop('value').split(','))
            require(clock=='animelem' and not fields,'unknown sound timing')
            sounds.add((group,sample))
            effect=dict(group=group,sample=sample,channel=-1)
        else:
            require(kind=='hitdef' and clock=='time' and int(at)==0 and
                    fields['attr'].replace(' ','')=='A,NA' and fields['guardflag']=='HA' and
                    set(fields)==set('attr damage guardflag priority pausetime sparkno guard.sparkno sparkxy hitsound guardsound ground.type ground.slidetime ground.hittime ground.velocity air.velocity'.split()),
                    'unlinked strike')
            effect=dict(priority=int(fields['priority']),damage=int(fields['damage']),
                        pause=list(map(int,fields['pausetime'].split(','))),authored=fields)
        ops.append(dict(site=c['line'],kind=kind,clock=clock,at=int(at),effect=effect))
    require([op['kind'] for op in ops]==['playsnd','playsnd','hitdef'],'unknown body')
    anim,=tracks(ir,src,(int(header['anim']),))
    require(anim['durations'][-1]==-1 and any(anim['attack']),'incomplete air attack')
    movement=section(ir,'movement')
    return encode(dict(scope='air-reply-whiff-v1',engine=ENGINE,owner=identity(package,prov,sounds),
        command=edge['line'],header=header,ops=ops,animation=anim,gravity=float(movement['yaccel']),
        dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','subject','air','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),
            'private output only')
    data=product(a.archives,a.engine,a.subject,a.air)
    with a.out.open('xb') as out:
        out.write(data)
    print('product',sha256(data).hexdigest())
