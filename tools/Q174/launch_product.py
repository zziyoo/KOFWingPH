"""Lower the two authenticated owners' directional normal and living public receiver."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q138'))
from session_product import PINS,ENGINE,archive_inputs,build_ir,compile_library,identity,encode,require,read_sff
from public_fall import airborne,_bodies,_expr,bits
from knockout import movement_defaults, _program
from owned_ko import select,collision_boxes


def tracks(ir,src,ids):
    sprites=Counter((s.group,s.image) for s in read_sff(src.sprite_source[1]))
    result=[]
    for number in ids:
        a,=[r for r in ir['actions'] if r['action']==number]
        frames=a['frames']
        times=[f['time'] for f in frames]
        missing=[(i,f['group'],f['image']) for i,f in enumerate(frames) if not sprites[f['group'],f['image']]]
        require((not missing or number==7005 and missing==[(10,7005,10)]) and times and all(0<t<=600 for t in times[:-1]) and (times[-1]>0 or times[-1]==-1) and
                a['loop_start'] is None and all(not f['flip'] and sprites[f['group'],f['image']]<=1
                for f in frames),'unverified AIR clock or image')
        result.append(dict(action=number,durations=times,missing=missing,attack=collision_boxes(a,1,normalize_edges=True),
                           hurt=collision_boxes(a,2,normalize_edges=True)))
    return result


def section(ir,name):
    entries,=[r['entries'] for r in ir['otherSections'] if r['file']==ir['sourceInfo']['characterCnsMember']
              and r['title']==name]
    require(len(entries)==len(dict(entries)),'overridden constant')
    return dict(entries)


def compile_launch(archives,engine):
    for path,pin in ENGINE.items():
        require(sha256((engine/path).read_bytes()).hexdigest()==pin,'unverified source VM')
    packages={sha256(p.read_bytes()).hexdigest():p for p in archives.glob('*.zip')}

    def owner(index):
        path=packages[PINS[index][0]]
        src,air,missing,prov=archive_inputs(path,ikemen_root=engine,act_request='1')
        require(not missing and src.sprite_source,'incomplete sources')
        ir=build_ir(src,air)
        size=section(ir,'size')
        require(not ir['sourceInfo'].get('coordinateScopeError') and not ir['sourceInfo'].get('ikemenversion')
                and size['xscale']==size['yscale']=='1' and size['draw.offset'].replace(' ','')=='0,0'
                and not any('sizebox' in k for k in size),'unlinked size')
        return path,src,prov,ir,air

    path,src,prov,ir,air=owner(1)
    states=[]
    sounds=set()
    hits=[]
    def sound(text):
        m=re.fullmatch(r'[sS](\d+),\s*(\d+)',text)
        require(m,'unlinked sound')
        pair=tuple(map(int,m.groups()))
        sounds.add(pair)
        return pair
    for n in (202,203,204):
        s=select(ir,prov,n)
        header=dict(s['entries'])
        require(header['movetype']=='A' and int(header['anim'])==n and header['type'] in ('A','S')
                and header['physics']==('N' if header['type']=='A' else 'S')
                and header.get('ctrl','0')=='0' and header.get('hitdefpersist','0')=='0',
                'unproved attack header')
        controls=[]
        for c in s['controllers']:
            fields=dict(c['entries'])
            kind=fields.pop('type').lower()
            trigger=_expr(fields.pop('trigger1'))
            require(kind==c['type'] and not any(k.startswith('trigger') for k in fields)
                    and 'persistent' not in fields and 'ignorehitpause' not in fields,'trigger drift')
            if kind=='hitdef':
                require(fields['attr'].replace(' ','')=='S,NA' and 'getpower' not in fields and
                        'givepower' not in fields and 'priority' not in fields and
                        fields['ground.type'].lower() in ('high','low') and 'hitflag' not in fields,
                        'unsupported HitDef')
                hits.append((c['line'],fields))
                effect=dict(damage=_expr(fields['damage']),sound=sound(fields['hitsound']),
                            spark=int(fields['sparkno'][1:]),offset=list(map(int,fields['sparkxy'].split(','))),
                            pause=list(map(int,fields['pausetime'].split(','))),hit=int(fields['ground.hittime'])+1,
                            slide=int(fields['ground.slidetime']),velocity=list(map(float,fields['ground.velocity'].split(','))),
                            ground=1 if fields['ground.type'].lower()=='high' else 2,authored=fields)
            elif kind=='playsnd':
                effect=dict(sound=sound(fields['value']),channel=int(fields.get('channel','-1')),
                            volume=int(fields.get('volume','0')))
            elif kind=='width':
                effect=dict(width=list(map(int,fields['value'].split(','))))
            elif kind=='varset':
                key,=fields
                effect=dict(slot=int(re.fullmatch(r'var\((\d+)\)',key)[1]),value=_expr(fields[key]))
            else:
                require(kind in ('changestate','posset','veladd'),'unlinked positive controller')
                effect={k:_expr(v) for k,v in fields.items()}
            controls.append(dict(line=c['line'],kind=kind,trigger=trigger,effect=effect))
        states.append(dict(state=n,line=s['line'],source=ir['sourceFiles'][s['file']],header=header,
                           velocity=list(map(float,header['velset'].split(','))),controllers=controls))
    (_,first),(site,last)=hits
    require(first.get('fall','0')=='0' and first['animtype'].lower()=='light' and last['fall']=='1'
            and last['fall.recover']=='0' and not any(k.startswith('fall.') and k!='fall.recover' for k in last)
            and 'air.hittime' not in last,'unknown launch branch')
    const=(engine/'data/common.const').read_bytes()
    require(sha256(const).hexdigest()=='bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081',
            'power defaults')
    power=[float(re.search(r'(?im)^default\.'+k+r'\.lifetopowermul\s*=\s*([\d.]+)',const.decode())[1])
           for k in ('attack','gethit')]
    priority,=re.findall(r'(?m)^\s*priority:\s+(\d+),\s+prioritytype:\s+TT_Hit,$',(engine/'src/char.go').read_text())
    attacker=dict(priority=int(priority),owner=identity(path,prov,sounds),attack=int(section(ir,'data')['attack']),power=power,
                  airFront=int(section(ir,'size')['air.front']),states=states,animations=tracks(ir,src,(202,203,204,7005)))
    path,src,prov,ir,air=owner(0)
    data=section(ir,'data')
    size=section(ir,'size')
    library=compile_library(src,air,ir,standing_only=True)
    require(set((5000,5001,5030,5035,5050,5100,5101,5110,5120))<=set(library['selected'])
            and not any(a['action']==5060 for a in ir['actions'])
            and not any(k.startswith(('air.gethit.', 'down.')) for k in section(ir,'movement')),
            'shadowed receiver or unsupported bounce')
    defaults=movement_defaults(engine)
    constants={k:defaults[k] for k in ('bounceOffset','bounceAccel','bounceGround','threshold','fallY','ground')}
    constants.update(front=int(size['ground.front']),airFront=int(size['air.front']),lieDownTime=int(data['liedown.time']),
                     volume=int(data['volume']),fallDefenceUp=int(data['fall.defence_up']),inheritFallX=True,
                     yAccel=bits(last['yaccel'],{},'yaccel'))
    release=dict(archive=attacker['owner']['archiveSha256'],site=site,canRecover=False,
                 velocity=[bits(v.strip(),{},'velocity') for v in last['ground.velocity'].split(',')],
                 hitTime=int(last['ground.hittime']))
    bodies=airborne(src.native_common,library,constants)+_bodies(src.native_common,library,constants,living_only=True)
    victim=dict(resources=identity(path,prov,set()),defence=int(data['defence']),constants=constants,release=release,
                program=dict(bodies=bodies,shake=_program(src.native_common,library,living_only=True)["feedback"][0]),animations=tracks(ir,src,(0,5000,5005,5030,5035,5050,5100,5160,5170,5110,5120)))
    return encode(dict(scope='horizontal-two-hit-launch-v1',attacker=attacker,receiver=victim,
                       engine=ENGINE,dependencyClosed=False,finalLinked=False))


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for name in ('engine','archives','out'):
        parser.add_argument('--'+name,type=Path,required=True)
    a=parser.parse_args()
    require(not any(a.out.resolve().is_relative_to(p.resolve()) for p in (ROOT,a.archives,a.engine)),
            'private output only')
    wire=compile_launch(a.archives,a.engine)
    with a.out.open('xb') as f:
        f.write(wire)
    print('product',sha256(wire).hexdigest())
