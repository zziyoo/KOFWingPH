"""Private single-activation, stationary ground normals in both source libraries.

The host dispatches the original command stream and owns hit pause, payment,
receiver transfers and round authority. A spark with a missing SFF reference
retains its original AIR clock. It does not acquire a substitute image.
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
from mixed_contact import _role
from mixed_opening import PEER, select
from owned_normal import _pair
from mugen_importer.sff import read_sff
from mugen_importer.state200 import collision_boxes

PINS = {**ENGINE, 'data/common.const': 'bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081'}
OWNED = (210, 215, 220, 225, 235, 400, 410, 420)
PEER_STATES = (211, 230, 241, 400, 410, 430)
POSES = (0, 10, 11, 12, 20, 21, 120, 121, 130, 131, 140, 141, 150, 151)


def _hit(fields, sounds, sparks, owned):
    authored = sorted(fields)
    flags = {key: fields.pop(key).replace(' ', '').lower()
             for key in ('attr', 'animtype', 'ground.type', 'guardflag')}
    flags['hitflag'] = fields.pop('hitflag', 'MAF').lower()
    flags['air.animtype'] = fields.pop('air.animtype', flags['animtype']).lower()
    require(flags['attr'] in ('s,na', 'c,na') and flags['guardflag'] in ('m', 'l', 'ma')
            and flags['hitflag'] == 'maf' and flags['ground.type'] in ('high', 'low')
            and flags['animtype'] in ('light', 'medium', 'hard', 'heavy')
            and flags['air.animtype'] in ('light', 'medium', 'hard', 'heavy', 'back'),
            'unlinked ground hit flags')
    # CNS reads the first letter of AnimType (compiler.go:6557).
    if flags['animtype'] == 'heavy':
        flags['animtype'] = 'hard'
    priority = fields.pop('priority', '4').replace(' ', '').lower()
    require(re.fullmatch(r'[1-7](,hit)?', priority), 'unproved hit priority')
    result = dict(flags, priority=int(priority[0]), authored=authored)
    for key in ('sparkno', 'guard.sparkno'):
        spec = fields.pop(key)
        require(re.fullmatch(r'[sS]\d+', spec), 'unlinked external spark')
        result[key] = int(spec[1:])
        sparks.add(result[key])
    for key in ('hitsound', 'guardsound', 'sparkxy', 'pausetime'):
        result[key] = _pair(fields.pop(key), sound=key.endswith('sound'))
        if key.endswith('sound'):
            sounds.add(tuple(result[key]))
    air = fields.pop('air.velocity')
    require(re.fullmatch(r'-\d+(?:\.\d+)?,\s*-\d+(?:\.\d+)?', air), 'unproved air velocity')
    result['air.velocity'] = list(map(float, air.split(',')))
    names = {'damage', 'ground.slidetime', 'ground.hittime', 'ground.velocity', 'air.hittime'}
    if owned:
        for key in ('guard.pausetime', 'getpower', 'givepower'):
            result[key] = _pair(fields.pop(key))
        names.update(('id', 'guard.ctrltime', 'yaccel', 'ground.cornerpush.veloff', 'air.cornerpush.veloff'))
        if 'envshake.time' in fields:
            names.update(('envshake.time', 'envshake.freq', 'envshake.ampl'))
    require(set(fields) == names,
            'unsupported ground HitDef or custom receiver')
    return dict(result, **{k: expr(v) for k, v in fields.items()})


def _controller(site, sounds, sparks, owned):
    kind = site['type']
    fields, guards, group = {}, [], []
    for k, v in site['entries']:
        if k == 'triggerall':
            require(not group, 'late ground triggerall')
            guards.append(expr(v))
        elif k == 'trigger1':
            group.append(expr(v))
        else:
            require(k not in fields, 'duplicate ground controller parameter')
            fields[k] = v
    require(fields.pop('type').lower() == kind and group, 'unproved controller trigger')
    if kind == 'hitdef':
        effect = _hit(fields, sounds, sparks, owned)
    elif kind == 'playsnd':
        require(set(fields) == {'value'}, 'unsupported normal voice parameters')
        sound = _pair(fields['value'], sound=True)
        sounds.add(tuple(sound))
        effect = dict(sound=sound)
    else:
        keys = {'velset': ({'x'}, {'y'}), 'turn': (set(),), 'attackdist': ({'value'},),
                'ctrlset': ({'value'},), 'changestate': ({'value', 'ctrl'},)}
        require(set(fields) in keys.get(kind, ()), 'unlinked ground controller')
        effect = {k: expr(v) for k, v in fields.items()}
    return dict(line=site['line'], kind=kind, all=guards, group=group, effect=effect)


def _body(ir, prov, n, sounds, sparks, owned):
    row = select(ir, prov, n)
    h = dict(row['entries'])
    require(len(h) == len(row['entries']) and h['movetype'] == 'A' and h['ctrl'] == '0'
            and h['type'] == h['physics'] and h['type'] in ('S', 'C')
            and h.get('poweradd', '0') == '0' and h.get('velset', '0,0') == '0,0'
            and h.get('juggle', '0').isdigit() and h.get('sprpriority', '0').isdigit()
            and set(h) <= {'type', 'movetype', 'physics', 'anim', 'ctrl', 'poweradd', 'velset',
                           'juggle', 'sprpriority'}, 'unproved grounded header')
    sites = [_controller(c, sounds, sparks, owned) for c in row['controllers']]
    expected = ['velset', 'velset', 'attackdist', 'turn', 'playsnd', 'playsnd',
                'hitdef', 'ctrlset', 'changestate'] if owned else ['hitdef', 'changestate']
    require([c['kind'] for c in sites] == expected and
            all(c['file'] == row['file'] for c in row['controllers']) and
            [c['line'] for c in sites] == sorted({c['line'] for c in sites}),
            'unproved execution order or additional HitDef')
    hit, = [c for c in sites if c['kind'] == 'hitdef']
    require(hit['effect']['attr'] == ('c,na' if n >= 400 else 's,na'),
            'unproved ground attribute')
    # Resolve only provenance for the independent command program. It
    # determines priority, permission, spacing and overlapping buttons.
    entry, = [c for s in ir['states'] if s['number'] == -1 for c in s['controllers']
              if c['type'] == 'changestate' and dict(c['entries']).get('value') == str(n)
              and any('command' in v.lower() for k, v in c['entries'] if k.startswith('trigger'))]
    return dict(state=n, line=row['line'], header=h, controllers=sites,
                owner=ir['sourceFiles'][row['file']], entryLine=entry['line'],
                entryOwner=ir['sourceFiles'][entry['file']])


def _track(ir, sprites, action, *, spark=False, allow_degenerate=False):
    a, = [r for r in ir['actions'] if r['action'] == action]
    frames = a['frames']
    times = [f['time'] for f in frames]
    require(a['loop_start'] is None and times and
            (times == [-1] if action in (130, 131, 150, 151) else all(0 < t <= 600 for t in times))
            and all(not f['flip'] and f['x'] == f['y'] == 0 for f in frames)
            and all(re.match('clsn[12]', c['source'], re.I) for c in a['collisions']),
            'unsupported ground AIR transform or loop')
    images = [[f['group'], f['image']] for f in frames]
    missing = [pair for pair in images if not sprites[tuple(pair)]]
    require(all(sprites[tuple(pair)] <= 1 for pair in images) and (not missing or spark),
            'absent or ambiguous fighter sprite')
    row = dict(action=action, durations=times, sprites=images, missing=missing)
    if spark:
        require(not a['collisions'] and (not missing or missing == images[-1:]),
                'unproved spark or missing nonterminal frame')
        return row
    attack, hurt = (collision_boxes(a, i, normalize_edges=True, allow_degenerate=allow_degenerate) for i in (1, 2))
    require(len(attack) == len(hurt) == len(times) and all(hurt)
            and any(attack) == (action not in POSES) and
            all((-320 <= l <= r <= 320 and -320 <= t <= b <= 320 if allow_degenerate
                 else -320 <= l < r <= 320 and -320 <= t < b <= 320)
                for layer in (attack, hurt) for frame in layer for l, t, r, b in frame),
            'unproved ground AIR collision layer')
    return dict(row, attack=attack, hurt=hurt)


def _bank(path, engine, owned):
    source, air, missing, prov = archive_inputs(path, ikemen_root=None if owned else engine)
    require(not missing and source.sprite_source and
            prov['zipSha256'] == (PACKS['CloneZero2000'] if owned else PEER),
            'missing ground library dependency')
    ir = build_ir(source, air)
    require(not any(s['title'] == 'constants' for s in ir['otherSections']), 'ground constant override')
    sprites = Counter((s.group, s.image) for s in read_sff(source.sprite_source[1]))
    sounds, sparks = set(), set()
    states = OWNED if owned else PEER_STATES
    bodies = [_body(ir, prov, n, sounds, sparks, owned) for n in states]
    actions = sorted(set(POSES) | {int(b['header']['anim']) for b in bodies})
    tracks = [_track(ir, sprites, n) for n in actions]
    effects = [_track(ir, sprites, n, spark=True) for n in sorted(sparks)]
    resources = identity(path, prov, sounds)
    require(sha256(source.sprite_source[1]).hexdigest() == resources['spriteSha256'],
            'unproved ground sprite owner')
    # Prove coordinates, DEF binding and the absence of global attack multipliers.
    role = _role(ir, prov, select(ir, prov, states[0]), tracks[0], 'attack')
    size, = [dict(s['entries']) for s in ir['otherSections']
             if s['file'] == prov['dependencies']['cns'] and s['title'] == 'size']
    return dict(resources=resources, cnsSha256=role['cnsSha256'], constants=role['constants'],
                attackDistance=int(size['attack.dist']), bodies=bodies, animations=tracks, sparks=effects)


def compile_normals(archives: Path, engine: Path) -> dict:
    engine = Path(engine).resolve()
    selected = {}
    for path in Path(archives).glob('*.zip'):
        digest = sha256(path.read_bytes()).hexdigest()
        if digest in (PACKS['CloneZero2000'], PEER):
            require(digest not in selected, 'ambiguous source normal archive')
            selected[digest] = path
    require(len(selected) == 2, 'missing source normal archive')
    for name, digest in PINS.items():
        source = engine / name
        require(source.resolve().is_relative_to(engine) and source.is_file() and
                sha256(source.read_bytes()).hexdigest() == digest, 'unproved ground engine ' + name)
    text = (engine / 'data/common.const').read_text(encoding='utf-8-sig')

    def constant(key):
        value, = re.findall(r'(?im)^\s*' + re.escape(key) + r'\s*=\s*(-?[\d.]+)\s*;', text)
        return float(value)

    require(constant('Legacy.CornerPushDefaults') == -1, 'unproved corner push defaults')
    return dict(scope='single-ground-normals-v1', engine=PINS,
                attackPowerMul=constant('Default.Attack.LifeToPowerMul'),
                receivePowerMul=constant('Default.GetHit.LifeToPowerMul'),
                owned=_bank(selected[PACKS['CloneZero2000']], engine, True),
                peer=_bank(selected[PEER], engine, False),
                dependencyClosed=False, finalLinked=False)


def generate(archives, engine, out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(), 'fresh private output required')
    wire = encode(compile_normals(archives, engine))
    out.parent.mkdir(parents=True, exist_ok=True)
    with out.open('xb') as stream:
        stream.write(wire)
    print('normals', sha256(wire).hexdigest())


if __name__ == '__main__':
    parser = ArgumentParser()
    for name in ('archives', 'engine', 'out'):
        parser.add_argument('--' + name, type=Path, required=True)
    generate(**vars(parser.parse_args()))
