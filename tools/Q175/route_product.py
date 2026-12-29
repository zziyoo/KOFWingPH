"""Bind the attack owner's guard defaults to the opposing source library."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q174'))
from launch_product import (PINS,ENGINE,archive_inputs,build_ir,compile_library,identity,
                            select,encode,require,tracks,_expr,section)



def compile_routes(archives,engine,session,launch):
    for file,pin in ENGINE.items():
        require(sha256((engine/file).read_bytes()).hexdigest()==pin,'source VM drift')
    require(sha256(session.read_bytes()).hexdigest()=='65ef7bbd51d28bec78d9d0b71e7c46ebcafa3b60b71aa2fd18d0d34339d3efcd'
            and sha256(launch.read_bytes()).hexdigest()=='5c54bbe268ae7e900a922108d0698fb921d0cb3b25e7071078d31763dcfb55d4',
            'unknown input owner')
    victim=json.loads(session.read_bytes())['roots'][0]
    attacker=json.loads(launch.read_bytes())['attacker']
    paths={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}

    def owner(i):
        path=paths[PINS[i][0]]
        src,air,missing,prov=archive_inputs(path,ikemen_root=engine,act_request='1')
        require(not missing,'incomplete source')
        return path,src,air,prov,build_ir(src,air)

    def size(ir):
        # char.go CharSize.init defaults, overridden only by authored Size.
        size=section(ir,'size')
        mass=int(size.get('weight',100))
        factor=float(size.get('pushfactor',1))
        require(mass==100 and factor==1,'unverified push factors')
        return dict(weight=mass,factor=factor,height=int(size['height']))

    _,src,air,prov,ir=owner(0)
    receiver_size=size(ir)
    lib=compile_library(src,air,ir,standing_only=True)
    down,=[c for c in ir['commands'] if dict(c['entries']).get('name')=='"holddown"']
    require(dict(down['entries'])==dict(name='"holddown"',command='/$D',time='1'),'down command')
    # Kyo owns 10 and 11, but uses public 12. Only 10 and 12 run
    # before the late 120 transfer in the verified input domain.
    require(10 not in lib['selected'] and 11 not in lib['selected'] and 12 in lib['selected'],
            'different crouch precedence')
    lower=select(ir,prov,10)
    require(dict(lower['entries'])==dict(type='C',physics='C',anim='10'),'wrong initial posture')
    controls=[]
    for c in lower['controllers']:
        fields=dict(c['entries'])
        kind=fields.pop('type').lower()
        trigger=_expr(fields.pop('trigger1'))
        require((kind,set(fields).pop()) in [('velmul','x'),('changestate','value')] and len(fields)==1,
                'unlinked crouch body')
        controls.append(dict(line=c['line'],kind=kind,trigger=trigger,effect={k:_expr(v) for k,v in fields.items()}))
    start=lib['declarations']['12']
    lines=src.native_common.text.splitlines()
    require(lines[start-1].strip()=='[StateDef 12; type: S; physics: S; anim: 12;]' and
            [line.strip() for line in lines[start:start+4] if line.strip()]==
            ['if animTime = 0 {','changeState{value: 0}','}'],'unverified common rise')
    crouch=[dict(state=10,line=lower['line'],owner=ir['sourceFiles'][lower['file']],controllers=controls),
            dict(state=12,line=start,owner=lib['sha256'],controllers=[
                dict(line=start+3,kind='changestate',trigger=_expr('animtime = 0'),effect=dict(value=_expr('0')))])]
    posture=tracks(ir,src,(10,12,121,131))
    path,src,air,prov,ir=owner(1)
    rows=[]
    sounds=set()
    for state in attacker['states'][:2]:
        n=state['state']
        body=select(ir,prov,n)
        hit,=[c for c in state['controllers'] if c['kind']=='hitdef']
        i=state['controllers'].index(hit)
        e=hit['effect']
        h=e['authored']
        require(body['controllers'][i]['line']==hit['line'] and h['guardflag'] in ('MA','HA')
                and not any(k.startswith('guard.') and k not in ('guard.sparkno','guard.velocity') for k in h)
                and 'givepower' not in h and 'getpower' not in h and 'guard.pausetime' not in h,'guard default drift')
        sound=tuple(map(int,re.fullmatch(r'[sS](\d+),\s*(\d+)',h['guardsound']).groups()))
        sounds.add(sound)
        spark=int(re.fullmatch(r'[sS](\d+)',h['guard.sparkno'])[1])
        # Pinned char.go 931–944. Legacy guard timers inherit ground slide.
        receipt={k:v for k,v in victim['incoming'].items() if k.startswith('receiver') or k.endswith('Friction')}
        receipt.update(state=n,controllerIndex=i,attackerLine=hit['line'],attackerFile=victim['incoming']['attackerFile'],attackerSha256=state['source'],
                       attackerPause=e['pause'][0]-1,shakeTime=e['pause'][1],slideTime=e['slide'],
                       hitTime=e['slide'],ctrlTime=e['slide'],guardVelocity=float(h.get('guard.velocity',e['velocity'][0])))
        require(receipt['attackerSha256']==victim['incoming']['attackerSha256'],'different attack file')
        rows.append(dict(state=n,receipt=receipt,mask=h['guardflag'],spark=spark,sound=sound))
    animations=tracks(ir,src,tuple(r['spark'] for r in rows))
    return encode(dict(scope='directional-guard-v1',attacker=identity(path,prov,sounds),guard=rows,
                       sizes=[receiver_size,size(ir)],animations=animations,receiver=victim['owner']['archiveSha256'],downLine=down['line'],
                       posture=posture,crouch=crouch,dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','session','launch','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.archives,a.engine)),
            'private output only')
    wire=compile_routes(a.archives,a.engine,a.session,a.launch)
    with a.out.open('xb') as f:
        f.write(wire)
    print('product',sha256(wire).hexdigest())
