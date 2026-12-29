"""Bind the opponent's forward run to the original aerial normal and ground receiver."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q193'))
from air_reply_product import (PINS,ROOT,ENGINE,archive_inputs,build_ir,identity,select,section,
                               tracks,encode,require)


def product(archives,engine,subject,peer,session,reply):
    for name,pin in ENGINE.items():
        require(sha256((engine/name).read_bytes()).hexdigest()==pin,'engine drift '+name)
    for path,pin in [(subject,PINS[0][1]),(peer,PINS[1][1]),
                     (session,'65ef7bbd51d28bec78d9d0b71e7c46ebcafa3b60b71aa2fd18d0d34339d3efcd'),
                     (reply,'800c89ee045e573883f07a2d55fb054f706b0ed6ad9e6b68bf88b93f87410045')]:
        require(sha256(path.read_bytes()).hexdigest()==pin,'changed root input')
    packages={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}

    def source(i,sounds):
        package=packages[PINS[i][0]]
        src,air,missing,prov=archive_inputs(package,ikemen_root=engine,act_request='1')
        require(not missing,'missing owner source')
        return src,build_ir(src,air),prov,identity(package,prov,sounds)

    src,ir,prov,runner=source(1,{(3,0),(3,1)})
    data=json.loads(peer.read_bytes())
    ff,=[c for c in data['horizontalInput']['commands'] if c['name']=='FF']
    entry,=[c for s in data['states'] if s['state']==-1 for c in s['controllers']
            if c['effect']=={'value':100} and c['kind']=='changestate']
    run,brake=[select(ir,prov,n) for n in (100,101)]
    ops=[dict(site=c['line'],**dict(c['entries'])) for c in run['controllers']]
    require([c['type'].lower() for c in ops]==['playsnd','playsnd','stopsnd','assertspecial',
            'changestate','velset','changestate','changestate'] and ops[3]['flag']=='NoWalk'
            and ops[6]['value']=='101' and ops[6]['ctrl']=='1' and
            ops[2]['trigger1']==ops[6]['trigger1']=='command != "holdfwd" && Time >= 10'
            and ops[5]['x']=='const(velocity.run.fwd.x)' and ff['kind']=='double-forward',
            'different run controller contract')
    require(dict(run['entries'])==dict(type='S',movetype='A',physics='S',ctrl='0',anim='100',velset='0')
            and dict(brake['entries'])==dict(type='S',physics='S',anim='101',velset='0') and
            [dict(c['entries']) for c in brake['controllers']]==
            [dict(type='ChangeState',trigger1='AnimTime = 0',value='0',ctrl='1')],
            'unbound movement or brake source')
    velocity=float(section(ir,'velocity')['run.fwd'].split(',')[0])
    motion=tracks(ir,src,(100,101,120))
    require(all(not any(a['attack']) for a in motion) and min(motion[1]['durations'])>0,
            'unexpected running attack or non-finite brake')
    src,ir,prov,attacker=source(0,{(1,0),(2,0)})
    strike=json.loads(reply.read_bytes())
    h,=[op for op in strike['ops'] if op['kind']=='hitdef']
    fields=h['effect']['authored']
    actual=select(ir,prov,600)
    require(actual['controllers'][2]['line']==h['site'] and fields['ground.type']=='High' and
            fields['guardflag']=='HA' and fields['ground.hittime']==fields['ground.slidetime'] and
            fields['damage'].isdigit(),'unbound aerial hit')
    s=json.loads(session.read_bytes())
    basis=s['roots'][1]['incoming']
    require(actual['file']==basis['attackerFile'] and runner['archiveSha256']==data['archiveSha256']
            and attacker['archiveSha256']==strike['owner']['archiveSha256'],'wrong operation owner')
    # WinMUGEN guard defaults in char.go 931–947. Hit time alone gains +1.
    slide=int(fields['ground.slidetime'])
    guard=dict(basis,state=600,controllerIndex=2,attackerLine=h['site'],
               attackerPause=h['effect']['pause'][0],shakeTime=h['effect']['pause'][1],
               hitTime=slide,slideTime=slide,ctrlTime=slide,guardVelocity=float(fields['ground.velocity']))
    sparks=tracks(ir,src,[int(fields[k][1:]) for k in ('sparkno','guard.sparkno')])
    power=json.loads(subject.read_bytes())['normalAttack']['settlement']['multipliers']
    return encode(dict(scope='run-into-air-reply-v1',engine=ENGINE,runner=runner,attacker=attacker,
        command=ff,site=entry['line'],run=dict(run['entries']),brake=brake,ops=ops,velocity=velocity,
        motion=motion,hit=h,payload=sha256(encode(h)).hexdigest(),power=power,guard=guard,sparks=sparks,
        dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for name in ('archives','engine','subject','peer','session','reply','out'):
        p.add_argument('--'+name,type=Path,required=True)
    a=p.parse_args()
    require(not any(a.out.resolve().is_relative_to(x.resolve()) for x in (ROOT,a.archives,a.engine)),
            'private destination only')
    data=product(a.archives,a.engine,a.subject,a.peer,a.session,a.reply)
    with a.out.open('xb') as f:
        f.write(data)
    print('product',sha256(data).hexdigest())
