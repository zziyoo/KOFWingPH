"""Run the real five-character and control scenarios. Raw data stays under build/."""
import argparse
import gzip
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys
import zipfile

from instrument import BINARY, CREATE_FLAGS, HERE, PIN, private, sha
sys.path.insert(0, str(HERE.parent / 'five_case'))
from prepare import inventory, read, verify

FIXTURE = HERE / 'fixture'
LABELS = dict(zip('TZKRD', [item[0] for item in inventory()], strict=True))
LABELS['F'] = 'Clock'
SEED = 191702
BOUNDARIES = dict(T=43, Z=52, K=45, R=49, D=48)
ALIASES = {'common1.cns.zss': 'BASE', 'action.zss': 'ACTION', 'score.zss': 'SCORE',
           'tag.zss': 'TAG', 'dizzy.zss': 'DIZZY', 'guardbreak.zss': 'GUARD',
           'training.zss': 'TRAIN', 'functions.zss': 'FUNC', 'system.zss': 'SYSTEM',
           'demo.zss': 'DEMO', 'peer.cns': 'PEER', 'peer.cmd': 'PEERCMD'}


def plans():
    cases = {}

    def trial(name, *events, gap=32, pal=1, stop=88, rounds=1):
        if name in cases or not 0 < gap <= 150:
            raise ValueError(name)
        keys = []
        for side, lo, hi, buttons in events:
            if not 0 <= lo <= hi or (rounds == 1 and hi > stop) or not set(buttons) <= set('UDLRabcxyzsdwm'):
                raise ValueError(name)
            keys.append(dict(Side=side, From=lo, To=hi, Keys=buttons))
        cases[name] = dict(Keys=keys, Seed=SEED, Stop=stop, Round=rounds, Gap=gap, Pal=pal)

    trial('F-order', (1, 8, 8, 'a'), (1, 15, 15, 'xy'), (1, 18, 18, 'z'), (1, 32, 32, 'y'), stop=44)
    trial('F-control', (1, 8, 8, 'a'), (1, 15, 15, 'xy'), (1, 18, 18, 'z'), (1, 32, 32, 'y'),
          gap=110, stop=44)
    trial('F-clock', (2, 8, 8, 'b'), (2, 22, 22, 'c'), (1, 36, 36, 'x'), stop=62)
    trial('F-allow', (1, 8, 8, 'b'), stop=25)
    trial('F-foreign', (2, 8, 8, 'y'), (1, 11, 11, 'x'), (1, 22, 22, 'x'), stop=48)
    trial('F-own', (2, 8, 8, 'x'), (1, 11, 11, 'x'), (1, 22, 22, 'x'), stop=48)
    trial('Z-foreign', (2, 8, 8, 'y'), (1, 11, 11, 'x'), (1, 22, 22, 'x'), stop=60)
    trial('F-round', (1, 8, 8, 'x'), (2, 40, 40, 'z'), stop=45, rounds=2)

    for key in 'TZKRD':
        trial(key + '-near', (1, 8, 8, 'x'))
        trial(key + '-far', (1, 8, 8, 'x'), gap=110)
        trial(key + '-idle', stop=45)
        trial(key + '-pause', (2, 8, 8, 'b'), (1, 10, 10, 'x'), (2, 30, 30, 'c'), (1, 36, 36, 'x'))
        trial(key + '-late', (2, 8, 8, 'b'), (1, 14, 14, 'x'))
        trial(key + '-hurt', (2, 8, 8, 'x'), (1, 11, 11, 'x'))
    for key in 'TZRD':
        trial(key + '-start', (1, 8, 8, 's'), stop=240)
    for key in 'TZD':
        trial(key + '-stop', (1, 8, 9, 'R'), (1, 12, 17, 'R'), gap=110)
        trial(key + '-walk', (1, 8, 17, 'R'), gap=110)
    trial('T-down', (1, 8, 14, 'D'))
    for button in 'yab':
        trial('T-' + button, (1, 8, 8, button))
    trial('T-long-a', (1, 8, 8, 'a'), gap=110)
    for button in 'xya':
        trial('T-low-' + button, (1, 6, 18, 'D'), (1, 8, 8, button))
    for button in 'xa':
        trial('T-air-' + button, (1, 8, 13, 'U'), (1, 19, 19, button), gap=110, stop=115)
    trial('K-mode', (1, 8, 28, 'ay'), pal=7, stop=125)
    trial('K-default', (1, 8, 28, 'ay'), stop=125)
    trial('K-single', (1, 8, 28, 'a'), pal=7)
    trial('K-full', (1, 8, 410, 'ay'), pal=7, stop=455)
    trial('K-max', (1, 8, 545, 'ay'), pal=7, stop=620)
    trial('T-short', (1, 8, 8, 'U'), (1, 19, 19, 'x'), gap=110, stop=100)
    trial('T-hold', (1, 6, 52, 'D'), (1, 8, 8, 'x'))
    trial('T-far-y', (1, 8, 8, 'y'), gap=110)
    trial('T-far-b', (1, 8, 8, 'b'), gap=110)
    trial('T-empty-jump', (1, 8, 13, 'U'), gap=110)
    trial('T-dash', (1, 8, 9, 'R'), (1, 12, 17, 'R'), gap=110, pal=4)
    trial('T-intercept', (1, 8, 8, 'x'), (1, 31, 31, 'y'))
    trial('T-buffer', (1, 8, 8, 'x'), (1, 30, 30, 'y'))
    trial('T-early', (1, 8, 8, 'x'), (1, 22, 22, 'y'))
    trial('T-repeat', (1, 8, 8, 'x'), (1, 27, 27, 'x'))
    trial('T-repeat-prev', (1, 8, 8, 'x'), (1, 25, 25, 'x'))
    trial('T-repeat-edge', (1, 8, 8, 'x'), (1, 26, 26, 'x'))
    trial('D-repeat9', (1, 8, 8, 'x'), (1, 17, 17, 'x'), gap=110)
    trial('D-repeat10', (1, 8, 8, 'x'), (1, 18, 18, 'x'), gap=110)
    for key, limit in BOUNDARIES.items():
        trial(key + '-inside', (1, 8, 8, 'x'), gap=limit)
        trial(key + '-outside', (1, 8, 8, 'x'), gap=limit + 1)
    for key, opener, follow, tick in [('Z', 'x', 'Rx', 15), ('K', 'a', 'Dx', 16),
                                      ('R', 'x', 'x', 15), ('D', 'x', 'x', 15)]:
        for gap, suffix in [(32, 'cancel'), (110, 'miss')]:
            trial(key + '-' + suffix, (1, 6, 9, 'D'), (1, 8, 8, opener),
                  (1, tick, tick, follow), gap=gap, stop=115)
        trial(key + '-low', (1, 6, 9, 'D'), (1, 8, 8, opener))
    trial('Z-forward', (1, 15, 15, 'Rx'))
    trial('Z-guard', (1, 6, 9, 'D'), (1, 8, 8, 'x'), (1, 15, 15, 'Rx'), (2, 5, 45, 'R'))
    for key in 'TZKRD':
        hits = [(2, t, t, 'z') for t in range(60, 600, 54)]
        trial(key + '-round', (1, 8, 8, 'x'), *hits, pal=7 if key == 'K' else 1, rounds=2, stop=18)
        trial(key + '-reversal', (2, 8, 8, 'x'), (1, 29, 29, 'x'))
        trial(key + '-before', (2, 8, 8, 'x'), (1, 28, 28, 'x'))
    trial('K-contact4', (1, 6, 9, 'D'), (1, 8, 8, 'a'), (1, 12, 12, 'Dx'))
    trial('K-no-contact4', (1, 6, 9, 'D'), (1, 8, 8, 'a'), (1, 12, 12, 'Dx'), gap=110)
    trial('Z-block', (1, 6, 9, 'D'), (1, 8, 8, 'x'), (1, 15, 15, 'Rx'), (2, 4, 26, 'DR'))
    trial('R-block', (1, 6, 9, 'D'), (1, 8, 8, 'x'), (1, 15, 15, 'x'), (2, 4, 28, 'R'))
    trial('Z-link', (1, 8, 8, 'x'), (1, 12, 12, 'Rx'))
    trial('Z-link-block', (1, 8, 8, 'x'), (1, 12, 12, 'Rx'), (2, 4, 26, 'R'))
    trial('Z-link-miss', (1, 8, 8, 'x'), (1, 12, 12, 'Rx'), gap=110)
    trial('Z-link-last', (1, 8, 8, 'x'), (1, 14, 14, 'Rx'))
    trial('Z-link-late', (1, 8, 8, 'x'), (1, 15, 15, 'Rx'))
    for gap, suffix in [(32, 'hit'), (110, 'miss')]:
        trial('Z-window-' + suffix, (1, 6, 9, 'D'), (1, 8, 8, 'x'), (1, 12, 12, 'Rx'), gap=gap)
    for gap, suffix in [(49, 'edge'), (50, 'over')]:
        trial('R-low-' + suffix, (1, 6, 9, 'D'), (1, 8, 8, 'x'), (1, 15, 15, 'x'), gap=gap)
    trial('K-low-x', (1, 6, 9, 'D'), (1, 8, 8, 'x'))
    trial('K-flat-a', (1, 8, 8, 'a'))
    for key in 'KD':
        trial(key + '-down', (1, 8, 24, 'D'))
        trial(key + '-air', (1, 8, 13, 'U'), gap=110, stop=110)
    return cases


