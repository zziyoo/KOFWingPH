"""Prepare a disposable Ikemen source checkout, list trials, or collect fresh R19T evidence."""
from __future__ import annotations

import argparse
import csv
import json
import os
import subprocess
import zipfile
from collections import defaultdict
from pathlib import Path

import native_compare as nc
from defence_evidence import PROBE, SOURCE, buttons, controllers, read_json, read_minus_two, require, tiers, verify_package


PINS = read_json(PROBE / 'pinned-source.json')
UPSTREAM = {**PINS['pinnedSourceSha256'],
            'util_desktop.go': 'c6d9c0300860561ed54fa406dd1bd57423cc7bb6c203b005491a7d86457f3350',
            'system_sdl.go': '60884b45e3a09b0a3c3013a4cdcff48c4200d2f00d79c1c5beeb52b0d343101b'}
R19T = {**UPSTREAM, **PINS['patchedSourceSha256']}
OBSERVED = {
    **R19T,
    'bytecode.go': '562e33bc1ba68e02f91f1c7c0fd852f950589a4931233fd709352abeae27edc7',
    'char.go': '0d3212b260e598b76057d37a7e891a149ae3b719c1d387e69635c6a95635fff8',
    'r19t_probe.go': '1811a56811e2a31f2ca642f67cc8039931fa7d3d62de3c599bc8f09433ed9d14',
    'system_sdl.go': '3824de4010079793b5f4849cbde5b709d97c6dbcb3acee0d5ff60225c2469470',
    'util_desktop.go': 'e5037f2ac8a224713b13e3ea97bdcee9b555d2520aab275e4deca4943aac8a4e',
}
CONTROL = 'cz_guard_control/control.def'
CHAR = 'clonezero/Zero2k0Boss.def'
ENTRY = 'cz_scripts/audit.def'
FIXTURES = PROBE / 'guard_control'
OUTPUT = nc.ROOT / 'build/clone-zero-defence'


def check_sources(root, hashes):
    for name, expected in hashes.items():
        path = root / 'src' / name
        require(nc.sha256_file(path) == expected, f'Unexpected SHA-256: {path}')


def prepare(root):
    commit = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=root, text=True).strip()
    require(commit == PINS['upstream']['commit'], f'Unexpected Ikemen commit: {commit}')
    check_sources(root, UPSTREAM)
    for name, digest, options, expected in (
        ('r19t_probe.patch', PINS['patch']['sha256'], [], R19T),
        ('defence_airguard.patch', 'e3d25d9e56e6f3f99065b51f7f6d94fa1d27ebb0e19c9979aa0b9fb61801cf3a',
         ['--unidiff-zero'], OBSERVED),
    ):
        patch = (PROBE / name).read_bytes().replace(b'\r\n', b'\n')
        require(nc.sha256_bytes(patch) == digest, f'Unexpected SHA-256: {name}')
        subprocess.run(['git', '-c', 'core.autocrlf=false', 'apply', *options, '-'],
                       cwd=root, input=patch, check=True)
        check_sources(root, expected)
        print(f'{name}: {len(expected)} source hashes verified')


