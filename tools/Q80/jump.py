"""Compile an optional source-owned neutral jump selected from a private DEF."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q69'))
from mixed_opening import PACKS, archive_inputs, build_ir, encode, identity, require
from owned_battle import select_positive
from owned_motion import compile_owned, q65_bytes
from mugen_importer.expressions import parse_expression
from mugen_importer.sff import read_sff
from mugen_importer.source_float import bits
from mugen_importer.state200 import collision_boxes
from victory import ENGINE


def expr(text):
    return parse_expression(text).document()


def _effect(kind, fields, sounds):
    if kind=='playsnd':
        m = re.fullmatch(r'[sS](\d+),\s*(\d+)', fields.pop('value'))
        require(m and not fields, 'unproved jump sound')
        sounds.add((int(m[1]),int(m[2])))
        return dict(group=int(m[1]), sample=int(m[2]), channel=-1)
    if kind=='varset':
        (key,value), = fields.items()
        m = re.fullmatch(r'(sysvar|var)\((\d+)\)',key)
        require(m and key in ('sysvar(1)','var(3)','var(4)'), 'unproved jump register')
        return dict(bank=m[1], slot=int(m[2]), expression=expr(value))
    if kind=='afterimage':
        # The directional long jump requires a nonzero horizontal command.
        # Preserve the original parameters but do not link its presentation.
        require(set(fields)=={'time','length','palinvertall','palcontrast','palbright','palpostbright',
                              'paladd','palmul','framegap'}, 'unproved jump trail')
        return {k:[int(x) for x in v.split(',')] if ',' in v else int(v) for k,v in fields.items()}
    valid = {'turn':[set()], 'changeanim':[{'value'}], 'ctrlset':[{'value'}],
             'changestate':[{'value'},{'value','ctrl'}], 'velset':[{'x'},{'y'}], 'posset':[{'y'}]}
    require(kind in valid and set(fields) in valid[kind], 'unlinked jump effect')
    return {k:expr(v) for k,v in fields.items()}


def _site(row, sounds):
    fields, guards, groups = {}, [], {}
    for key,value in row['entries']:
        if key=='triggerall':
            require(not groups, 'late jump predicate')
            guards.append(expr(value))
        elif re.fullmatch(r'trigger[1-9]\d*',key):
            groups.setdefault(int(key[7:]),[]).append(expr(value))
        else:
            require(key not in fields, 'duplicate jump field')
            fields[key]=value
    kind = row['type']
    ignore = fields.pop('ignorehitpause','0')
    require(fields.pop('type').lower()==kind and groups and list(groups)==list(range(1,len(groups)+1))
            and ignore in ('0','1'), 'unproved jump trigger groups')
    return dict(line=row['line'],kind=kind,all=guards,groups=list(groups.values()),
                ignoreHitPause=ignore=='1',persistent=1,effect=_effect(kind,fields,sounds))


def _track(ir, sprites, action):
    row, = [r for r in ir['actions'] if r['action']==action]
    frames = row['frames']
    durations = [f['time'] for f in frames]
    require(row['loop_start'] is None and durations and all(0<t<=600 for t in durations[:-1])
            and (durations[-1]==-1 if action in (41,44) else 0<durations[-1]<=600)
            and all(f['x']==f['y']==0 and (not f['flip'] or action==45 and f['flip']=='H')
                    and sprites[f['group'],f['image']]==1 for f in frames), 'unsupported jump AIR')
    hurt = collision_boxes(row,2,normalize_edges=True)
    require(len(hurt)==len(frames) and all(hurt) and not any(collision_boxes(row,1,normalize_edges=True)),
            'missing or attacking jump collision')
    return dict(action=action,durations=durations,hurt=hurt,
                frames=[dict(group=f['group'],image=f['image'],flip=f['flip']) for f in frames])


def _commands(ir):
    tokens = {'up':'U','holdup':'/$U','holdfwd':'/$F','holdback':'/$B','longjump':'D, $U'}
    member = ir['sourceInfo']['commandMember']
    keys = {}
    for c in ir['commands']:
        fields = dict(c['entries'])
        key = fields['name'].strip('"')
        if key not in tokens:
            if re.fullmatch(r'[/~$ U,0-9]+',fields['command']):
                parts = fields['command'].split(',')
                require(len(parts)>=18 and set(parts)=={'U'} and fields['time']=='0', 'unlinked up command')
            continue
        require(key not in keys and c['file']==member and len(c['entries'])==3
                and fields['command']==tokens[key] and fields['time']==('18' if key=='longjump' else '1'),
                'unproved jump command')
        keys[key]=dict(line=c['line'],token=fields['command'],time=int(fields['time']))
    require(tokens.keys()==keys.keys(),'missing jump command')
    return dict(owner=ir['sourceFiles'][member],keys=keys)


def _constants(ir):
    info = ir['sourceInfo']
    def section(name):
        row, = [r for r in ir['otherSections'] if r['file']==info['characterCnsMember'] and r['title']==name]
        require(len(dict(row['entries']))==len(row['entries']), 'duplicate jump constants')
        return row,dict(row['entries'])
    _,size = section('size')
    movement,m = section('movement')
    velocity,v = section('velocity')
    require(not info.get('coordinateScopeError') and not info.get('ikemenversion') and
            info.get('localcoord','320').replace(' ','') in ('320','320,240') and
            size['xscale']==size['yscale']=='1' and size['draw.offset'].replace(' ','')=='0,0'
            and m['airjump.num']=='0', 'unproved jump coordinates or second jump')
    constants = {}
    for key,origin,index in (('jump.y','jump.neu',1),('jump.fwd.x','jump.fwd',0),
                             ('jump.back.x','jump.back',0),('runjump.fwd.x','runjump.fwd',0),
                             ('runjump.back.x','runjump.back',0)):
        values = v[origin].split(',')
        require(len(values)==(2 if origin=='jump.neu' or origin.startswith('runjump') else 1),
                'invalid jump velocity')
        constants['velocity.'+key]=bits(values[index].strip(),velocity,origin)
    for key in ('yaccel','stand.friction'):
        constants['movement.'+key]=bits(m[key],movement,key)
    return constants


def compile_jump(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for name,digest in ENGINE.items():
        member=engine/name
        require(member.resolve().is_relative_to(engine) and sha256(member.read_bytes()).hexdigest()==digest,
                'unverified jump engine')
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PACKS['CloneZero2000']]
    source,air,missing,prov = archive_inputs(path)
    require(not missing and source.sprite_source and prov['zipSha256']==PACKS['CloneZero2000'],
            'unresolved jump resources')
    ir = build_ir(source,air)
    motion = compile_owned(source,air,prov,engine)
    digest = sha256(q65_bytes('CloneZero2000',motion)).hexdigest()
    sounds, states = set(), []
    headers = {40:dict(type='S',physics='S',anim='40',ctrl='0',velset='0,0',sprpriority='1'),
               50:dict(type='A',physics='A'),52:dict(type='S',physics='S',ctrl='0',anim='47')}
    for n,expected in headers.items():
        row,shadowed = select_positive(ir,prov['dependencies'],n)
        require(row['file']==prov['dependencies']['stcommon'] and not shadowed and
                dict(row['entries'])==expected and len(row['entries'])==len(expected)
                and all(c['file']==row['file'] for c in row['controllers']), 'unproved jump owner')
        sites = [_site(c,sounds) for c in row['controllers']]
        lines = [row['line']]+[c['line'] for c in sites]
        require(lines==sorted(set(lines)) and len(sites)=={40:12,50:7,52:5}[n],'unverified jump order')
        states.append(dict(state=n,line=row['line'],owner=ir['sourceFiles'][row['file']],
                           header=dict(row['entries']),controllers=sites))
    sprites = Counter((s.group,s.image) for s in read_sff(source.sprite_source[1]))
    tracks = [_track(ir,sprites,n) for n in (40,41,44,45,47)]
    resources = identity(path,prov,sounds)
    require(resources['spriteSha256']==sha256(source.sprite_source[1]).hexdigest(), 'unbound jump sprites')
    zero,shadowed = select_positive(ir,prov['dependencies'],0)
    require(not shadowed and zero['file']==prov['dependencies']['stcommon'],'unverified standing return')
    return dict(scope='owned-human-neutral-jump-v1',engine=ENGINE,resources=resources,
                commands=_commands(ir),constants=_constants(ir),states=states,animations=tracks,
                cnsSha256=ir['sourceFiles'][ir['sourceInfo']['characterCnsMember']],
                returnBody=dict(state=0,line=zero['line'],owner=ir['sourceFiles'][zero['file']],motionSha256=digest),
                dependencyClosed=False,finalLinked=False)


def generate(archives,engine,out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(),'fresh private output required')
    wire = encode(compile_jump(archives,engine))
    out.parent.mkdir(exist_ok=True,parents=True)
    with out.open('xb') as f:
        f.write(wire)
    print('jump',sha256(wire).hexdigest())


if __name__=='__main__':
    parser=ArgumentParser()
    for arg in ('archives','engine','out'):
        parser.add_argument('--'+arg,type=Path,required=True)
    args=parser.parse_args()
    generate(args.archives,args.engine,args.out)