def fixed_text(name):
    return (FIXTURE / name).read_text(encoding='ascii')


def write_bytes(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open('xb') as stream:
        stream.write(data)


def stage_case(engine, label, path, digest, def_sha, record):
    definition, count = verify(path, record, def_sha)
    inputs = {}
    aliases = dict(ALIASES)
    with zipfile.ZipFile(path, metadata_encoding='gb18030' if record else None) as archive:
        root, = [PurePosixPath(i.filename).parent for i in archive.infolist()
                 if i.filename.lower().endswith('.def')]
        files = {info.filename.lower(): info for info in archive.infolist() if not info.is_dir()}
        raw = archive.read(files[(root / definition).as_posix().lower()])
        roles = [('DEF', definition)]
        section = ''
        for line in raw.decode('latin1').split('\n'):
            code = line.partition(';')[0].strip()
            if code.startswith('['):
                section = code.lower()
            elif section == '[files]' and '=' in code:
                role, value = code.split('=', 1)
                role = role.strip().upper()
                if re.fullmatch(r'(?:ST(?:\d*|COMMON)|CMD|CNS|ANIM|PAL\d+|SPRITE|SOUND)', role):
                    roles.append((role, value.strip().strip('"').replace('\\', '/')))
        # Preserve references exactly. Use the first ST role for identical files.
        roles.sort(key=lambda pair: pair[0] == 'CNS')
        copied = {}
        for role, name in roles:
            target = PurePosixPath(name)
            if target.is_absolute() or '..' in target.parts or ':' in name:
                raise ValueError('unsafe member path')
            member = (root / target).as_posix().lower()
            if member not in files and role == 'STCOMMON' and name.lower() == 'common1.cns':
                continue
            if member not in copied:
                destination = engine / 'chars' / label / name
                write_bytes(destination, archive.read(files[member]))
                copied[member] = name
                if role.startswith('ST') or role == 'CMD':
                    aliases[target.name.lower()] = role
            inputs[role] = copied[member]
    return dict(entry=f'{label}/{definition}', aliases=aliases, inputs=inputs, members=count,
                archive=digest, definition=def_sha)


def stage(directory, engine):
    zips = {sha(path): path for path in directory.iterdir()
            if path.suffix.lower() == '.zip' and not path.is_symlink() and path.is_file()}
    sources = {}
    for label, digest, def_sha, profile, record in inventory():
        sources[label] = stage_case(engine, label, zips[digest], digest, def_sha, record)
    for name in ['clock.cmd', 'clock.cns', 'clock.def', 'peer.cmd', 'peer.cns', 'peer.def', 'contact.air']:
        write_bytes(engine / 'chars' / 'control' / name, fixed_text(name).encode('ascii'))
    for name in ['round.def', 'blank.def']:
        write_bytes(engine / 'data' / name, fixed_text(name).encode('ascii'))
    sources['Clock'] = dict(entry='control/clock.def',
                            aliases={**ALIASES, 'clock.cns': 'ST', 'clock.cmd': 'CMD'},
                            inputs={'ST': 'clock.cns', 'CMD': 'clock.cmd'})
    write_bytes(engine / 'local.json', json.dumps(sources, indent=2).encode('ascii'))
    return sources


def frames(trace):
    with gzip.open(trace, 'rb') as stream:
        meta = json.loads(next(stream))
        for line in stream:
            before = json.loads(line)
            after = json.loads(next(stream))
            if before['begin'] != after['end']:
                raise ValueError('unpaired character frame')
            before['pre'] = before.pop('events')
            before.update(after)
            yield meta, before


def run(engine, output, name, plan, source):
    folder = output / name
    folder.mkdir(parents=True, exist_ok=False)
    config = folder / 'probe.ini'
    trace = folder / 'trace.ndjson.gz'
    scenario = folder / 'plan.json'
    spec = dict(plan, Aliases=source['aliases'])
    stage_path = f"stages/gap{plan['Gap']}.def"
    geometry = fixed_text('empty.def.in').format(right=plan['Gap'] - 60).encode('ascii')
    if not (engine / stage_path).exists():
        write_bytes(engine / stage_path, geometry)
    if (engine / stage_path).read_bytes() != geometry:
        raise ValueError('unexpected stage contents')
    write_bytes(scenario, json.dumps(spec, indent=2).encode('ascii'))
    write_bytes(config, fixed_text('probe.ini').encode('ascii'))
    command = [engine / BINARY, '-p1', source['entry'], '-p1.color', str(plan['Pal']),
               '-p2', 'control/peer.def', '-p2.color', '1', '-fight', 'data/round.def', '-config', str(config),
               '-s', stage_path, '-time', '99', '-rounds', str(plan['Round']),
               '-windowed', '-nojoy', '-nosound']
    env = dict(os.environ, ROOT_PLAN=str(scenario), ROOT_TRACE=str(trace), SDL_AUDIODRIVER='dummy')
    env['PATH'] = str(engine / 'lib') + os.pathsep + env['PATH']
    with (folder / 'console.log').open('wb') as log:
        subprocess.run(command, cwd=engine, env=env, stdout=log, stderr=subprocess.STDOUT,
                       timeout=180, creationflags=CREATE_FLAGS, check=True)
    path = []
    for meta, row in frames(trace):
        if row['t'] >= 0 and (not path or path[-1] != row['p1'][0]):
            path.append(row['p1'][0])
    if (row['round'], row['t']) != (plan['Round'], plan['Stop']) or meta['controller'] < 0:
        raise ValueError(f'{name}: incomplete human input trial')
    print(name, row['end'] + 1, meta['pal'], path, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--engine', required=True, type=Path)
    parser.add_argument('--archives', type=Path, help='stage verified inputs once on a fresh engine')
    parser.add_argument('--out', required=True, type=Path)
    parser.add_argument('--only', nargs='+', choices=list(plans()))
    args = parser.parse_args()
    engine = private(args.engine)
    output = private(args.out)
    proof = read(engine / 'fingerprint.json')
    if proof['pin'] != PIN or proof['binary'] != sha(engine / BINARY):
        raise ValueError('engine fingerprint mismatch')
    sources = stage(args.archives, engine) if args.archives else read(engine / 'local.json')
    cases = plans()
    for name in args.only or cases:
        run(engine, output, name, cases[name], sources[LABELS[name[0]]])


if __name__ == '__main__':
    main()
