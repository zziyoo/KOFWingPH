"""Link a stationary root grab, two borrowed states and the home-state handoff.

Inputs and generated controller/AIR data are private. The caller supplies the
earlier acquisition and the receiver's own landing program separately.
"""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/Q80'))
from jump import ENGINE, PACKS, archive_inputs, build_ir, encode, expr, identity, require
from mixed_opening import PEER, select
from owned_normal import _pair
from mugen_importer.sff import read_sff


def _controller(row, sounds):
    kind = row['type']
    args = dict(row['entries'])
    require(len(args) == len(row['entries']) and args.pop('type').lower() == kind
            and args.pop('persistent', '1') == '1', 'unproved grapple controller')
    trigger = expr(args.pop('trigger1'))
    effect = {}
    ignored = {}
    if kind == 'playsnd':
        pair = _pair(args.pop('value'), sound=True)
        sounds.add(tuple(pair))
        effect = dict(sound=pair, channel=-1)
    elif kind == 'targetbind':
        # compiler_functions.go:2993 accepts time, not bindtime.
        # Keep that ignored parameter as evidence and use bytecode.go:10415.
        if 'bindtime' in args:
            ignored['bindtime'] = int(args.pop('bindtime'))
            require(ignored['bindtime'] == -1, 'unproved ignored bind parameter')
        effect = dict(pos=_pair(args.pop('pos')), time=1)
    elif kind == 'width':
        effect = dict(edge=_pair(args.pop('edge')))
        require(effect['edge'][0] == 0 and 0 < effect['edge'][1] <= 160, 'unproved screen margin')
    elif kind == 'screenbound':
        # The CNS compiler emits false when no value parameter is present.
        effect = dict(value=0, movecamera=_pair(args.pop('movecamera')))
        require(effect['movecamera'] == [0, 0], 'moving camera not linked')
    elif kind == 'explod':
        postype = args.pop('postype').lower()
        require(postype == 'p2', 'unlinked spark anchor')
        effect = dict(postype=postype, pos=_pair(args.pop('pos')), anim=int(args.pop('anim')),
                      sprpriority=int(args.pop('sprpriority')))
    else:
        fields = {'turn': (), 'hitadd': ('value',), 'targetlifeadd': ('value',),
                  'targetstate': ('value',), 'selfstate': ('value',), 'changeanim2': ('value',),
                  'changestate': ('value', 'ctrl'), 'envshake': ('time', 'freq', 'ampl')}
        require(kind in fields, 'unlinked grapple operation')
        effect = {k: int(args.pop(k)) for k in fields[kind]}
    require(not args, 'unproved grapple fields')
    return dict(kind=kind, line=row['line'], trigger=trigger, effect=effect, ignored=ignored)


def _body(ir, prov, state, sounds):
    row = select(ir, prov, state)
    header = dict(row['entries'])
    require(len(header) == len(row['entries']) and header['type'] == 'S'
            and all(c['file'] == row['file'] for c in row['controllers']), 'foreign grab header')
    if state == 1012:
        require(set(header) == {'type', 'movetype', 'physics', 'anim', 'poweradd', 'sprpriority'}
                and header['movetype'] == 'A' and header['physics'] == 'S' and int(header['anim']) == state,
                'unproved grab owner header')
    else:
        require(set(header) == {'type', 'movetype', 'physics', 'velset'} and header['movetype'] == 'H'
                and header['physics'] == 'N' and _pair(header['velset'])[1] == 0, 'unproved borrowed header')
        header['velset'] = _pair(header['velset'])
    rows = [_controller(c, sounds) for c in row['controllers']]
    lines = [row['line']] + [c['line'] for c in rows]
    patterns = {
        1012: ['playsnd'] * 2 + ['width'] * 3 + ['hitadd', 'turn', 'playsnd', 'targetlifeadd']
              + ['targetbind'] * 14 + ['targetstate', 'explod', 'explod', 'envshake', 'changestate'],
        1013: ['turn', 'screenbound', 'changeanim2'],
        1014: ['changeanim2', 'selfstate']}
    require(lines == sorted(set(lines)) and [c['kind'] for c in rows] == patterns[state]
            and not any(i['file'] == row['file'] and row['line'] <= i['line'] < lines[-1] + 5
                        for i in ir['parseIssues']), 'unsupported grapple program order')
    return dict(state=state, line=row['line'], owner=ir['sourceFiles'][row['file']],
                header=header, controllers=rows)


