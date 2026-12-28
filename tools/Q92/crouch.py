"""Compile both selected 10/11/12 owners and their stationary 5000/5001 responses."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / 'tools' / name) for name in ('Q74','Q69')]
from peer_guard import _crouch, _air, compile_library
from mixed_opening import PACKS, PEER, PINS, archive_inputs, build_ir, encode, identity, require
from owned_receiver import _controller, compile_receiver
from mugen_importer.common_states import FILE
from mugen_importer.common_ground_hit import program as ground_hit
from mugen_importer.sff import read_sff
from mugen_importer.source_float import bits
from mugen_importer.state200 import collision_boxes

ACTIONS = (5000,5001,5002,5005,5006,5007,5010,5011,5012,5015,5016,5017)


def _track(ir, sprites, n):
    row, = [a for a in ir['actions'] if a['action'] == n]
    frames = row['frames']
    require(frames and row['loop_start'] is None and
            all(f['x'] == f['y'] == 0 and not f['flip'] and sprites[f['group'],f['image']] == 1
                for f in frames), 'unlinked ground AIR transform or sprite')
    if n in (10,11,12):
        track = _air(ir, n)
    else:
        durations = [f['time'] for f in frames]
        hurt = collision_boxes(row, 2, normalize_edges=True)
        require(n in ACTIONS and all(0 < t <= 600 for t in durations[:-1]) and
                (durations[-1] == -1 if n % 10 >= 5 else 0 < durations[-1] <= 600) and
                not any(collision_boxes(row, 1, normalize_edges=True)) and all(hurt),
                'unproved standing reaction AIR')
        track = dict(action=n, durations=durations, boxes=hurt)
    return dict(**track, frames=[[f['group'],f['image']] for f in frames])


def _owned(ir, prov):
    owner = prov['dependencies']['stcommon']
    states = []
    for n in (10,11,12):
        row, = [s for s in ir['states'] if s['number'] == n]
        axis = 'S' if n == 12 else 'C'
        expected = dict(type=axis, physics=axis, anim=str(n))
        if n == 11:
            expected['sprpriority'] = '0'
        require(row['file'] == owner and dict(row['entries']) == expected and
                len(row['entries']) == len(expected) and all(c['file'] == owner for c in row['controllers']),
                'unproved owned crouch header')
        code = [_controller(c) for c in row['controllers']]
        kinds = {10:['destroyself','changestate','velmul','changestate'], 11:['changeanim'], 12:['changestate']}
        lines = [row['line']] + [op['line'] for op in code]
        require([op['kind'] for op in code] == kinds[n] and lines == sorted(set(lines)),
                'unproved crouch order')
        states.append(dict(state=n, line=row['line'], posture=axis, animation=int(expected['anim']),
                           instructions=code))
    return dict(owner=ir['sourceFiles'][owner], states=states)


def _commands(ir, peer):
    member = ir['sourceInfo']['commandMember']
    names = {'holddown':'/$D'}
    if not peer:
        names['down'] = 'D'
    result = []
    for row in ir['commands']:
        fields = dict(row['entries'])
        name = fields['name'].strip('"')
        if name not in names and fields['command'] not in ('D','/$D'):
            continue
        require(name in names and fields == dict(name='"'+name+'"', command=names[name], time='1') and
                len(row['entries']) == 3 and row['file'] == member, 'unproved down command')
        result.append(dict(name=name, line=row['line'], command=fields['command'], time=1))
    require(sorted(c['name'] for c in result) == sorted(names), 'ambiguous down keys')
    return dict(owner=ir['sourceFiles'][member], keys=result)


def _role(path, engine, peer):
    src, text, missing, prov = archive_inputs(path, **({'ikemen_root':engine} if peer else {}))
    require(not missing and src.sprite_source and prov['zipSha256'] == (PEER if peer else PACKS['CloneZero2000']),
            'missing crouch owner')
    ir = build_ir(src, text)
    cns = ir['sourceInfo']['characterCnsMember']
    movement, = [s for s in ir['otherSections'] if s['file'] == cns and s['title'] == 'movement']
    fields = dict(movement['entries'])
    friction = {k:bits(fields[k], movement, k) for k in ('stand.friction','crouch.friction')}
    require(len(fields) == len(movement['entries']) and all(0 < float(fields[k]) <= 1 for k in friction),
            'unproved crouch friction')
    sprites = Counter((s.group,s.image) for s in read_sff(src.sprite_source[1]))
    tracks = [_track(ir, sprites, n) for n in (10,11,12)]
    hits = [_track(ir, sprites, n) for n in ACTIONS]
    if peer:
        lib = compile_library(src, text, ir, standing_only=True)
        crouch = dict(owner=PINS[FILE], **_crouch(src.native_common, lib, engine, movement))
        model = ground_hit(src.native_common, lib, ir, src, engine, require, PINS[FILE])
        receiver = dict(program=model, dependencyClosed=False, finalLinked=False)
        require([dict(action=a['action'], durations=a['durations']) for a in hits] ==
                [a for a in model['animations'] if a['action'] in ACTIONS], 'unproved public hit AIR')
    else:
        crouch = _owned(ir, prov)
        receiver = compile_receiver(ir, prov, engine)
        require(receiver['friction'] == friction and
                sha256(encode(receiver)).hexdigest() == '054e1a722d914464cfd6dff37c5a8c2212f4726c3688e69132a1126ed2a79355',
                'unproved private hit library')
        # Non-falling contacts still evaluate the RHS of the authored
        # conjunction. Bind the three possible SelfAnimExist operands.
        probes = {}
        for n in range(5047,5050):
            rows = [a for a in ir['actions'] if a['action'] == n]
            require(len(rows) <= 1, 'ambiguous receiver probe')
            probes[str(n)] = bool(rows)
        receiver = dict(base=receiver, probes=probes)
    resources = identity(path, prov, set())
    require(resources['spriteSha256'] == sha256(src.sprite_source[1]).hexdigest(), 'wrong pose sprite bank')
    return dict(resources=resources, cnsSha256=ir['sourceFiles'][cns], commands=_commands(ir, peer),
                crouch=crouch, friction=friction, animations=tracks, reactions=hits, receiver=receiver)


def compile_crouch(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for member, expected in PINS.items():
        source = engine / member
        require(source.resolve().is_relative_to(engine) and sha256(source.read_bytes()).hexdigest() == expected,
                'unproved ground engine')
    paths = {}
    for path in archives.glob('*.zip'):
        digest = sha256(path.read_bytes()).hexdigest()
        if digest in (PACKS['CloneZero2000'], PEER):
            require(digest not in paths, 'ambiguous crouch archive')
            paths[digest] = path
    require(len(paths) == 2, 'missing crouch archive')
    return dict(scope='mixed-crouch-standing-receiver-v1', engine=PINS,
                owned=_role(paths[PACKS['CloneZero2000']], engine, False), peer=_role(paths[PEER], engine, True),
                dependencyClosed=False, finalLinked=False)


def generate(archives, engine, out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(), 'fresh private output required')
    wire = encode(compile_crouch(archives, engine))
    out.parent.mkdir(exist_ok=True, parents=True)
    with out.open('xb') as stream:
        stream.write(wire)
    print('crouch', sha256(wire).hexdigest())


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('archives','engine','out'):
        parser.add_argument('--'+key, type=Path, required=True)
    args = parser.parse_args()
    generate(args.archives, args.engine, args.out)
