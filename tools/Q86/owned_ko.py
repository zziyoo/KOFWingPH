"""Private projection of a lethal standing hit into a receiver's own common CNS."""
from argparse import ArgumentParser
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / 'tools/Q80'), str(ROOT / 'tools/Q74')]
from victory import ENGINE
from duel_contact import _air, _peer_hit
from mixed_opening import PACKS, PEER, archive_inputs, build_ir, encode, identity, require, select
from owned_battle import select_positive
from mugen_importer.expressions import parse_expression
from mugen_importer.sff import read_sff
from mugen_importer.source_float import bits
from mugen_importer.state200 import collision_boxes

BODIES = (5000, 5030, 5035, 5050, 5100, 5101, 5110, 5150)
TRACKS = (0, 5030, 5035, 5050, 5100, 5160, 5170, 5110, 7300, 7301)


def _receipt(path, engine):
    source, air, missing, prov = archive_inputs(path, ikemen_root=engine)
    require(not missing and prov['zipSha256'] == PEER and
            source.native_common.collision_system_source == ENGINE['src/system.go'],
            'unverified combat engine or attacker')
    ir = build_ir(source, air)
    row = select(ir, prov, 200)
    hit = _peer_hit(row, _air(ir, 200))
    require(not ir['sourceInfo'].get('ikemenversion') and 'yaccel' not in hit['authored']
            and not any(c['type'] == 'attackmulset' for s in ir['states'] if s['number'] in (-3, -2, -1, 200)
                        for c in s['controllers']), 'unproved attack multiplier or dialect')
    return dict(archive=prov['zipSha256'], source=ir['sourceFiles'][row['file']], state=hit['state'],
                site=hit['hitDefSite'], activation=hit['activation'], flags=hit['flags'],
                damage=hit['damage'], pause=hit['pause'][0], shake=hit['pause'][1],
                hitTime=hit['groundHitTime'], velocity=hit['velocity'], yAccel=hit['yAccel'])


def _constants(engine, ir, cns):
    def section(title):
        row, = [s for s in ir['otherSections'] if s['file'] == cns and s['title'] == title]
        require(len(row['entries']) == len(dict(row['entries'])), 'duplicate receiver constant')
        return dict(row['entries'])

    info = ir['sourceInfo']
    size, data = section('size'), section('data')
    require(not any(k in info for k in ('ikemenversion', 'mugenversion', 'localcoord'))
            and not info.get('coordinateScopeError') and info['characterCnsMember'] == cns
            and size['xscale'] == size['yscale'] == '1' and size['draw.offset'].replace(' ', '') == '0,0'
            and data['ko.echo'] == '0' and not any(k.startswith('ground.gethit.ko.') for k in section('velocity')),
            'unproved owned KO constants or coordinates')
    lines = (engine / 'src/char.go').read_text().splitlines()

    def read(n, pattern):
        match = re.fullmatch(pattern, lines[n-1].strip())
        require(match, f'unproved native KO field at char.go {n}')
        return [bits(v, {}, 'ko') for v in match.groups()]

    require('fall_xvelocity:' in lines[843] and 'math.NaN()' in lines[843]
            and 'ghv.hittime += 1' in lines[11749] and 'params.group = 11' in lines[12719],
            'unproved fall inheritance, hit clock or KO voice')
    return dict(xmul=read(486, r'cv\.ground\.gethit\.ko\.xmul = ([.0-9]+)')[0],
                add=read(487, r'cv\.ground\.gethit\.ko\.add = \[\.\.\.\]float32\{([-.0-9]+), ([-.0-9]+)\}'),
                ymin=read(488, r'cv\.ground\.gethit\.ko\.ymin = ([-.0-9]+)')[0],
                yAccel=read(802, r'yaccel:\s+([.0-9]+) / originLs,')[0],
                fallY=read(845, r'fall_yvelocity:\s+([-.0-9]+) / originLs,')[0],
                inheritFallX=True, hitTimeAdjustment=1, life=int(data['life']), defence=int(data['defence']),
                fallDefenceUp=int(data['fall.defence_up']), volume=int(data['volume']), koVoice=[11, 0], echo=False)