def _air(ir, sprites, action, sprite_owner, *, entry=False):
    air, = [a for a in ir['actions'] if a['action'] == action]
    frames = air['frames']
    require(air['loop_start'] is None and frames and (entry or not air['collisions'])
            and all(0 < f['time'] <= 600 and f['x'] == f['y'] == 0 and f['flip'] in ('', 'H')
                    for f in frames), 'unverified grapple AIR')
    images = [[f['group'], f['image']] for f in frames]
    missing = [pair for pair in images if sprites[tuple(pair)] == 0]
    require(all(sprites[tuple(pair)] <= 1 for pair in images) and
            (not missing or action == 7045 and missing == [[7045, 9]]), 'unproved grapple sprite')
    return dict(action=action, durations=[f['time'] for f in frames], frames=images,
                flip=[f['flip'] for f in frames], missing=missing,
                airOwner=sprite_owner if entry else 'peer', spriteOwner=sprite_owner)


def _owner(archives, engine, zero):
    digest = PACKS['CloneZero2000'] if zero else PEER
    path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == digest]
    source, air, missing, prov = archive_inputs(path, ikemen_root=None if zero else engine)
    require(not missing and prov['zipSha256'] == digest and source.sprite_source, 'missing grapple owner')
    ir = build_ir(source, air)
    info = ir['sourceInfo']
    cns = prov['dependencies']['cns']
    size, = [dict(s['entries']) for s in ir['otherSections'] if s['file'] == cns and s['title'] == 'size']
    require(not info.get('coordinateScopeError') and not info.get('ikemenversion')
            and info.get('localcoord', '320').replace(' ', '') in ('320', '320,240')
            and size['xscale'] == size['yscale'] == '1' and size['draw.offset'].replace(' ', '') == '0,0',
            'unlinked grapple coordinate spaces')
    sprites = Counter((s.group, s.image) for s in read_sff(source.sprite_source[1]))
    return path, ir, prov, sprites


def compile_grapple(archives: Path, engine: Path) -> dict:
    archives, engine = Path(archives), Path(engine).resolve()
    for name, digest in ENGINE.items():
        member = engine / name
        require(member.resolve().is_relative_to(engine) and member.is_file() and
                sha256(member.read_bytes()).hexdigest() == digest, 'unlinked grapple engine ' + name)
    path, ir, prov, sprites = _owner(archives, engine, False)
    victim, target, vp, tsprites = _owner(archives, engine, True)
    sounds = set()
    bodies = [_body(ir, prov, n, sounds) for n in (1012, 1013, 1014)]
    sites = bodies[0]['controllers']
    require([c['effect']['value'] for c in sites if c['kind'] == 'targetstate'] == [1014]
            and sites[-1]['effect'] == dict(value=0, ctrl=1)
            and bodies[1]['controllers'][-1]['effect']['value'] == 1013
            and bodies[2]['controllers'][0]['effect']['value'] == 1014
            and bodies[2]['controllers'][1]['effect']['value'] == 5100,
            'unproved target-state ownership transition')
    throw = select(ir, prov, 1010)
    acquire, = [c for c in throw['controllers'] if c['type'] == 'hitdef'
                and dict(c['entries']).get('p1stateno') == '1012']
    require(dict(acquire['entries']).get('p2stateno') == '1013'
            and dict(acquire['entries']).get('p2facing') == '1', 'unlinked grapple acquisition')
    landing, = [s for s in target['states'] if s['number'] == 5100]
    idle = select(ir, prov, 0)
    actions = [int(bodies[0]['header']['anim'])] + [c['effect']['anim'] for c in sites if c['kind'] == 'explod']
    tracks = [_air(ir, sprites, n, 'peer') for n in actions]
    # ChangeAnim2 reads the controller owner's AIR and displays sprites
    # from the receiving character (char.go:5061). The turn controller at
    # 1013 entry can still read the previous home animation.
    tracks += [_air(ir, tsprites, n, 'owned') for n in (1013, 1014)]
    tracks += [_air(target, tsprites, n, 'owned', entry=True) for n in (0, 5011)]
    tracks.append(_air(ir, sprites, 1010, 'peer', entry=True))
    return dict(scope='single-root-grapple-v1', engine=ENGINE,
                peer=identity(path, prov, sounds), owned=identity(victim, vp, set()),
                acquisition=dict(state=1010, line=acquire['line'], owner=ir['sourceFiles'][throw['file']]),
                landing=dict(state=5100, line=landing['line'], owner=target['sourceFiles'][landing['file']]),
                idle=dict(state=0, line=idle['line'], owner=ir['sourceFiles'][idle['file']]),
                bodies=bodies, animations=tracks, finalLinked=False, dependencyClosed=False)


if __name__ == '__main__':
    parser = ArgumentParser()
    for name in ('archives', 'engine', 'out'):
        parser.add_argument('--' + name, required=True, type=Path)
    args = parser.parse_args()
    require(not args.out.resolve().is_relative_to(ROOT) and not args.out.exists(), 'fresh private output required')
    wire = encode(compile_grapple(args.archives, args.engine))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open('xb') as stream:
        stream.write(wire)
    print('grapple', sha256(wire).hexdigest())
