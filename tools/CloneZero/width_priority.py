"""Prepare the pinned Ikemen checkout or collect isolated width/priority trials on Windows."""
from __future__ import annotations

import argparse
import json
import os
import subprocess
from pathlib import Path

import defence_native as dn
import duel_control
import native_compare as nc
from defence_evidence import PROBE, require


PATCH_HASH = '85000e8bdae858c9bb26488495be8a581641f40631836a368c9844152df2a0da'
OBSERVED = {
    **dn.OBSERVED,
    'bytecode.go': 'dc76e13dd2c3f3a9d4f8b8862a05e6c262d364bd010bf00bd6bdba8bc5c788a0',
    'char.go': 'cd11a8e238dcd045f53cee7585b19c6eaf57070416207d064a2113e8324b9729',
    'r19t_probe.go': 'f4ec795a3c90be32e401c893e153b3ebdd9a5acca3f2c663b60dc74f6bc2af08',
}
EXE = 'Ikemen_WP.exe'
OUTPUT = nc.ROOT / 'build/clone-zero-width-priority'


def prepare(root):
    patch = (PROBE / 'width_priority.patch').read_bytes().replace(b'\r\n', b'\n')
    require(nc.sha256_bytes(patch) == PATCH_HASH, 'Unexpected width/priority patch')
    dn.prepare(root)
    subprocess.run(['git', '-c', 'core.autocrlf=false', 'apply', '--unidiff-zero', '-'],
                   cwd=root, input=patch, check=True)
    dn.check_sources(root, OBSERVED)
    print(f'width_priority.patch: {len(OBSERVED)} source hashes verified')


def attack(state, forward, seat):
    if state == 0:
        return []
    if state == 260:
        return [nc.press([forward, 'x'], 5, 2, seat)]
    if state == 265:
        return [nc.press(['down', 'x'], 5, 2, seat), nc.press([forward, 'x'], 10, 2, seat)]
    sequence = {
        1000: [['down'], ['down', forward], [forward], [forward, 'x']],
        1300: [[forward], ['down'], ['down', forward], ['down', forward, 'y']],
        1400: [['down'], ['down', forward], [forward], [forward, 'a']],
    }[state]
    return [nc.press(keys, 5 + i * 2, 2, seat) for i, keys in enumerate(sequence)]


def trial(name, state, other=(), *, x=-25, target=25, seat=0, travel=0, bound=1000, inset=15,
          native=False, frames=232, opener=False, **settings):
    direction = 1 if target > x else -1
    inputs = attack(265 if opener else state, 'right' if direction > 0 else 'left', seat)
    inputs.extend(nc.press(keys.split(), start, length, 1 - seat) for keys, start, length in other)
    spec = {'name': name, 'maxFrames': frames, 'seed': nc.SEED, 'suppressAi': True,
            'inputs': inputs, 'assertInputs': [], 'p1Life': 1500, 'p2Life': 1500}
    stage = {'p1startx': target if seat else x, 'p2startx': x if seat else target,
             'p1facing': -direction if seat else direction, 'p2facing': direction if seat else -direction,
             'boundleft': -travel, 'boundright': travel, 'leftbound': -bound, 'rightbound': bound,
             'screenleft': inset, 'screenright': inset}
    return {'scenario': spec, 'stage': stage, 'zero': seat + 1, 'state': state,
            'control': None if native else settings}


