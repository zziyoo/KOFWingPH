"""Compile the private neutral-input peer victory selector and its verified pose."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/Q80'))
from victory import ENGINE, _air
from mixed_opening import PEER, archive_inputs, build_ir, encode, identity, require, select
from mugen_importer.expressions import parse_expression
from mugen_importer.sff import read_sff
from mugen_importer.state200 import collision_boxes


def _commands(ir):
    member = ir['sourceInfo']['commandMember']
    keys = {}
    for row in ir['commands']:
        fields = dict(row['entries'])
        name = fields['name'].strip('"')
        if not re.fullmatch(r'hold_[abcxyz]', name):
            continue
        require(name not in keys and row['file'] == member and len(row['entries']) == 3 and
                fields == dict(name='"'+name+'"', command='/$'+name[-1], time='1'),
                'ambiguous victory command')
        keys[name] = dict(line=row['line'], token=fields['command'], time=int(fields['time']))
    require(len(keys) == 6, 'missing victory hold command')
    return dict(owner=ir['sourceFiles'][member], keys=keys)


def _controller(row, sounds, keys):
    fields = dict(row['entries'])
    kind = row['type']
    require(len(fields) == len(row['entries']) and fields.pop('type').lower() == kind and
            'trigger1' in fields, 'unsupported peer victory predicate')
    guard = parse_expression(fields.pop('trigger1')).document()
    if kind == 'varrandom':
        # bytecode.go varRandom: a single argument sets the inclusive upper
        # bound. The minimum is zero, and RandI advances the shared stream.
        require(fields == dict(v='2', range='3') and guard == parse_expression('time=0').document(),
                'unproved victory draw')
        effect = dict(slot=int(fields['v']), low=0, high=int(fields['range']))
    elif kind == 'varset':
        require(set(fields) == {'var(2)'} and fields['var(2)'] in ('0','1','2','3'),
                'unsupported victory override')
        tests = guard['args'] if (guard['kind'], guard['value']) == ('binary','||') else [guard]
        for test in tests:
            left, right = test['args']
            require((test['kind'], test['value']) == ('binary','=') and
                    (left['kind'], left['value']) == ('symbol','command') and
                    right['kind'] == 'string' and right['value'] in keys,
                    'unsupported victory command test')
        effect = dict(slot=2, value=int(fields['var(2)']))
    elif kind == 'changestate':
        require(set(fields) == {'value'} and fields['value'].isdigit(), 'unproved victory target')
        target = int(fields['value'])
        require(guard == parse_expression(f'var(2)={target-181}').document(), 'unverified victory selector')
        effect = dict(target=target)
    elif kind == 'playsnd':
        cue = re.fullmatch(r'[sS](\d+),\s*(\d+)', fields.pop('value'))
        require(cue and set(fields) <= {'volume'} and guard['kind'] == 'legacy-animelem' and
                guard['value'] == '=' and guard['args'][1]['value'] == '0', 'unproved victory cue')
        effect = dict(group=int(cue[1]), sample=int(cue[2]), channel=-1)
        sounds.add((effect['group'], effect['sample']))
        if 'volume' in fields:
            effect['volume'] = int(fields['volume'])
            require(-255 <= effect['volume'] <= 255, 'unproved victory volume')
    else:
        require(kind == 'assertspecial' and fields == dict(flag='roundnotover') and
                guard == parse_expression('time=[0,200]').document(), 'unlinked victory flag')
        effect = dict(roundNotOver=True, hideBar=False)
    return dict(line=row['line'], kind=kind, guard=guard, effect=effect)


def _body(ir, prov, number, sounds, keys):
    state = select(ir, prov, number)
    header = dict(state['entries'])
    expected = dict(type='S', ctrl='0', anim='0' if number == 180 else str(number), velset='0,0')
    require(len(header) == len(state['entries']) and header == expected and
            all(c['file'] == state['file'] for c in state['controllers']), 'unproved peer victory header')
    sites = [_controller(c, sounds, keys) for c in state['controllers']]
    kinds = (['varrandom'] + ['varset','changestate']*4 if number == 180 else
             ['playsnd']*3 + ['assertspecial'])
    lines = [state['line']] + [c['line'] for c in sites]
    require([c['kind'] for c in sites] == kinds and lines == sorted(set(lines)),
            'unsupported peer victory order')
    if number == 180:
        for index, (override, transfer) in enumerate(zip(sites[1::2], sites[2::2])):
            require(override['effect']['value'] == index and transfer['effect']['target'] == 181+index,
                    'unproved selector pairing')
    return dict(state=number, line=state['line'], owner=ir['sourceFiles'][state['file']],
                header=header, controllers=sites)


def _transient_idle(ir, sprites):
    # State 180 resets to AIR 0 and transfers in the same action. No frame
    # of that transient idle participates in collision or draw.
    row, = [a for a in ir['actions'] if a['action'] == 0]
    frames = row['frames']
    require(row['loop_start'] is None and frames and not any(collision_boxes(row, 1, normalize_edges=True))
            and all(0 < f['time'] <= 600 and not f['flip'] and sprites[f['group'],f['image']] == 1
                    for f in frames), 'unlinked victory selector idle')
    return dict(action=0, durations=[f['time'] for f in frames], loop=None,
                frames=[[f['group'],f['image'],f['x'],f['y']] for f in frames])


def compile_peer_victory(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for name, digest in ENGINE.items():
        member = engine / name
        require(member.resolve().is_relative_to(engine) and sha256(member.read_bytes()).hexdigest() == digest,
                'unverified peer victory engine source')
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == PEER]
    source, text, missing, prov = archive_inputs(path, ikemen_root=engine)
    require(not missing and source.sprite_source and prov['zipSha256'] == PEER, 'missing peer source')
    ir = build_ir(source, text)
    commands = _commands(ir)
    sounds = set()
    bodies = [_body(ir, prov, n, sounds, commands['keys']) for n in (180,184)]
    sprites = Counter((s.group,s.image) for s in read_sff(source.sprite_source[1]))
    pose = _air(ir, sprites, int(bodies[1]['header']['anim']))
    require(pose['loop'] is None and pose['durations'][-1] == -1 and
            all(1 <= int(c['guard']['args'][0]['value']) <= len(pose['durations'])
                for c in bodies[1]['controllers'] if c['kind'] == 'playsnd'), 'unproved pose audio clock')
    resources = identity(path, prov, sounds)
    require(resources['spriteSha256'] == sha256(source.sprite_source[1]).hexdigest() and len(sounds) == 3,
            'unlinked peer victory resources')
    return dict(scope='peer-neutral-victory-184-v1', engine=ENGINE, resources=resources, commands=commands,
                bodies=bodies, actions=[_transient_idle(ir, sprites), pose], unavailableTargets=[181,182,183],
                dependencyClosed=False, finalLinked=False)


def generate(archives, engine, out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(), 'fresh private output required')
    wire = encode(compile_peer_victory(archives, engine))
    out.parent.mkdir(exist_ok=True, parents=True)
    with out.open('xb') as f:
        f.write(wire)
    print('peer_victory', sha256(wire).hexdigest())


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('archives','engine','out'):
        parser.add_argument('--'+key, type=Path, required=True)
    args = parser.parse_args()
    generate(args.archives, args.engine, args.out)