def _expr(text):
    return parse_expression(text).document()


def _effect(row, fields, sounds):
    kind = row['type']
    if kind == 'forcefeedback':
        require(set(fields) in ({'time', 'waveform'}, {'time', 'waveform', 'ampl'})
                and fields['waveform'] in ('square', 'sinesquare', 'sine'), 'unknown KO feedback')
        values = fields['ampl'].split(',') if 'ampl' in fields else []
        require(len(values) <= 4, 'unsupported KO amplitude')
        return dict(waveform=fields['waveform'], time=_expr(fields['time']),
                    amplitude=[bits(v.strip(), row, 'ampl') for v in values])
    if kind == 'playsnd':
        match = re.fullmatch(r'[sS](\d+),\s*(\d+)', fields.pop('value'))
        require(match and set(fields) == {'volume'}, 'unsupported owned impact sound')
        group, sample = map(int, match.groups())
        sounds.add((group, sample))
        return dict(group=group, sample=sample, channel=-1, volume=int(fields['volume']))
    if kind == 'varset':
        (key, value), = fields.items()
        require(key in ('sysvar(0)', 'sysvar(1)'), 'unsupported KO register')
        return dict(bank='sysvar', slot=int(key[7]), expression=_expr(value))
    if kind == 'nothitby':
        require(fields == {'value': 'SCA', 'time': '1'}, 'unsupported terminal immunity')
        return dict(value=fields['value'], time=_expr(fields['time']))
    if kind == 'statetypeset':
        require(fields == {'statetype': 'a'}, 'unknown hit posture')
        return fields
    if kind == 'null':
        # Preserve the misspelt parameter as inert metadata on Null.
        require(fields.get('value') == '5210' and set(fields) <= {'value', 'trirggerall'},
                'unknown Null body')
        return dict(unused={k: _expr(v) for k, v in fields.items()})
    schema = {
        'destroyself': [set()], 'changeanim': [{'value'}], 'changestate': [{'value'}],
        'velset': [{'x'}, {'y'}], 'velmul': [{'x'}], 'veladd': [{'y'}], 'hitvelset': [{'x', 'y'}],
        'posset': [{'y'}], 'posfreeze': [set()], 'hitfallvel': [set()], 'hitfalldamage': [set()],
        'fallenvshake': [set()], 'explod': [{'anim', 'id', 'pos', 'removetime', 'sprpriority'}],
        'gamemakeanim': [{'value', 'pos', 'under'}],
    }
    require(kind in schema and set(fields) in schema[kind], f'unknown KO effect {kind}')
    if 'pos' in fields:
        require(fields['pos'].replace(' ', '') == '0,0', 'unproved impact offset')
    return {k: [_expr(n.strip()) for n in v.split(',')] if k == 'pos' else _expr(v)
            for k, v in fields.items()}


def _site(row, sounds):
    guards, groups, fields = [], {}, {}
    for k, v in row['entries']:
        if k == 'triggerall':
            require(not groups, 'late common KO predicate')
            guards.append(_expr(v))
        elif re.fullmatch(r'trigger[1-9][0-9]*', k):
            groups.setdefault(int(k[7:]), []).append(_expr(v))
        else:
            require(k not in fields, 'duplicate common KO parameter')
            fields[k] = v
    ignore, persistent = fields.pop('ignorehitpause', '0'), fields.pop('persistent', '1')
    require(groups and list(groups) == list(range(1, len(groups)+1)) and ignore in ('0', '1')
            and persistent in ('0', '1') and fields.pop('type').lower() == row['type'],
            'unverified trigger order or persistence')
    return dict(kind=row['type'], line=row['line'], all=guards, groups=list(groups.values()),
                persistent=int(persistent), ignoreHitPause=ignore == '1', effect=_effect(row, fields, sounds))


