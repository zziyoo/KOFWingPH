"""Private owner-bound win poses and normal-mode helper resources."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q69'))
from mixed_opening import PACKS, PINS, archive_inputs, build_ir, encode, identity, require, select
from owned_display import compile_display
from owned_root import effect as root_effect
from mugen_importer.expressions import parse_expression
from mugen_importer.sff import read_sff

ENGINE = {**PINS,
          'src/system.go': 'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1',
          'src/compiler_functions.go': '9a970c936abab09906305d6b81017111b52c4b05abca2dc99b7c201bf3604a96',
          'src/sound.go': '8648f1a497f1e2795b83f740de58e204b77152fbe386629247b17178a3b75925'}


def _site(row, sounds):
    fields = dict(row['entries'])
    kind = row['type']
    require(len(fields)==len(row['entries']) and fields.pop('type').lower()==kind and 'trigger1' in fields,
            'unsupported victory predicate')
    guard = parse_expression(fields.pop('trigger1')).document()
    if kind=='varrandom':
        require(set(fields)=={'v','range'} and fields['v'].isdigit() and
                re.fullmatch(r'[0-9]+,\s*[0-9]+',fields['range']), 'unproved win draw')
        lo, hi = map(int,fields['range'].split(','))
        effect = dict(slot=int(fields['v']), low=lo, high=hi)
    elif kind=='changestate':
        require(set(fields)=={'value'}, 'unproved win selector')
        effect = dict(target=parse_expression(fields['value']).document())
    elif kind=='playsnd':
        cue = re.fullmatch(r'[sS](\d+),\s*(\d+)',fields.pop('value'))
        require(cue and not fields, 'unproved win sound')
        effect = dict(group=int(cue[1]), sample=int(cue[2]), channel=-1)
        sounds.add((effect['group'],effect['sample']))
    else:
        require(kind=='assertspecial' and fields==dict(flag='RoundNotOver',flag2='NoBarDisplay'),
                'unlinked victory effect')
        effect = dict(roundNotOver=True, hideBar=True)
    return dict(line=row['line'],kind=kind,guard=guard,effect=effect)


def _body(ir, prov, number, sounds):
    state = select(ir,prov,number)
    header = dict(state['entries'])
    expected = dict(type='S') if number==180 else dict(type='S',ctrl='0',anim=str(number-1),velset='0,0')
    require(len(header)==len(state['entries']) and header==expected and
            all(c['file']==state['file'] for c in state['controllers']), 'unproved victory state or owner')
    sites = [_site(c,sounds) for c in state['controllers']]
    kinds = ['varrandom','changestate'] if number==180 else ['playsnd']*(number-180)+['assertspecial']
    lines = [state['line']]+[c['line'] for c in sites]
    require([c['kind'] for c in sites]==kinds and lines==sorted(set(lines)), 'unproved victory order')
    return dict(state=number, line=state['line'], owner=ir['sourceFiles'][state['file']],
                header=header, controllers=sites)


def _air(ir, sprites, action):
    row, = [r for r in ir['actions'] if r['action']==action]
    frames = row['frames']
    times = [f['time'] for f in frames]
    loop = row['loop_start']
    require(not row['collisions'] and times and all(0<t<=3600 for t in times[:-1]) and
            (times[-1]==-1 and loop is None or 0<times[-1]<=3600 and
             (loop is None or 0<=loop<len(times))), 'unproved win AIR clock')
    require(all(not f['flip'] and (sprites[f['group'],f['image']]==1 or
                action==8500 and f['group']==-1) for f in frames), 'unlinked win sprite')
    return dict(action=action, durations=times, loop=loop,
                frames=[[f['group'],f['image'],f['x'],f['y']] for f in frames])


def _birth(ir, state):
    root, = [s for s in ir['states'] if s['number']==-2]
    c, = [c for c in root['controllers'] if c['type']=='helper' and dict(c['entries']).get('stateno')==str(state)]
    fields = dict(c['entries'])
    require(len(fields)==len(c['entries']) and fields.pop('type').lower()=='helper' and
            c['file']==root['file'], 'unverified display creation')
    guards = [parse_expression(fields.pop(k)).document() for k in ('triggerall','trigger1')]
    return dict(owner=ir['sourceFiles'][c['file']], line=c['line'], guard=guards,
                effect=root_effect('helper',fields,state))


def compile_victory(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for name, digest in ENGINE.items():
        member = engine/name
        require(member.resolve().is_relative_to(engine) and sha256(member.read_bytes()).hexdigest()==digest,
                'unverified victory engine source')
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==PACKS['CloneZero2000']]
    source, text, missing, prov = archive_inputs(path)
    require(not missing and source.sprite_source and prov['zipSha256']==PACKS['CloneZero2000'],
            'missing victory resources')
    ir = build_ir(source,text)
    sounds = set()
    bodies = [_body(ir,prov,n,sounds) for n in (180,181,182)]
    draw = bodies[0]['controllers'][0]['effect']
    require(draw==dict(slot=1,low=0,high=1), 'unverified victory routes')
    display = compile_display(ir)
    birth = _birth(ir,display['state'])
    # Below full power and outside transformation modes, two stationary
    # layers and two earned stock indicators per side are the reachable set.
    actions = {int(s['header']['anim']) for s in bodies[1:]} | {int(display['header']['anim'])}
    for c in display['controllers']:
        e = c['effect']
        if c['kind']=='explod' and e['id']%100 in (0,2,3,4):
            require(e['removeTime']==-1 and c['persistent']==1, 'unproved stock lifetime')
            actions.add(e['animation'])
    require(len(actions)==11, 'unproved victory and gauge inventory')
    sprites = Counter((s.group,s.image) for s in read_sff(source.sprite_source[1]))
    tracks = [_air(ir,sprites,n) for n in sorted(actions)]
    resources = identity(path,prov,sounds)
    require(resources['spriteSha256']==sha256(source.sprite_source[1]).hexdigest(), 'unproved victory sprite bank')
    return dict(scope='owned-ground-win-normal-meter-v1', engine=ENGINE, resources=resources,
                bodies=bodies, actions=tracks, birth=birth, display=display,
                dependencyClosed=False, finalLinked=False)


def generate(archives,engine,out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(),'fresh private output required')
    wire = encode(compile_victory(archives,engine))
    out.parent.mkdir(exist_ok=True,parents=True)
    with out.open('xb') as f:
        f.write(wire)
    print('victory',sha256(wire).hexdigest())


if __name__=='__main__':
    parser = ArgumentParser()
    for key in ('archives','engine','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    args = parser.parse_args()
    generate(args.archives,args.engine,args.out)