def trials(rules):
    press = nc.press
    specs = {c['name']: c for c in nc.build_cases()}

    def trial(name, inputs, *, p1=CONTROL, p2=CHAR, life=925, p1_life=1500, x=-30, power=None):
        scenario = {'name': name, 'maxFrames': 240, 'seed': nc.SEED, 'suppressAi': True,
                    'inputs': inputs, 'assertInputs': [], 'p1Life': p1_life, 'p2Life': life}
        return {'scenario': scenario, 'p1': p1, 'p2': p2, 'p2X': x, 'power': power or {}}

    # Mirror matches use the original commands, never a forced state change.
    for name in ('hit_205', 'defense_5a_chain', 'counter_5c_near', 'counter_2c', 'block_215',
                 'hit_600', 'high_jump', 'special260_ko'):
        spec = specs[name]
        yield trial(name, spec['inputs'], p1=CHAR, life=spec['p2Life'] or 925,
                    p1_life=925 if name == 'hit_600' else 1500, x=spec['p2_x'])
    yield trial('hit_600_back', [*specs['hit_600']['inputs'], press(['left'], 17, 12)],
                p1=CHAR, p1_life=925)
    yield trial('guard_cancel_pause', [press(['y']), press(['right'], 10, 12, 1),
                press(['y', 'b'], 14, 2, 1)], p1=CHAR, p1_life=925, power={'2': 1000})
    yield trial('mode_superpause', [press(['x', 'a', 'y']), press(['up'], 10, 8, 1),
                press(['right'], 18, 40, 1)], p1=CHAR, x=70, power={'1': 3000})

    jump = press(['up'], 5, 8, 1)
    back = press(['right'], 13, 36, 1)
    strike = press(['x'], 18, 1)
    yield trial('air_control', [jump, back, strike], p2=CONTROL)
    yield trial('air_neutral', [jump, strike])
    yield trial('air_back', [jump, back, strike])
    yield trial('landing_guard', [jump, back, press(['x'], 44, 1)])
    for name, followup in (('chip_recovered', 17), ('chip_chain', 12)):
        yield trial(name, [press(['right'], 4, 36, 1), press(['x'], 8, 1), press(['x'], followup, 1)])
    yield trial('round_down', [press(['x'], 5, 1), press(['a'], 14, 1)], life=1050)
    yield trial('round_half', [press(['c'], 5, 1)], life=1500)
    yield trial('min_damage', [press(['b'], 5, 1), press(['b'], 14, 1)], life=10)
    yield trial('low_light', [press(['b'], 5, 1), press(['a'], 14, 1)], life=10)
    for delay in (1, 2):
        yield trial(f'cross_{delay}', [press(['x'], 5, 1), press(['a'], 5 + delay, 1)], life=1050)
    for button, kind in (('y', 'pause'), ('z', 'superpause')):
        pause = press([button], 15, 1)
        yield trial('air_control_' + kind, [jump, back, pause, strike], p2=CONTROL)
        yield trial('air_hold_' + kind, [jump, back, pause])
        yield trial('air_contact_' + kind, [jump, back, pause, strike])
        yield trial('hurt_' + kind, [press(['x'], 5, 1), press([button], 8, 1),
                    press(['x'], 20, 1)], life=1050)
        yield trial('hurt_contact_' + kind, [press(['x'], 5, 1), press([button], 8, 1),
                    press(['x'], 11, 1)], life=1050)

    # A 1-point hit reaches the requested Life while in MT_H. A second HitDef
    # measures real damage, including the remaining-life bound near KO.
    values = {0, 1000}
    for _, low, high, _ in tiers(rules):
        if low is not None:
            values.update((low, high))
    for life in sorted(values):
        inputs = [press(['b'], 5, 1)]
        if life:
            inputs.append(press(['x'], 14, 1))
        yield trial(f'edge_{life}', inputs, life=life + 1)