def trials():
    for state, pri, tick in [(260, 6, 24), (265, 5, 32)]:
        prefix = f'p{state}_'
        for side in (0, 1):
            for label, value in [('low', pri - 1), ('tie', pri), ('high', pri + 1)]:
                yield trial(prefix + label + ('_swap' if side else ''), state, [('x', tick, 1)],
                            seat=side, priority=value)
        for trade in ('Miss', 'Dodge'):
            yield trial(prefix + trade.lower(), state, [('x', tick, 1)], priority=pri, trade=trade)
        yield trial(prefix + 'apart', state, [('x', tick, 1)], priority=pri, reach=203)
        yield trial(prefix + 'apart_high', state, [('x', tick, 1)], priority=pri + 1, reach=203)
        yield trial(prefix + 'short', state, [('x', tick, 1)], priority=pri + 1, reach=201)
        for label, reach in [('tips', 202), ('long', 200)]:
            yield trial(prefix + label, state, [('c', tick - 1, 1), ('x', tick, 1)],
                        priority=pri - 1, reach=reach)
        yield trial(prefix + 'veil', state, [('a x', tick, 1)], priority=pri - 1)
        yield trial(prefix + 'immune', state, [('a', tick, 1)])
        yield trial(prefix + 'early', state, [('x', tick - 1, 1)], priority=pri - 1)
        yield trial(prefix + 'late', state, [('x', tick + 1, 1)], priority=pri + 1)
        for offset in (1, 2, 3):
            yield trial(f'{prefix}return{offset}', state, [('c', tick - 1, 1), ('b x', tick + offset, 1)],
                        priority=pri - 1)
        yield trial(prefix + 'stand', state, [('right', tick - 2, 8)])
        yield trial(prefix + 'crouch', state, [('down right', tick - 2, 8)])
        yield trial(prefix + 'double', state, [('x', tick, 1)], priority=pri + 1, second=pri - 1)
        yield trial(prefix + 'cut', state, [('x', tick, 1)], priority=pri - 1, second=pri + 1)
        yield trial(prefix + 'extend', state, [('x', tick - 2, 1)], priority=pri - 1,
                    reach=201, second=pri + 1)
        yield trial(prefix + 'back_attack', state, [('right x', tick, 1)], priority=pri - 1)
        yield trial(prefix + 'native', state, native=True, frames=260)
        yield trial(prefix + 'native_guard', state, [('right', tick - 2, 8)], native=True, frames=260)
        yield trial(f'w{state}_hit', state)
        yield trial(f'w{state}_whiff', state, [('c', tick - 1, 1)])
        for sign, side in [(1, 'r'), (-1, 'l')]:
            yield trial(f'w{state}_wall_{side}', state, x=135 * sign, target=145 * sign, push=False)
            yield trial(f'w{state}_corner_{side}', state, x=105 * sign, target=145 * sign)
            yield trial(f'w{state}_tight_{side}', state, x=130 * sign, target=134 * sign, push=False)
    yield trial('w_idle', 0, x=135, target=145, push=False)
    yield trial('w_map', 260, x=93, target=100, push=False, bound=100)
    for bound in (100, 1000):
        yield trial(f'w_map{bound}', 260, [('b s', 8, 1)], x=93, target=100, push=False, step=14, bound=bound)
    yield trial('w_inset', 260, x=135, target=145, push=False, inset=0)
    yield trial('w_push', 260, [('s', 9, 4)], x=0, target=10, push=False)
    yield trial('w_push_idle', 0, [('s', 9, 4)], x=0, target=10, push=False)
    yield trial('w_overlap', 260, x=0, target=10, push=False)
    yield trial('w_pause', 260, [('y', 9, 1)], x=135, target=145, push=False)
    yield trial('w_super', 260, [('z', 9, 1)], x=135, target=145, push=False)
    yield trial('w_swap', 260, [('b', 9, 1)], x=135, target=145, push=False)
    yield trial('w_turn', 260, [('b', 5, 1)], seat=1, push=False)
    # Same 2A buffer as the 265 path. On a miss the original CMD selects 260.
    yield trial('w260_turn', 260, [('b', 7, 1)], push=False, step=100, opener=True)
    yield trial('w260_cancel', 260, x=-50, target=50, push=False, opener=True)
    yield trial('w265_turn', 265, [('b', 18, 1)], push=False)
    yield trial('w265_swap', 265, [('b', 22, 1)], push=False)
    yield trial('w_interrupt', 260, [('x', 9, 1)])
    yield trial('w_back', 260, x=-145, target=-95)
    yield trial('w_guard', 260, [('right', 22, 12)], x=105, target=145)
    yield trial('w_air', 260, [('up', 3, 6)], x=105, target=145, native=True)
    for distance in (5, 6):
        yield trial(f'w_other{distance}', 260, x=95, target=145 - distance)
    for distance in (4, 5, 6, 19, 20, 21):
        yield trial(f'w_gap{distance}', 260, x=145 - distance, target=145, push=False)
    for state in (0, 260, 265):
        yield trial(f'w{state}_move', state, x=102, target=108, push=False, travel=160)
        yield trial(f'w{state}_move_l', state, x=-102, target=-108, push=False, travel=160)
    for state in (1000, 1300, 1400):
        yield trial(f'w{state}_far', state, x=-95, target=95, frames=350)
        yield trial(f'w{state}_near', state, frames=350)
    yield trial('w1400_mid', 1400, x=-60, target=60, native=True, frames=405)


