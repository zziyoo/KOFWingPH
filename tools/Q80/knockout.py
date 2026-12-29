"""Private projection of a lethal ground HitDef and selected public KO states.

The host owns settlement, the KO voice, globals, stage bounds and round changes.
Only resource references and clocks are emitted. No input or trace is consumed.
"""
import argparse
from collections import Counter
from hashlib import sha256
from pathlib import Path
import re
import sys
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q74'))
from peer_guard import PACKS, PINS, TARGET, archive_inputs, build_ir, compile_normal, require, _resolved
from mixed_opening import identity, encode
from mugen_importer.common_states import FILE, compile_library
from mugen_importer.source_float import bits
from mugen_importer.sff import read_sff

ENGINE = {**PINS, 'src/system.go': 'cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1'}
BODIES = (5000, 5030, 5050, 5100, 5101, 5110, 5150)


def _receipt(path):
    source, air, missing, prov = archive_inputs(path)
    require(not missing and prov['zipSha256'] == PACKS['CloneZero2000'], 'unproved lethal attacker')
    body = compile_normal(build_ir(source, air))
    site, = [c for c in body['controllers'] if c['kind'] == 'hitdef']
    h = site['effect']
    # compile_normal is a closed inventory (no explicit fall fields). Resolve
    # only an idle entry with the same bounded variable bank as the host.
    def read(k):
        return _resolved(h[k], 0)
    pause, shake = h['pausetime']
    require(body['state'] == read('id') == 200 and h['ground.type'] == 'high'
            and h['air.animtype'] == 'back' and pause == 0 and shake == 1
            and read('ground.hittime') == read('ground.slidetime') > 0
            and read('ground.hittime').is_integer() and read('ground.velocity') < 0
            and read('ground.cornerpush.veloff') == 0 and read('yaccel') > 0,
            'unproved lethal ground HitDef')
    return dict(archive=prov['zipSha256'], source=body['ownerSha256'], site=site['line'],
                state=body['state'], previous=0, pause=pause, shake=shake,
                hitTime=int(read('ground.hittime')), velocity=read('ground.velocity'),
                yAccel=read('yaccel'), airType=h['air.animtype'])


def _tracks(path, resources, ir):
    # Resolve the DEF-selected bank by digest, including linked SFF entries.
    with ZipFile(path) as z:
        bank, = [data for item in z.infolist() if item.filename.lower().endswith('.sff')
                 and sha256(data := z.read(item)).hexdigest() == resources['spriteSha256']]
    keys = Counter((s.group, s.image) for s in read_sff(bank))
    tracks = []
    for number in (0, 5030, 5050, 5100, 5160, 5170, 5110):
        action, = [a for a in ir['actions'] if a['action'] == number]
        frames = action['frames']
        duration = [f['time'] for f in frames]
        sprites = [(f['group'], f['image']) for f in frames]
        require(action['loop_start'] is None and duration and all(0 < n <= 600 for n in duration[:-1])
                and (duration[-1] == -1 if number in (5050, 5160) else 0 < duration[-1] <= 600)
                and all(not f['flip'] and not f['x'] and not f['y'] for f in frames)
                and all(keys[key] == 1 for key in sprites), 'unproved KO AIR or SFF linkage')
        tracks.append(dict(action=number, durations=duration, sprites=sprites))
    # 5035, 5060 and 5140 would change AIR, movement or the terminal loop.
    require(not any(a['action'] in (5035, 5060, 5140) for a in ir['actions']),
            'unproved KO transition variant')
    return tracks


def _constants(ir, engine):
    info = ir['sourceInfo']
    cns = info['characterCnsMember']
    def section(title):
        s, = [r for r in ir['otherSections'] if r['file'] == cns and r['title'] == title]
        require(len(s['entries']) == len(dict(s['entries'])), 'duplicate KO constant')
        return dict(s['entries'])

    size = section('size')
    require(not info.get('coordinateScopeError') and not info.get('ikemenversion')
            and info['mugenversion'] == '06,14,2003b'
            and info.get('localcoord', '320').replace(' ', '') in ('320', '320,240')
            and size['xscale'] == size['yscale'] == '1' and size['draw.offset'].replace(' ', '') == '0,0'
            and section('data')['ko.echo'] == '0', 'unproved KO coordinates, version or echo')
    require(not any(k.startswith('ground.gethit.ko.') for k in section('velocity'))
            and not any(k.startswith(('air.gethit.', 'down.')) for k in section('movement')),
            'overridden native KO defaults')
    return movement_defaults(engine)


