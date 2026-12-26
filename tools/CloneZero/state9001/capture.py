"""Replay on the historical stage-9 R19T Windows runtime, without editing it.

python tools/CloneZero/state9001/capture.py --runtime <runtime> --raw <clone-zero-2000>
python tools/CloneZero/state9001/capture.py --reuse

The first command expects the existing probe DLLs on PATH (or native_probe.DLL_DIR)
and the unmodified local package. The second verifies the saved build/state9001
files including the fixture console channel. Neither command updates the baseline.
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import fixture
from gate import CONTACT, DOC, HELPER, ROOT, SCHEMA, digest, validate

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import native_compare as native
import native_probe

OUT = native.ROOT / 'build/state9001'
FLAGS = ['-time', '99', '-rounds', '1', '-windowed', '-nojoy', '-nosound', '-speedtest']


def prepare(source, raw, scratch):
    pins = json.loads((native.ROOT / 'docs/clone-zero-import/native-probe.json').read_text(encoding='utf8'))['gate']
    native.RAW = raw
    native.RUNTIME_CHAR = source / 'chars/clonezero'
    native.verify_runtime_source()
    hashes = dict(engineHash=native.sha256_file(source / 'Ikemen_GO.exe'),
                  probeSourceHash=native.sha256_file(source / 'src/r19t_probe.go'),
                  rawSourceHash=native.raw_source_hash())
    if any(pins[k] != v for k, v in hashes.items()):
        raise ValueError('wrong runtime, instrumentation or raw package')
    # Include the AI file and assets as well as the script set checked above.
    package = next(raw.iterdir())
    for file in native.RUNTIME_CHAR.rglob('*'):
        if file.is_file():
            src = package / file.relative_to(native.RUNTIME_CHAR)
            if native.sha256_file(src) != native.sha256_file(file):
                raise ValueError('package mismatch at ' + file.name)

    for folder in ('data', 'external', 'font', 'sound', 'video', 'chars/kfm', 'chars/clonezero'):
        shutil.copytree(source / folder, scratch / folder)
    for file in ('save/config.ini', 'stages/kfm.def', 'stages/kfm.sff', 'Ikemen_GO.exe'):
        (scratch / file).parent.mkdir(exist_ok=True)
        shutil.copyfile(source / file, scratch / file)
    if native.sha256_file(scratch / 'Ikemen_GO.exe') != hashes['engineHash']:
        raise ValueError('runtime changed during copy')
    config = scratch / 'save/config.ini'
    values = {b'WindowWidth': b'320', b'WindowHeight': b'180', b'VSync': b'0'}
    config.write_bytes(re.sub(rb'(?m)^(WindowWidth|WindowHeight|VSync) +\= \d+',
                              lambda m: m[1] + b' = ' + values[m[1]], config.read_bytes()))
    native.RUNTIME = scratch
    stage, hashes['stageSha256'] = native.ensure_stage(-110, 110, wide=True, no_screen_wall=True)
    char = scratch / 'chars/kfm'
    (char / 'fixture.def').write_bytes(fixture.windows_bytes(fixture.DEFINITION))
    (char / 'fixture.cmd').write_bytes(fixture.windows_bytes(fixture.COMMAND))
    (char / 'fixture.air').write_bytes((char / 'kfm.air').read_bytes() + fixture.ANIM.encode())
    hashes['dependencies'] = {path: native.sha256_file(scratch / path) for path in
                              ('save/config.ini', 'chars/kfm/kfm.cns', 'chars/kfm/fixture.air',
                               'chars/kfm/fixture.def', 'chars/kfm/fixture.cmd')}
    return stage, hashes


def run(scratch, stage, payload, mode, seat):
    name = payload['name']
    print('running', name, flush=True)
    cns = scratch / 'chars/kfm/fixture.cns'
    cns.write_bytes(fixture.windows_bytes(fixture.states(mode)))
    path = OUT / name
    path.mkdir(parents=True, exist_ok=True)
    trace = path / 'trace.ndjson'
    trace.unlink(missing_ok=True)
    scenario = path / 'scenario.json'
    scenario.write_text(json.dumps(payload), encoding='utf8')
    env = dict(os.environ, R19T_TRACE=str(trace), R19T_SCENARIO=str(scenario))
    env['PATH'] = native_probe.DLL_DIR + os.pathsep + env['PATH']
    pair = [native.P1, 'kfm/fixture.def']
    if seat == 2:
        pair.reverse()
    args = [str(scratch / 'Ikemen_GO.exe'), '-p1', pair[0], '-p2', pair[1], '-s', stage, *FLAGS]
    with (path / 'stdout.log').open('wb') as out, (path / 'stderr.log').open('wb') as err:
        subprocess.run(args, cwd=scratch, env=env, stdout=out, stderr=err, timeout=600, check=True)
    return native.sha256_file(cns)


def observations(path):
    # These are fixture -2 samples, taken in actionRun before the fixture attacks.
    # Never pass arbitrary console text, resource paths or warnings into the trace.
    ticks = {}
    lines = [line for line in path.read_bytes().splitlines() if line.startswith(b'CZ9 ')]
    for line in lines:
        _, tag, clock, *values = line.decode('ascii').split()
        t = int(clock) - 1
        data = [float(x) if '.' in x else int(x) for x in values]
        if tag == 'roots':
            if t != len(ticks):
                raise ValueError('fixture clock discontinuity')
            ticks[t] = dict(roots=data, helper=[], shots=[])
        elif tag == 'helper' and not ticks[t]['helper']:
            ticks[t]['helper'] = data
        elif tag in ('in', 'out'):
            # Owner is the actual ID of the character whose NumProj and ProjVar
            # were queried. Keep team side and facing independent of that ID.
            owner = ticks[t]['roots'][1 if tag == 'in' else 2]
            ticks[t]['shots'].append([owner, *data])
        else:
            raise ValueError('unexpected observation')
    return ticks, native.sha256_bytes(b'\n'.join(lines))


def project(mode, seat):
    payload = fixture.scenario(mode, seat)
    name = payload['name']
    path = OUT / name
    rows, gate = native.gate_trace(name, path / 'trace.ndjson', path / 'stderr.log',
                                   path / 'scenario.json', payload)
    if gate['errors']:
        raise ValueError((name, gate['errors']))
    start = gate['done']['rs2FirstFrame']
    if [r['seq'] for r in rows] != list(range(1, len(rows) + 1)):
        raise ValueError('non-contiguous native records')
    obs, observer_digest = observations(path / 'stdout.log')
    if len(obs) != payload['maxFrames'] - start:
        raise ValueError('missing fixture samples')
    frames, events, contacts = [], [], []
    for row in rows:
        t = row['frame'] - start
        if t < 0:
            continue
        if row['rec'] == 'event' and 'actor' in row:
            a = row['actor']
            kind = row['kind']
            if kind == 'helper_create':
                h = row['helper']
                events.append([t, kind, a['id'], h['id'], h['st'], h['parentId']])
            elif kind == 'state_change':
                events.append([t, kind, a['id'], row['from'], row['to']])
            elif kind == 'destroyself_call':
                events.append([t, kind, a['id'], a['st'], a['tm'], row['accepted'], row['self']])
            elif kind == 'char_remove':
                events.append([t, kind, a['id'], a['st']])
            elif kind == 'hitby_apply' and a['st'] in (9000, 9001):
                events.append([t, kind, a['id'], row['attr'], row['not'], row['applied']])
        if row['rec'] != 'trace':
            continue
        if row['phase'] == 'after-collision':
            for a in row['actors']:
                if a['ghd'] or a['st'] == 8101:
                    contacts.append([t, *[a[k] for k in CONTACT]])
        if row['phase'] != 'before-command':
            continue
        if row['roundState'] != 2 or row['tickCount'] != row['frame']:
            raise ValueError('round or tick drift')
        roots = {a['p']: a for a in row['actors'] if a['role'] == 'root'}
        helpers = [[a[k] for k in HELPER] for a in row['actors']
                   if a['role'] == 'helper' and a['st'] != 8000]
        o = obs[t]
        frames.append([t, row['inj']['p1'], row['inj']['p2'], row['pausetime'],
                       *[[roots[p][k] for k in ROOT] for p in (seat, 3 - seat)],
                       helpers, o['roots'], o['helper'], o['shots']])
    meta = json.loads((path / 'meta.json').read_text(encoding='utf8'))
    return dict(scenario=payload, rs2=start, traceSha256=gate['traceSha256'],
                observerSha256=observer_digest,
                fixtureSha256=meta.pop('fixtureSha256'), events=events, contacts=contacts,
                frames=frames), meta


def bundle():
    cases = {}
    runtime = None
    for mode in fixture.MODES:
        for seat in (1, 2):
            case, meta = project(mode, seat)
            if runtime is not None and meta != runtime:
                raise ValueError('mixed runtime evidence')
            runtime = meta
            cases[case['scenario']['name']] = case
    runtime['fixtureAnimSha256'] = native.sha256_bytes(fixture.ANIM.encode('ascii'))
    return dict(runtime=runtime, schema=SCHEMA, cases=cases)


def serialize(data):
    # One row per logical tick for readable diffs.
    def compact(value):
        return json.dumps(value, separators=(',', ':'), allow_nan=False)

    lines = ['{', ' "runtime": ' + compact(data['runtime']) + ',', ' "schema": {']
    schema = [f'  "{key}": ' + compact(value) for key, value in data['schema'].items()]
    lines.extend([',\n'.join(schema), ' },', ' "cases": {'])
    for name, case in data['cases'].items():
        lines.append(f'  "{name}": {{')
        for k, v in case.items():
            if k == 'frames':
                lines.append('   "frames": [')
                lines.append(',\n'.join('    ' + compact(frame) for frame in v))
                lines.append('   ]')
            else:
                lines.append(f'   "{k}": {compact(v)},')
        lines.append('  },')
    lines[-1] = '  }'
    return '\n'.join(lines + [' }', '}', ''])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--runtime', type=Path, default=native.RUNTIME)
    parser.add_argument('--raw', type=Path, default=native.RAW)
    parser.add_argument('--reuse', action='store_true', help='revalidate saved local raw captures')
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if not args.reuse:
        with tempfile.TemporaryDirectory(dir=OUT) as temp:
            scratch = Path(temp)
            stage, meta = prepare(args.runtime.resolve(), args.raw.resolve(), scratch)
            for mode in fixture.MODES:
                for seat in (1, 2):
                    payload = fixture.scenario(mode, seat)
                    sha = run(scratch, stage, payload, mode, seat)
                    path = OUT / payload['name']
                    (path / 'meta.json').write_text(json.dumps(dict(meta, fixtureSha256=sha)))
                    project(mode, seat)

    data = bundle()
    candidate = OUT / DOC.name
    candidate.write_text(serialize(data), encoding='utf8', newline='\n')
    validate(data)
    if json.loads(candidate.read_text(encoding='utf8')) != json.loads(DOC.read_text(encoding='utf8')):
        raise ValueError('different from committed trace')
    print('9001 native replay verified', digest(data))


if __name__ == '__main__':
    main()
