"""Compile the optional, private, non-attacking ground roll and both turn AIRs."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q69'))
from mixed_opening import PEER, PACKS, PINS, archive_inputs, build_ir, encode, identity, require, select
from mugen_importer.expressions import parse_expression
from mugen_importer.sff import read_sff
from mugen_importer.source_float import bits
from mugen_importer.state200 import collision_boxes

ENGINE = {**PINS,
          'src/compiler_functions.go': '9a970c936abab09906305d6b81017111b52c4b05abca2dc99b7c201bf3604a96',
          'src/sound.go': '8648f1a497f1e2795b83f740de58e204b77152fbe386629247b17178a3b75925'}


def _track(ir, sprites, number):
    row, = [a for a in ir['actions'] if a['action'] == number]
    frames = row['frames']
    require(row['loop_start'] is None and frames and
            all(0 < f['time'] <= 600 and f['x'] == f['y'] == 0 and
                (not f['flip'] or number == 5 and f['flip'] == 'H') and
                sprites[f['group'],f['image']] == 1 for f in frames),
            'unsupported roll or turn AIR clock, sprite or transform')
    require(not any(collision_boxes(row, 1, normalize_edges=True)), 'unexpected attacking AIR')
    hurt = collision_boxes(row, 2, normalize_edges=True)
    require(len(hurt) == len(frames) and all(hurt), 'missing receiver collision')
    # Clsn2 are the source-local boxes. The selected route has no simultaneous attack.
    return dict(action=number, durations=[f['time'] for f in frames],
                frames=[dict(group=f['group'], image=f['image'], flip=f['flip']) for f in frames],
                hurt=hurt)


def _commands(ir):
    member = ir['sourceInfo']['commandMember']
    tokens = {'a+x':'a+x', 'recovery':'x+a', 'a':'a', 'x':'x', 'z':'z',
              'hold_a':'/$a', 'hold_x':'/$x', 'hold_z':'/$z', 'holdback':'/$B'}
    keys = {}
    for row in ir['commands']:
        fields = dict(row['entries'])
        name = fields['name'].strip('"')
        # Recovery is an OR of multiple same-name commands. Alternatives
        # requiring y or b cannot match the authorized single chord.
        if name=='recovery' and fields['command'] in ('x+y','a+b','y+b'):
            continue
        if name not in tokens:
            require(not re.fullmatch(r'[axz+ /$~>0-9,]+', fields['command']),
                    'unproved simultaneous button command')
            continue
        require(name not in keys and row['file']==member and len(row['entries'])==3 and
                fields==dict(name='"'+name+'"', command=tokens[name], time='1'),
                'unproved peer roll input')
        keys[name] = dict(line=row['line'], token=fields['command'], time=int(fields['time']))
    require(keys.keys()==tokens.keys(), 'missing roll input')
    minus, = [s for s in ir['states'] if s['number']==-1]
    entry, = [c for c in minus['controllers'] if c['type']=='changestate' and dict(c['entries']).get('value')=='850']
    require(minus['file']==entry['file']==member and
            [k for k,v in entry['entries']]==['type','value','triggerall','triggerall','triggerall','trigger1'],
            'unverified roll entry site')
    predicates = [parse_expression(v).document() for k,v in entry['entries'] if k.startswith('trigger')]
    return dict(owner=ir['sourceFiles'][member], keys=keys, line=entry['line'],
                target=int(dict(entry['entries'])['value']), all=predicates[:-1], group=predicates[-1:])


def _controller(c, sounds):
    fields = dict(c['entries'])
    kind = c['type']
    require(len(fields)==len(c['entries']) and fields.pop('type').lower()==kind and 'trigger1' in fields,
            'unproved roll controller')
    guard = parse_expression(fields.pop('trigger1')).document()
    if kind=='playsnd':
        match = re.fullmatch(r'[sS](\d+),\s*(\d+)', fields.pop('value'))
        require(match and not fields, 'unproved roll sound')
        effect = dict(group=int(match[1]), sample=int(match[2]), channel=-1)
        sounds.add((effect['group'],effect['sample']))
    elif kind=='nothitby':
        # Old value syntax selects slot 0. Its omitted time is one tick.
        # compiler_functions.go:73-78, bytecode.go:51-59 and hitBy.runSub.
        posture, *attrs = fields.pop('value').upper().split(',')
        kinds = ['NA','NT','NP','SA','ST','SP','HA','HT','HP']
        require(not fields and not posture and attrs and len(attrs)==len(set(attrs)) and
                set(attrs)<=set(kinds), 'unsupported roll immunity')
        effect = dict(time=1, slot=0, mask=sum(1 << (6+kinds.index(k)) for k in attrs))
    elif kind=='afterimage':
        require(fields.pop('trans').lower()=='none', 'unsupported roll blend')
        effect = dict(time=int(fields.pop('time')), length=int(fields.pop('length')),
                      framegap=int(fields.pop('framegap')), timegap=1, trans='none', alpha=[255,0])
        for key in ('palmul','palcontrast','palbright','paladd'):
            values = [int(v) for v in fields.pop(key).split(',')]
            require(len(values)==3, 'unsupported roll palette')
            effect[key] = values
        require(not fields and min(effect[k] for k in ('time','length','framegap'))>0,
                'unproved roll afterimage')
    elif kind=='playerpush':
        require(fields=={'value':'0'}, 'unproved roll push')
        effect = dict(value=int(fields['value']))
    elif kind in ('posadd','veladd'):
        require(set(fields)=={'x'}, 'unproved roll movement')
        effect = dict(x=bits(fields['x'],c,'x'))
    else:
        require(kind=='changestate' and fields=={'value':'0','ctrl':'1'}, 'unlinked roll effect')
        effect = dict(target=int(fields['value']), control=fields['ctrl']=='1')
    return dict(line=c['line'],kind=kind,guard=guard,effect=effect)


def _role(path, engine, peer):
    sources, air, missing, prov = archive_inputs(path, ikemen_root=engine if peer else None)
    require(not missing and sources.sprite_source, 'missing roll dependencies')
    ir = build_ir(sources,air)
    info = ir['sourceInfo']
    cns = info['characterCnsMember']
    def section(title):
        row, = [r for r in ir['otherSections'] if r['file']==cns and r['title']==title]
        require(len(row['entries'])==len(dict(row['entries'])), 'ambiguous constants')
        return row, dict(row['entries'])
    _, size = section('size')
    require(not info.get('coordinateScopeError') and not info.get('ikemenversion') and
            info.get('localcoord','320').replace(' ','') in ('320','320,240') and
            size['xscale']==size['yscale']=='1' and size['draw.offset'].replace(' ','')=='0,0',
            'unverified turn scale')
    sprites = Counter((s.group,s.image) for s in read_sff(sources.sprite_source[1]))
    result = dict(turn=_track(ir,sprites,5), front=int(size['ground.front']), back=int(size['ground.back']),
                  cnsSha256=ir['sourceFiles'][cns])
    sounds = set()
    if peer:
        result['entry'] = _commands(ir)
        number = result['entry']['target']
        state = select(ir,prov,number)
        header = dict(state['entries'])
        require(len(state['entries'])==len(header) and header==dict(type='S',movetype='I',physics='S',
                anim=str(number),velset='0',ctrl='0',sprpriority='-1'), 'unproved roll header')
        body = [_controller(c,sounds) for c in state['controllers']]
        lines = [c['line'] for c in body]
        require(lines==sorted(set(lines)) and lines[0]>state['line'] and
                all(c['file']==state['file'] for c in state['controllers']) and
                [c['kind'] for c in body]==['playsnd','nothitby','afterimage','playerpush','posadd','veladd','changestate'],
                'unproved roll order')
        movement, constants = section('movement')
        result['friction'] = bits(constants['stand.friction'],movement,'stand.friction')
        result['body'] = dict(state=number, line=state['line'], owner=ir['sourceFiles'][state['file']],
                              header=header, controllers=body, air=_track(ir,sprites,int(header['anim'])))
    result['identity'] = identity(path,prov,sounds)
    require(result['identity']['spriteSha256']==sha256(sources.sprite_source[1]).hexdigest(),
            'unbound roll sprite source')
    return result


def compile_roll(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for name,digest in ENGINE.items():
        path = engine/name
        require(path.resolve().is_relative_to(engine) and sha256(path.read_bytes()).hexdigest()==digest,
                'unproved roll engine source')
    own = PACKS['CloneZero2000']
    paths = {}
    for path in archives.glob('*.zip'):
        digest = sha256(path.read_bytes()).hexdigest()
        if digest in (own,PEER):
            require(digest not in paths, 'ambiguous turn package')
            paths[digest] = path
    require(len(paths)==2, 'missing turn participant')
    return dict(scope='optional-human-ground-roll-v1', engine=ENGINE, own=_role(paths[own],engine,False),
                peer=_role(paths[PEER],engine,True), dependencyClosed=False,finalLinked=False)


def generate(archives,engine,out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(), 'fresh private output required')
    data = encode(compile_roll(archives,engine))
    out.parent.mkdir(exist_ok=True,parents=True)
    with out.open('xb') as stream:
        stream.write(data)
    print('roll',sha256(data).hexdigest())


if __name__=='__main__':
    parser = ArgumentParser()
    for arg in ('archives','engine','out'):
        parser.add_argument('--'+arg,type=Path,required=True)
    args = parser.parse_args()
    generate(args.archives,args.engine,args.out)
