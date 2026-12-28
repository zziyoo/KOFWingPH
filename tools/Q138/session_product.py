"""Join the two original source libraries to public standing guard and size proofs."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path[:0]=[str(ROOT/'tools/Q74'),str(ROOT/'tools/Q137')]
from peer_guard import _air,guard_program,hit_program
from public_fall import (ENGINE,PEER,archive_inputs,build_ir,compile_library,identity,read_sff,
                         require,encode)

PINS=[('f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb',
       'd75e83a6b9bdb50dac77dbac8abd0afdc70e0009743ab4c789354f991b9fe896'),
      (PEER,'ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a')]


def compile_session(archives,engine,products):
    for file,pin in ENGINE.items():
        require(sha256((engine/file).read_bytes()).hexdigest()==pin,'unverified engine '+file)
    roots=[]
    packages={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}
    for (pin,digest),product in zip(PINS,products,strict=True):
        path=packages[pin]
        raw=product.read_bytes()
        require(sha256(raw).hexdigest()==digest,'unverified attack program')
        actor=json.loads(raw)
        src,air,missing,prov=archive_inputs(path,ikemen_root=engine,act_request='1')
        require(not missing and src.sprite_source,'incomplete resources')
        ir=build_ir(src,air)
        lib=compile_library(src,air,ir,standing_only=True)
        info=ir['sourceInfo']
        cns=info['characterCnsMember']
        size,=[dict(r['entries']) for r in ir['otherSections'] if r['file']==cns and r['title']=='size']
        motion,=[r for r in ir['otherSections'] if r['file']==cns and r['title']=='movement']
        values=dict(motion['entries'])
        # char.go pushDetection first tests the two native size boxes.
        require(not info.get('coordinateScopeError') and not info.get('ikemenversion') and
                not any('sizebox' in k for k in size) and size['xscale']==size['yscale']=='1' and
                size['draw.offset'].replace(' ','')=='0,0' and
                not any(c['type']=='width' for s in ir['states'] if s['number'] in (-3,-2,-1,0,20,200)
                        for c in s['controllers']),'unverified size override')
        cmd,=[c for c in ir['commands'] if dict(c['entries']).get('name')=='"holdback"']
        require(dict(cmd['entries'])==dict(name='"holdback"',command='/$B',time='1'),'guard command')
        def public(fn):
            program=fn(src.native_common,lib,ir,src,engine,require,lib['sha256'])
            return dict(program=program,dependencyClosed=False,finalLinked=False)
        guard,hit=public(guard_program),public(hit_program)
        tracks=[_air(ir,n) for n in (120,121,130,131,140,141,150,151)]
        normal,=[s for s in actor['states'] if s['state']==200]
        site,=[c for c in normal['controllers'] if c['kind']=='hitdef']
        payload=site['effect']['payload']
        require(payload['guardflag'].upper()=='MA' and int(payload['damage'].split(',')[1])==0
                and not any(k.startswith('guard.') and k!='guard.sparkno' or k in ('getpower','givepower')
                            for k in payload),'unsupported guard defaults')
        sound=re.fullmatch(r'[sS](\d+),\s*(\d+)',payload['guardsound'])
        require(sound and re.fullmatch(r'[sS]\d+',payload['guard.sparkno']),'foreign guard resource')
        cue=tuple(map(int,sound.groups()))
        number=int(payload['guard.sparkno'][1:])
        spark,=[a for a in ir['actions'] if a['action']==number]
        sprites=Counter((s.group,s.image) for s in read_sff(src.sprite_source[1]))
        for n in (number,120,130,140,150):
            a,=[row for row in ir['actions'] if row['action']==n]
            require(all(sprites[f['group'],f['image']]==1 for f in a['frames']),'missing source image')
        duration=[f['time'] for f in spark['frames']]
        require(spark['loop_start'] is None and min(duration)>0,'unproved guard spark lifetime')
        pause,shake=map(int,payload['pausetime'].split(','))
        slide=int(payload['ground.slidetime'])
        roots.append(dict(owner=identity(path,prov,{cue}),program=digest,commandLine=cmd['line'],
            front=int(size['ground.front']),back=int(size['ground.back']),height=int(size['height']),
            attackDistance=int(size['attack.dist']),guard=guard,guardHit=hit,air=tracks,
            movement=dict(receiverFile=cns,receiverLine=motion['line'],receiverSha256=ir['sourceFiles'][cns],
                          standFriction=float(values['stand.friction']),crouchFriction=float(values['crouch.friction'])),
            attack=dict(state=normal['state'],controllerIndex=normal['controllers'].index(site),
                        attackerLine=site['line'],attackerFile=site['file'],attackerSha256=site['sha256'],
                        attackerPause=pause,shakeTime=shake,hitTime=slide,slideTime=slide,ctrlTime=slide,
                        guardVelocity=float(payload['ground.velocity'].split(',')[0])),
            spark=dict(animation=number,durations=duration,offset=list(map(int,payload['sparkxy'].split(',')))),
            sound=cue))
    for i,root in enumerate(roots):
        root['incoming']={**root.pop('movement'),**roots[1-i]['attack']}
    return encode(dict(scope='public-cast-then-roots-v1',engine=ENGINE,roots=roots,
                       dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('archives','engine','subject','peer','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),
            'private output only')
    result=compile_session(a.archives,a.engine,[a.subject,a.peer])
    with a.out.open('xb') as stream:
        stream.write(result)
    print('session',sha256(result).hexdigest())