def stage_data(trial):
    lines = []
    for line in dn.fixture('empty_stage.def').decode('ascii').splitlines():
        key = line.partition(' = ')[0]
        if key in trial['stage']:
            line = f"{key} = {trial['stage'][key]}"
        lines.append(line)
    return ('\n'.join(lines) + '\n').encode('ascii')


def identity(runtime, source):
    dn.check_sources(runtime, OBSERVED)
    commit = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=runtime, text=True).strip()
    require(commit == dn.PINS['upstream']['commit'], 'Unexpected Ikemen commit')
    return {'commit': commit, 'observed': OBSERVED, 'patch': PATCH_HASH,
            'engine': nc.sha256_file(runtime / EXE), 'assetless': True,
            'libraries': {p.name: nc.sha256_file(p) for p in sorted((runtime / 'lib').glob('*.dll'))},
            'character': dn.stage_scripts(runtime, source)}


def run_trial(runtime, case, out):
    spec = case['scenario']
    name = spec['name']
    folder = out / name
    folder.mkdir()
    scenario = folder / f'{name}.scenario.json'
    trace = folder / f'{name}.ndjson'
    stderr = folder / f'{name}.stderr.log'
    scenario.write_text(json.dumps(spec, indent=2), encoding='utf-8')
    config = folder / 'cz.ini'
    dn.stage_file(config, dn.fixture('cz.ini'))
    stage = stage_data(case)
    stage_path = f'stages/wp_{nc.sha256_bytes(stage)[:16]}.def'
    hashes = {'stage': dn.stage_file(runtime / stage_path, stage)}
    seats = [dn.ENTRY, dn.ENTRY]
    if case['control'] is not None:
        files = duel_control.files(case['control'])
        subdir = 'wp_' + nc.sha256_bytes(b''.join(files.values()))[:16]
        for key, data in files.items():
            hashes[key] = dn.stage_file(runtime / 'chars' / subdir / key, data)
        seats[2 - case['zero']] = f'{subdir}/duel.def'
    args = ['-p1', seats[0], '-p2', seats[1], '-fight', 'data/cz_fight.def', '-config', str(config),
            '-s', stage_path, '-time', '99', '-rounds', '1', '-windowed', '-nojoy', '-nosound', '-cz-hidden']
    env = dict(os.environ, R19T_SCENARIO=str(scenario), R19T_TRACE=str(trace), SDL_AUDIODRIVER='dummy')
    env['PATH'] = str(runtime / 'lib') + os.pathsep + env['PATH']
    with stderr.open('wb') as err, (folder / f'{name}.stdout.log').open('wb') as stdout:
        subprocess.run([runtime / EXE, *args], cwd=runtime, env=env, stdout=stdout, stderr=err,
                       timeout=180, check=True, creationflags=subprocess.CREATE_NO_WINDOW)
    rows, gate = nc.gate_trace(name, trace, stderr, scenario, spec)
    require(not gate['errors'], f'{name}: {gate["errors"]}')
    start = next(row for row in rows if row['rec'] == 'start')
    require(start['observation'] == 'cz-width-priority-v1', 'Incorrect observation layer')
    result = {'case': case, 'hashes': hashes, 'trace': gate['traceSha256'], 'rs2': gate['done']['rs2FirstFrame']}
    (folder / 'result.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
    print(name, result['rs2'], result['trace'][:12], flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--prepare', type=Path, metavar='CLEAN_IKEMEN_CHECKOUT')
    mode.add_argument('--plan', action='store_true')
    mode.add_argument('--run', type=Path, metavar='SCRATCH_RUNTIME')
    parser.add_argument('--source', type=Path)
    parser.add_argument('--output', type=Path, default=OUTPUT)
    parser.add_argument('--only', nargs='+', help='trial names')
    args = parser.parse_args()
    if args.prepare:
        prepare(args.prepare.resolve())
        return
    matrix = list(trials())
    if args.only:
        matrix = [t for t in matrix if t['scenario']['name'] in args.only]
        require(len(matrix) == len(set(args.only)), 'Unknown trial name')
    if args.plan:
        print(json.dumps(matrix, indent=2))
        return
    require(args.source, '--run requires the full authorized ZIP via --source')
    runtime = args.run.resolve()
    out = args.output.resolve()
    info = identity(runtime, args.source)
    out.mkdir(parents=True, exist_ok=False)
    (out / 'identity.json').write_text(json.dumps(info, indent=2), encoding='utf-8')
    for item in matrix:
        run_trial(runtime, item, out)


if __name__ == '__main__':
    main()
