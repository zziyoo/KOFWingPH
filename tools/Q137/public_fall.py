"""Link a proved attacking helper to a living receiver's selected public fall bodies."""
from collections import Counter
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q105'))
from landing import (ENGINE, FILE, PEER, _bodies, _constants, _expr, _literal, _track,
                     archive_inputs, bits, build_ir, compile_library, encode, identity, read_sff, require)

CAST='0890fd83947370d9c24d091dabda8d96206b33b97c7a61611ac6c37084f82672'


def airborne(common,library,constants):
    # Lower the selected ZSS in declaration order. Both optional AIRs are
    # absent and the one-way HitDef explicitly disables recovery.
    lines=common.text.splitlines()
    states=[]
    def text(start,end=None):
        return ' '.join(s.partition('#')[0].strip() for s in lines[start-1:end or start])
    def body(n):
        first=library['declarations'][str(n)]
        require(n in library['selected'] and re.fullmatch(
            rf'\[StateDef {n}; type: A; movetype: H; physics: N;( ctrl: 0;)?\]',text(first)),
            'shadowed airborne state')
        states.append(dict(state=n,line=first,owner=library['sha256'],
                           header=dict(type='A',movetype='H',physics='N'),controllers=[]))
    def guard(first,last=None):
        m=re.fullmatch(r'(persistent\(0\) )?if (.+) \{',text(first,last))
        require(m, 'unlinked public guard')
        return m[2].replace('const(movement.air.gethit.groundlevel)',_literal(constants['ground'])).replace(
            'const240p(1)','1').replace('const240p(-2)','-2')
    def emit(line,test,once=False):
        m=re.fullmatch(r'(changeState|changeAnim|hitVelSet|velAdd)\{(.+)\}',text(line))
        require(m,'unlinked public effect')
        effect={k:_expr(v) for k,v in (pair.split(': ') for pair in m[2].split('; '))}
        states[-1]['controllers'].append(dict(line=line,kind=m[1].lower(),all=[],
            groups=[[_expr(test)]],persistent=int(not once),ignoreHitPause=False,effect=effect))
    def fall(first,last,check):
        require(guard(check)=='hitFall','unproved fall transfer')
        emit(check+1,'('+guard(first,last)+') && hitFall')
        emit(check+3,'('+guard(first,last)+') && !hitFall')

    body(5030)
    emit(566,guard(565))
    emit(569,guard(568))
    emit(571,'!('+guard(568)+')')
    fall(573,573,574)
    emit(581,guard(580))
    body(5035)
    emit(589,guard(588))
    emit(592,guard(591))
    fall(594,596,597)
    body(5050)
    emit(631,guard(629,630))
    emit(635,guard(633,634),once=True)
    emit(638,guard(637))
    require(guard(640)=='alive && canRecover && command = "recovery"' and
            text(643)=='changeState{value: 5200}' and text(646)=='changeState{value: 5210}',
            'unverified air recovery successors')
    # A 5050 animation cannot take the variant (5051..59, 5061..69) branch.
    test=guard(649)
    variant='cond(anim = [5051, 5059] || anim = [5061, 5069], 0, '+_literal(constants['ground'])+')'
    require(variant in test,'unverified landing threshold')
    emit(650,test.replace(variant,_literal(constants['ground'])))
    return states


def compile_fall(archives,engine,cast):
    for name,pin in ENGINE.items():
        require(sha256((engine/name).read_bytes()).hexdigest()==pin,'unverified engine '+name)
    raw=cast.read_bytes()
    require(sha256(raw).hexdigest()==CAST,'unknown contact owner')
    parent=json.loads(raw)
    child,=[s for s in parent['states'] if s['state']==2020]
    attack,=[c for c in child['controllers'] if c['kind']=='hitdef']
    hit=attack['effect']
    require(parent['receiver']==PEER and hit['fall']=='1' and hit['fall.recover']=='0' and
            not any(k=='yaccel' or (k.startswith(('fall.','down.','ground.fall')) and k!='fall.recover')
                    for k in hit),'unverified acceleration, bounce or recovery')
    peer,=[p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PEER]
    src,air,missing,prov=archive_inputs(peer,ikemen_root=engine)
    require(not missing and src.sprite_source and src.native_common.collision_system_source==ENGINE['src/system.go'],
            'incomplete receiver')
    ir=build_ir(src,air)
    library=compile_library(src,air,ir,standing_only=True)
    require(5000 in library['selected'] and not any(a['action'] in (5035,5060) for a in ir['actions']),
            'unproved shaking or alternate AIR')
    cns=ir['sourceInfo']['characterCnsMember']
    data,=[dict(s['entries']) for s in ir['otherSections'] if s['file']==cns and s['title']=='data']
    size,=[dict(s['entries']) for s in ir['otherSections'] if s['file']==cns and s['title']=='size']
    require(not any(k.endswith('sizebox') for k in size),'unresolved collision width')
    defaults=_constants(ir,engine)
    constants={k:defaults[k] for k in ('bounceOffset','bounceAccel','bounceGround','threshold','fallY','ground')}
    field=(engine/'src/char.go').read_text().splitlines()[801]
    m=re.fullmatch(r'yaccel:\s+([.0-9]+) / originLs,',field.strip())
    require(m,'unverified HitDef default')
    constants.update(front=int(size['ground.front']),airFront=int(size['air.front']),
        lieDownTime=int(data['liedown.time']),volume=int(data['volume']),
        fallDefenceUp=int(data['fall.defence_up']),inheritFallX=True,yAccel=bits(m[1],{},'yaccel'))
    sprites=Counter((s.group,s.image) for s in read_sff(src.sprite_source[1]))
    tracks=[_track(ir,sprites,n) for n in (5030,5050,5100,5160,5170,5110,5120)]
    require(tracks[0]['durations']==parent['shake']['durations'],'receiver AIR drift')
    velocity=[bits(v.strip(),{},'ground.velocity') for v in hit['ground.velocity'].split(',')]
    release=dict(archive=parent['owner']['archiveSha256'],site=attack['line'],velocity=velocity,
                 hitTime=int(hit['air.hittime']),canRecover=False)
    states=airborne(src.native_common,library,constants)+_bodies(src.native_common,library,constants)
    return encode(dict(scope='public-live-helper-fall-v1',engine=ENGINE,common=FILE,cast=CAST,
        resources=identity(peer,prov,set()),cnsSha256=ir['sourceFiles'][cns],release=release,
        constants=constants,program=dict(bodies=states),animations=tracks,dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','cast','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(d.resolve()) for d in (ROOT,a.engine,a.archives)),
            'private output only')
    wire=compile_fall(a.archives,a.engine,a.cast)
    with a.out.open('xb') as stream:
        stream.write(wire)
    print('public fall',sha256(wire).hexdigest())