def _body(ir, prov, number, sounds):
    row, shadows = select_positive(ir, prov['dependencies'], number)
    owner = prov['dependencies']['stcommon']
    require(not shadows and row['file'] == owner and
            all(c['file'] == owner for c in row['controllers']), 'shadowed KO state or controller')
    header = dict(row['entries'])
    expected = dict(type='S' if number == 5000 else 'A' if number < 5100 else 'L', movetype='H', physics='N')
    expected.update({5000: {'velset': '0,0'}, 5030: {'ctrl': '0'}, 5150: {'sprpriority': '-3'}}.get(number, {}))
    lines = [row['line']] + [c['line'] for c in row['controllers']]
    require(header == expected and len(header) == len(row['entries']) and
            len(lines) > 1 and lines == sorted(set(lines)), 'invalid owned KO header or controller order')
    return dict(state=number, line=row['line'], owner=ir['sourceFiles'][owner], header=header,
                controllers=[_site(c, sounds) for c in row['controllers']])


def _track(ir, keys, number):
    action, = [a for a in ir['actions'] if a['action'] == number]
    frames = action['frames']
    times = [f['time'] for f in frames]
    sprites = [(f['group'], f['image']) for f in frames]
    offsets = [(f['x'], f['y']) for f in frames]
    require(action['loop_start'] is None and times and all(0 < n <= 600 for n in times[:-1])
            and (times[-1] == -1 if number in (5050, 5160) else 0 < times[-1] <= 600)
            and all(not f['flip'] for f in frames) and all(keys[k] == 1 for k in sprites)
            and all(x == 0 and y == (40 if number == 5160 else 0) for x, y in offsets),
            'unproved owned KO AIR or sprite link')
    if number in (7300, 7301):
        require(not action['collisions'], 'interactive landing explod')
    else:
        require(not any(collision_boxes(action, 1, normalize_edges=True)), 'unproved KO attack boxes')
    return dict(action=number, durations=times, sprites=sprites, offsets=offsets)


def compile_owned_ko(archives: Path, engine: Path) -> dict:
    engine = engine.resolve()
    for name, pin in ENGINE.items():
        path = engine / name
        require(path.resolve().is_relative_to(engine) and sha256(path.read_bytes()).hexdigest() == pin,
                'unverified KO source ' + name)
    paths = {}
    for path in archives.glob('*.zip'):
        digest = sha256(path.read_bytes()).hexdigest()
        if digest in (PEER, PACKS['CloneZero2000']):
            require(digest not in paths, 'duplicate KO archive')
            paths[digest] = path
    require(len(paths) == 2, 'missing KO participant')
    path = paths[PACKS['CloneZero2000']]
    source, air, missing, prov = archive_inputs(path)
    require(not missing and source.sprite_source and prov['zipSha256'] == PACKS['CloneZero2000'],
            'unverified owned KO source')
    ir = build_ir(source, air)
    require(not ir['parseIssues'] and not any(a['action'] in (5060, 5140) for a in ir['actions']),
            'unproved KO alternative animation')
    cns = prov['dependencies']['cns']
    constants = _constants(engine, ir, cns)
    sounds = {tuple(constants['koVoice'])}
    bodies = [_body(ir, prov, n, sounds) for n in BODIES]
    resources = identity(path, prov, sounds)
    require(resources['spriteSha256'] == sha256(source.sprite_source[1]).hexdigest() and
            sounds == {(11, 0), (7, 6)}, 'unproved KO sound or sprite bank')
    keys = Counter((s.group, s.image) for s in read_sff(source.sprite_source[1]))
    attack = _receipt(paths[PEER], engine)
    require(bits(str(attack['yAccel']), {}, 'hit') == constants['yAccel'], 'mismatched hit acceleration')
    return dict(scope='owned-lethal-standing-hit-v1', engine=ENGINE, resources=resources,
                cnsSha256=ir['sourceFiles'][cns], attack=attack, constants=constants,
                program=dict(bodies=bodies, missingActions=[5060, 5140], unavailableStates=[5001, 5040, 5200]),
                animations=[_track(ir, keys, n) for n in TRACKS], dependencyClosed=False, finalLinked=False)


def generate(archives, engine, out):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(), 'fresh private output required')
    wire = encode(compile_owned_ko(archives, engine))
    out.parent.mkdir(exist_ok=True, parents=True)
    with out.open('xb') as f:
        f.write(wire)
    print('owned_ko', sha256(wire).hexdigest())


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('archives', 'engine', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    args = parser.parse_args()
    generate(args.archives, args.engine, args.out)