def movement_defaults(engine):
    lines = (engine/'src/char.go').read_text().splitlines()
    def read(n, pattern):
        m = re.fullmatch(pattern, lines[n-1].strip())
        require(m is not None, 'unknown KO default at char.go ' + str(n))
        return [bits(v, {}, 'ko') for v in m.groups()]
    def scalar(n, field):
        return read(n, re.escape(field) + r' = ([-.0-9]+)')[0]
    def vector(n, field):
        return read(n, re.escape(field) + r' = \[\.\.\.\]float32\{([-.0-9]+), ([-.0-9]+)\}')
    require('fall_xvelocity:' in lines[843] and 'math.NaN()' in lines[843],
            'unproved bounce x inheritance')
    return dict(xmul=scalar(486, 'cv.ground.gethit.ko.xmul'),
                add=vector(487, 'cv.ground.gethit.ko.add'),
                ymin=scalar(488, 'cv.ground.gethit.ko.ymin'),
                ground=scalar(543, 'cm.air.gethit.groundlevel'),
                bounceOffset=vector(549, 'cm.down.bounce.offset'),
                bounceAccel=scalar(550, 'cm.down.bounce.yaccel'),
                bounceGround=scalar(551, 'cm.down.bounce.groundlevel'),
                threshold=scalar(553, 'cm.down.friction_threshold'),
                fallY=read(845, r'fall_yvelocity:\s+([-.0-9]+) / originLs,')[0])


def _program(common, library, *, living_only=False):
    # Only the pinned public functions and effective headers can be lowered
    # into this typed fatal path. An authored override invalidates the program.
    lines = common.text.splitlines()
    bodies = []
    for number in BODIES:
        if living_only and number == 5150:
            continue
        require(number in library['selected'], 'shadowed KO body')
        start = library['declarations'][str(number)]
        header = lines[start-1]
        m = re.fullmatch(r'\[StateDef (\d+); type: ([SAL]); movetype: H; physics: N;([^\]]*)\]', header)
        require(m and int(m[1]) == number, 'unproved KO header')
        bodies.append(dict(state=number, line=start, posture=m[2], move='H', physics='N'))
    def fields(n, pattern):
        match = re.fullmatch(pattern, lines[n-1].strip())
        require(match, 'unexpected common KO site ' + str(n))
        return match.groups()
    def scale(n):
        value, = fields(n, r'velMul\{x: ([.0-9]+)\}')
        return bits(value, {}, 'velmul')
    def feedback(n):
        payload, = fields(n, r'forceFeedback\{(.+)\}')
        d = dict(pair.strip().split(': ') for pair in payload.split(';'))
        return dict(line=n, time=int(d['time']), waveform=d['waveform'],
                    amplitude=[bits(v.strip(), {}, 'ampl') for v in d['ampl'].split(',')])
    # Legacy GameMakeAnim and PlaySnd share the two speed thresholds.
    base, low, high = fields(723, r'value: (\d+) \+ \(\$vely > (\d+)\) \+ \(\$vely > (\d+)\);')
    under, = fields(725, r'under: \$vely <= (\d+);')
    group, a, b = fields(736, r'playSnd\{value: F(\d+), \(\$vely > const240p\((\d+)\)\) \+ \(\$vely > const240p\((\d+)\)\)\}')
    require((a, b, under) == (low, high, high) and scale(826) == scale(873),
            'unproved KO effect or friction branch')
    return dict(bodies=bodies, landing=scale(753), friction=scale(826),
                feedback=[feedback(n) for n in (508, 767, 834)],
                impact=dict(animation=int(base), sound=int(group), low=int(low), high=int(high),
                            animationLine=722, soundLine=736))


def compile_knockout(archives: Path, engine: Path) -> dict:
    engine = Path(engine).resolve()
    for name, pin in ENGINE.items():
        p = engine/name
        require(p.resolve().is_relative_to(engine) and sha256(p.read_bytes()).hexdigest() == pin,
                'unverified KO engine ' + name)
    def archive(pin):
        path, = [p for p in Path(archives).glob('*.zip') if sha256(p.read_bytes()).hexdigest() == pin]
        return path
    peer = archive(TARGET)
    source, air, missing, prov = archive_inputs(peer, ikemen_root=engine)
    require(not missing and prov['zipSha256'] == TARGET
            and source.native_common.collision_system_source == ENGINE['src/system.go'],
            'unproved KO receiver or collision engine')
    ir = build_ir(source, air)
    library = compile_library(source, air, ir, standing_only=True)
    resources = identity(peer, prov, {(11, 0)})
    return dict(scope='public-lethal-standing-hit-v1', engine=ENGINE, common=FILE, resources=resources,
                attack=_receipt(archive(PACKS['CloneZero2000'])), constants=_constants(ir, engine),
                program=_program(source.native_common, library), animations=_tracks(peer, resources, ir),
                dependencyClosed=False, finalLinked=False)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    for key in ('archives', 'engine', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    args = parser.parse_args()
    require(not args.out.resolve().is_relative_to(ROOT), 'private output must stay outside worktree')
    wire = encode(compile_knockout(args.archives, args.engine))
    args.out.parent.mkdir(exist_ok=True, parents=True)
    with args.out.open('xb') as output:
        output.write(wire)
    print('knockout', sha256(wire).hexdigest())