def stage_file(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    if path.exists():
        require(path.read_bytes() == data, f'Refusing to replace {path}')
    else:
        path.write_bytes(data)
    return nc.sha256_bytes(data)


def fixture(name):
    return (FIXTURES / name).read_bytes().replace(b'\r\n', b'\n')


def stage_control(runtime):
    hashes = {}
    for suffix in ('def', 'cmd', 'cns', 'air'):
        name = 'control.' + suffix
        hashes[name] = stage_file(runtime / 'chars/cz_guard_control' / name, fixture(name))
    return hashes


def stage_scripts(runtime, source):
    """Load only original scripts and collision data. The separate DEF has no sprite, sound or palette."""
    info = verify_package(source)
    target = runtime / 'chars/cz_scripts'
    scripts = {}
    with zipfile.ZipFile(source, metadata_encoding='gb18030') as archive:
        for item in read_json(SOURCE)['files']:
            relative = item['path'].split('/', 1)[1]
            if relative in nc.RUNTIME_SCRIPTS or relative == 'BossAI/Zero2k0_AI.txt':
                scripts[relative] = stage_file(target / relative, archive.read(item['path']))
    original = (target / 'Zero2k0Boss.def').read_bytes().splitlines(keepends=True)
    # Only remove the external media references (L16, L18-30). Keep L17 Anim and all state files.
    entry = b''.join(line for n, line in enumerate(original, 1) if n != 16 and not 18 <= n <= 30)
    scripts['audit.def'] = stage_file(runtime / 'chars' / ENTRY, entry)
    info['scripts'] = scripts
    info['entry'] = ENTRY
    info['interface'] = {
        'fight': stage_file(runtime / 'data/cz_fight.def', fixture('fight.def')),
        'fx': stage_file(runtime / 'data/cz_empty_fx.def', fixture('empty_fx.def')),
        'config': nc.sha256_bytes(fixture('cz.ini')),
    }
    return info


def runtime_identity(runtime, engine_root, source):
    check_sources(engine_root, OBSERVED)
    engine_hash = nc.sha256_file(runtime / 'Ikemen_CZ.exe')
    require(engine_hash != PINS['runtimeEngineSha256'], 'Stock R19T cannot observe NoAirGuard')
    info = {'commit': PINS['upstream']['commit'], 'source': OBSERVED, 'engine': engine_hash,
            'control': stage_control(runtime), 'assetless': source is not None}
    if source is not None:
        info['character'] = stage_scripts(runtime, source)
        return info
    char = runtime / 'chars/clonezero'
    files = read_json(SOURCE)['files']
    source_hashes = {}
    for entry in files:
        relative = entry['path'].split('/', 1)[1]
        if relative not in nc.RUNTIME_SCRIPTS and relative not in (
                'BossAI/Zero2k0_AI.txt', 'Zero2k0.sff', 'Zero2k0.snd', 'Zero2k0_01.act', 'Zero2k0_02.act'):
            continue
        require(nc.sha256_file(char / relative) == entry['sha256'], f'Runtime mismatch: {relative}')
        source_hashes[relative] = entry['sha256']
    info['character'] = source_hashes
    return info


def run_trial(runtime, trial, out, assetless):
    spec = trial['scenario']
    name = spec['name']
    folder = out / name
    folder.mkdir()
    scenario = folder / f'{name}.scenario.json'
    trace = folder / f'{name}.ndjson'
    stderr = folder / f'{name}.stderr.log'
    scenario.write_text(json.dumps(spec, indent=2), encoding='utf-8')
    args = []
    for seat in ('p1', 'p2'):
        char = trial[seat]
        args.extend(['-' + seat, ENTRY if assetless and char == CHAR else char])
    if assetless:
        stage = f"stages/cz_audit_{trial['p2X']}.def"
        data = fixture('empty_stage.def').replace(b'p2startx = -30', f"p2startx = {trial['p2X']}".encode())
        stage_hash = stage_file(runtime / stage, data)
        config = folder / 'cz.ini'
        stage_file(config, fixture('cz.ini'))
        args.extend(['-fight', 'data/cz_fight.def', '-config', str(config)])
    else:
        stage, stage_hash = nc.ensure_stage(p2_x=trial['p2X'])
    env = dict(os.environ, R19T_SCENARIO=str(scenario), R19T_TRACE=str(trace), SDL_AUDIODRIVER='dummy')
    args.extend(['-s', stage, '-time', '99', '-rounds', '1', '-windowed', '-nojoy', '-nosound', '-cz-hidden'])
    for player, power in trial['power'].items():
        args.extend([f'-p{player}.power', str(power)])
    with stderr.open('wb') as err, (folder / f'{name}.stdout.log').open('wb') as stdout:
        subprocess.run([runtime / 'Ikemen_CZ.exe', *args], cwd=runtime, env=env,
                       stdout=stdout, stderr=err, timeout=180, check=True,
                       creationflags=subprocess.CREATE_NO_WINDOW)
    rows, gate = nc.gate_trace(name, trace, stderr, scenario, spec)
    require(not gate['errors'], f'{name}: {gate["errors"]}')
    start = next(row for row in rows if row['rec'] == 'start')
    require(start.get('observation') == 'cz-defence-airguard-v1', 'Missing observation hooks')
    frames = list(frame_rows(rows, gate['done']['rs2FirstFrame'], spec))
    with (folder / 'frames.csv').open('w', encoding='utf-8', newline='') as handle:
        writer = csv.DictWriter(handle, fieldnames=list(frames[0]), lineterminator='\n')
        writer.writeheader()
        writer.writerows(frames)
    return {'args': args, 'stageSha256': stage_hash, 'scenario': spec, 'traceSha256': gate['traceSha256'],
            'rs2': gate['done']['rs2FirstFrame'], 'missing': missing_coverage(name, frames)}


def frame_rows(rows, first, spec, *, include_opening=False):
    phases = defaultdict(dict)
    events = defaultdict(list)
    for row in rows:
        if row['frame'] < first and not (include_opening and row['frame'] in (0, 1)):
            continue
        if row['rec'] == 'trace' and row['phase'] in ('before-command', 'after-prepare', 'after-charUpdate', 'end'):
            for actor in row['actors']:
                if actor['role'] == 'root':
                    phases[row['frame'], actor['p']][row['phase']] = actor
            if row['phase'] == 'before-command':
                phases[row['frame'], 0] = row
        elif row['rec'] == 'event' and row['kind'].startswith('cz_') and row['actor']['role'] == 'root':
            events[row['frame'], row['actor']['p'], row['kind']].append(row)
    for frame in sorted(f for f, p in phases if p == 0):
        tick = phases[frame, 0]
        for player in (1, 2):
            r = phases[frame, player]
            before = r['before-command']
            updated = r['after-charUpdate']
            end = r['end']
            rel = frame - first
            buttons_seen = [e['buttons'] for e in events[frame, player, 'cz_input']]
            expected = ''.join(buttons(spec['inputs'], player - 1, rel))
            require(buttons_seen == [expected], f'Input sampling mismatch at {rel} P{player}: {buttons_seen}')
            check, = events[frame, player, 'cz_guard_check']
            actor = check['actor']
            contacts = events[frame, player, 'cz_contact']
            defence = events[frame, player, 'cz_defence_write']
            payments = events[frame, player, 'cz_life']
            require(len(contacts) <= 1, f'Multiple contacts at {rel} P{player}, inspect raw events')
            hit = contacts[0] if contacts else {}
            yield {
                'rel': rel, 'frame': frame, 'p': player, 'input': buttons_seen[0] or '-',
                'pause': tick['pausetime'], 'super': tick['supertime'], 'frozen': actor['pz'],
                'hp': before['hp'], 'sh': before['sh'], 'pm': before['pm'], 'sm': before['sm'],
                'st': actor['st'], 'tm': actor['tm'], 'stt': actor['stt'], 'mt': actor['mt'],
                'y': actor['y'], 'facing': actor['f'],
                'ctrl': actor['ctrl'], 'back': actor.get('back'), 'auto': actor['auto'],
                'nagBefore': before['nag'], 'nagPrepared': r['after-prepare']['nag'],
                'resets': len(events[frame, player, 'cz_air_reset']),
                'airWrites': '|'.join(f"{e['minus']}:{int(e['enabled'])}" for e in events[frame, player, 'cz_air_write']),
                'nag': actor['nag'], 'guard': actor['guard'], 'guardUpdated': updated['guard'],
                'life': before['lf'], 'lifeEnd': end['lf'], 'stEnd': end['st'],
                'paid': sum(e['before'] - e['after'] for e in payments) if payments else None,
                'defWrites': '|'.join(f"{e['minus']}:{e['value']:.6g}" for e in defence),
                'mulType': defence[-1]['mulType'] if defence else None,
                'cd': updated['cdFull'], 'fd': updated['fdFull'], 'onHit': updated['delay'],
                'fallDef': updated['fallDef'], 'superDef': updated['superDef'],
                'guardA': hit.get('guardA'), 'unguardable': hit.get('unguardable'),
                'canGuard': hit.get('canGuard'), 'result': hit.get('result'),
                'raw': hit.get('guardDamage' if hit.get('result') == 2 else 'hitDamage'),
                'attack': hit.get('attack'), 'kill': hit.get('kill'), 'bounded': hit.get('bounded'),
                'damage': hit.get('delta'), 'fdAtContact': hit.get('actor', {}).get('fdFull'),
            }


def missing_coverage(name, frames):
    """Require actual exposure. Never count a missed attack or an untriggered pause as evidence."""
    target = [r for r in frames if r['p'] == 2]
    hits = [r for r in target if r['result']]
    missing = []
    if not name.startswith('air_control'):
        if not any('-2:1' in r['airWrites'] for r in target):
            missing.append('No State -2 NoAirGuard write')
        if not any('-2:' in r['defWrites'] for r in target):
            missing.append('No State -2 DefenceMulSet write')
    if name.endswith('pause'):
        timer = 'super' if name.endswith('superpause') else 'pause'
        seat = 1 if name == 'guard_cancel_pause' else 2
        frozen = [r for r in frames if r['p'] == seat and r[timer] > 0 and r['frozen']]
        if not frozen or not any(r['p'] == seat and r['rel'] > frozen[-1]['rel'] and not r['frozen'] for r in frames):
            missing.append('Freeze or release missing')
        if name.startswith('hurt_') and not any(r['mt'] == 'H' for r in frozen):
            missing.append('No freeze in hit state')
        if ('_contact_' in name or name.startswith('air_control_')) and not any(r in frozen for r in hits):
            missing.append('No collision during freeze')
        if name.startswith('air_hold_') and not any(r['stt'] == 'A' and r['ctrl'] and r['back'] > 0 for r in frozen):
            missing.append('No airborne back input during freeze')
        if name in ('mode_superpause', 'guard_cancel_pause'):
            state = 900 if name == 'mode_superpause' else 255
            if not any(r['p'] != seat and r['st'] == state and r[timer] > 0 for r in frames):
                missing.append(f'No native State {state} during timer')
    if name == 'air_neutral' and not any(r['stt'] == 'A' and r['back'] <= 0 and r['guardA'] for r in hits):
        missing.append('No neutral airborne contact')
    if name.startswith('air_') and name != 'air_neutral':
        eligible = [r for r in target if r['stt'] == 'A' and r['mt'] == 'I' and r['ctrl']
                    and r['back'] > 0 and not r['auto']]
        if not eligible:
            missing.append('No controlled airborne back input')
        if not name.startswith('air_hold_') and not any(r in eligible and r['guardA'] and not r['unguardable'] for r in hits):
            missing.append('No air-guardable contact on the back-input frame')
    if name.startswith('air_control') and not any(r['result'] == 2 and r['stEnd'] == 154 for r in hits):
        missing.append('Positive control did not air guard')
    if name == 'high_jump' and not any(r['p'] == 1 and r['st'] == 50 and r['ctrl'] for r in frames):
        missing.append('No controlled jump')
    if name.startswith('hit_600'):
        paused = [r for r in frames if r['p'] == 1 and r['stt'] == 'A' and r['hp'] > 0]
        if not paused or (name == 'hit_600_back' and not any(r['back'] > 0 for r in paused)):
            missing.append('Airborne attacker HitPause or required back input missing')
    if name == 'landing_guard' and not (any(r['stt'] == 'A' and r['back'] > 0 for r in target)
                                        and any(r['stt'] == 'S' and r['result'] == 2 for r in hits)):
        missing.append('No guard upon landing')
    if name.startswith('edge_'):
        life = int(name.split('_')[1])
        if not any(r['life'] == life and r['mt'] == 'H' for r in target):
            missing.append('Requested life not reached in hit state')
        if life and not any(r['life'] == life and r['raw'] == 56 and r['mt'] == 'H' for r in hits):
            missing.append('No second contact at the requested Life')
    if name in ('defense_5a_chain', 'round_down', 'chip_chain', 'min_damage', 'low_light') or name.startswith(('hurt_', 'cross_')):
        if len(hits) != 2 or hits[1]['mt'] != 'H':
            missing.append('Two-hit sequence missing')
        elif name.startswith('cross_') and hits[1]['rel'] - hits[0]['rel'] != int(name[-1]):
            missing.append('Incorrect contact spacing')
    if name.startswith('chip_') and [r['result'] for r in hits] != [2, 2]:
        missing.append('Two guard results missing')
    if name == 'chip_recovered' and not any(r['rel'] == 17 and r['mt'] == 'I' for r in hits):
        missing.append('No guard after recovery')
    if name in ('block_215', 'guard_cancel_pause') and not any(r['result'] == 2 for r in hits):
        missing.append('Missing ground block')
    if name not in ('high_jump', 'mode_superpause') and not name.startswith('air_hold_') and not hits:
        missing.append('No contact')
    return missing


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--prepare', type=Path, metavar='CLEAN_IKEMEN_CHECKOUT')
    mode.add_argument('--plan', action='store_true')
    mode.add_argument('--run', type=Path, metavar='SCRATCH_RUNTIME')
    parser.add_argument('--engine-root', type=Path, help='instrumented source tree, defaults to runtime')
    parser.add_argument('--assetless', action='store_true', help='use full --source ZIP with a separate script-only DEF')
    parser.add_argument('--source', type=Path, default=nc.ROOT / 'czero.zip')
    parser.add_argument('--output', type=Path, default=OUTPUT)
    parser.add_argument('--only', nargs='+', help='trial names')
    args = parser.parse_args()
    if args.prepare:
        prepare(args.prepare.resolve())
        return
    matrix = list(trials(controllers(read_minus_two(args.source))))
    if args.only:
        selected = set(args.only)
        matrix = [t for t in matrix if t['scenario']['name'] in selected]
        require(len(matrix) == len(selected), 'Unknown trial name')
    if args.plan:
        print(json.dumps(matrix, indent=2))
        return
    runtime = args.run.resolve()
    nc.RUNTIME = runtime
    out = args.output.resolve()
    identity = runtime_identity(runtime, args.engine_root or runtime, args.source if args.assetless else None)
    out.mkdir(parents=True, exist_ok=False)
    (out / 'identity.json').write_text(json.dumps(identity, indent=2), encoding='utf-8')
    incomplete = []
    for trial in matrix:
        name = trial['scenario']['name']
        result = run_trial(runtime, trial, out, args.assetless)
        (out / name / 'result.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
        if result['missing']:
            incomplete.append(name)
        print(name, result['missing'] or 'exposure recorded', flush=True)
    if incomplete:
        raise SystemExit(f'Incomplete coverage: {incomplete}')


if __name__ == '__main__':
    main()
