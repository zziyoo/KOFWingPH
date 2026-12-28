"""Compile a buffered direction command and the complete ordered multi-HitDef body."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q92'))
from normals import (PINS, PACKS, PEER, archive_inputs, build_ir, encode, expr, identity,
                     require, select, collision_boxes, read_sff, _track, _pair)
from commands import compile_entry

ENGINE = {**PINS, 'src/input.go': '8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37'}


def compile_motion(ir):
    cmd = ir['sourceInfo']['commandMember']
    require(ir['sourceInfo']['mugenversion']=='06,14,2003b' and
            not any(r['title'] in ('remap','defaults') and r['file']==cmd for r in ir['otherSections']),
            'unverified command timing')
    command, = [c for c in ir['commands'] if dict(c['entries'])['name']=='"hado_a"']
    fields = dict(command['entries'])
    steps = [t.strip() for t in fields['command'].split(',')]
    require(command['file']==cmd and len(command['entries'])==3 and steps==['~D','DF','F','a']
            and fields['time']=='20', 'unsupported command step or timeout')
    minus, = [s for s in ir['states'] if s['number']==-1]
    entry, = [c for c in minus['controllers'] if c['type']=='changestate' and
              dict(c['entries']).get('value')=='1010' and ('triggerall','command = "hado_a"') in map(tuple,c['entries'])]
    end=next(c['line'] for c in minus['controllers'] if c['line']>entry['line'])
    require(entry['file']==cmd and not any(x['file']==cmd and entry['line']<=x['line']<end
            for x in ir['parseIssues']), 'unverified special site')
    return dict(owner=ir['sourceFiles'][cmd],line=command['line'],name=fields['name'].strip('"'),
                steps=steps,time=int(fields['time']),entry=compile_entry(entry))


def controller(c, sounds, sparks):
    row, guards, group = {}, [], []
    kind = c['type']
    for k,v in c['entries']:
        if k=='triggerall':
            require(not group, 'late triggerall')
            guards.append(expr(v))
        elif k=='trigger1':
            group.append(expr(v))
        else:
            require(k not in row, 'duplicate effect parameter')
            row[k]=v
    require(group and row.pop('type').lower()==kind, 'missing trigger or controller')
    if kind=='hitdef':
        require(row['attr'].replace(' ','').lower()=='s,sa' and row['guardflag'].upper() in ('MA','HA')
                and row.get('p2facing','1')=='1' and row.get('numhits','1') in ('0','1'), 'hit class')
        for key in ('hitsound','guardsound','sparkxy','pausetime','guard.pausetime','damage'):
            if key in row:
                row[key]=_pair(row[key], sound=key.endswith('sound'))
                if key.endswith('sound'):
                    sounds.add(tuple(row[key]))
        for key in ('sparkno','guard.sparkno'):
            require(re.fullmatch('[Ss][0-9]+',row[key]), 'nonlocal spark')
            row[key]=int(row[key][1:])
            sparks.add(row[key])
        for key in ('p1stateno','p2stateno','guard.velocity','ground.slidetime','ground.hittime'):
            if key in row:
                row[key]=int(row[key])
    elif kind=='playsnd':
        row['value']=_pair(row['value'],sound=True)
        sounds.add(tuple(row['value']))
    elif kind=='explod':
        sparks.add(int(row['anim']))
    else:
        require(kind in ('changestate','nothitby'), 'unbound body')
    return dict(line=c['line'],kind=kind,all=guards,group=group,effect=row)


def compile_special(archives,engine):
    for name, digest in ENGINE.items():
        require(sha256((engine/name).read_bytes()).hexdigest()==digest, 'unverified engine '+name)

    def load(digest):
        path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==digest]
        src, air, gaps, prov = archive_inputs(path, ikemen_root=engine if digest==PEER else None)
        require(not gaps and prov['zipSha256']==digest, 'missing source')
        return path, prov, build_ir(src,air), Counter((s.group,s.image) for s in read_sff(src.sprite_source[1]))

    path, prov, ir, sprites = load(PEER)
    command = compile_motion(ir)
    state = select(ir, prov, command['entry']['target'])
    header = dict(state['entries'])
    require(len(header)==len(state['entries']) and header['type']==header['physics']=='S' and
            header['movetype']=='A' and header['ctrl']=='0' and header['velset']=='0,0', 'special header')
    sounds,sparks=set(),set()
    rows=[controller(c,sounds,sparks) for c in state['controllers']]
    require([c['kind'] for c in rows]==['nothitby','playsnd','playsnd']+['hitdef']*6+['explod','changestate'],
            'unsupported special body order')
    body = _track(ir,sprites,int(header['anim']))
    effects=[_track(ir,sprites,n,spark=True) for n in sorted(sparks)]
    size, = [dict(s['entries']) for s in ir['otherSections']
             if s['file']==prov['dependencies']['cns'] and s['title']=='size']
    _,_,other,images=load(PACKS['CloneZero2000'])
    targets=[]
    for n in (0,120,121,130,131,150,151,5011,5016):
        a, = [r for r in other['actions'] if r['action']==n]
        require(all(images[(f['group'],f['image'])]==1 and not f['flip'] and f['x']==f['y']==0
                    for f in a['frames']), 'unverified victim AIR')
        targets.append(dict(action=n,durations=[f['time'] for f in a['frames']],
                            attack=collision_boxes(a,1,normalize_edges=True),hurt=collision_boxes(a,2,normalize_edges=True)))
    constants=(engine/'data/common.const').read_text(encoding='utf-8-sig')
    def read(key):
        value,=re.findall(r'(?im)^\s*'+re.escape(key)+r'\s*=\s*(-?[\d.]+)\s*;',constants)
        return float(value)
    require(read('Input.PauseOnHitPause')==1, 'unverified hitpause buffering')
    return dict(scope='buffered-special-v1',engine=ENGINE,resources=identity(path,prov,sounds),
                target=PACKS['CloneZero2000'],command=command,owner=ir['sourceFiles'][state['file']],
                header=header,line=state['line'],controllers=rows,air=body,targets=targets,effects=effects,
                attackDistance=int(size['attack.dist']),attack=read('Default.Attack.LifeToPowerMul'),
                receive=read('Default.GetHit.LifeToPowerMul'),dependencyClosed=False,finalLinked=False)


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('engine','archives','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    args=parser.parse_args()
    require(not args.out.resolve().is_relative_to(ROOT), 'private output required')
    wire=encode(compile_special(args.archives,args.engine))
    args.out.parent.mkdir(parents=True,exist_ok=True)
    with args.out.open('xb') as stream:
        stream.write(wire)
    print('special',sha256(wire).hexdigest())
