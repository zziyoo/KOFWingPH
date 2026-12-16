"""First-entry, re-entry and continuous-play performance evidence for an exported package.

Runs the real exported NewKOF.exe with --perf-probe/--ui-fps-audit, records:
  * scene/asset/audio phase timings and the first 90 battle render frames,
  * FPS samples, logic backlog and post-entry hitches (> 25 ms),
  * the four-file package fingerprint (EXE, PCK, NewKOF.dll, NewKOF.BattleCore.dll),
    optionally checked against an expected manifest.
It never edits user settings (user://settings.json / input_bindings.json are hashed before/after).
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import time

ROOT = Path(__file__).resolve().parents[2]
PACKAGE_FILES = ('NewKOF.exe', 'NewKOF.pck',
                 'data_NewKOF_windows_x86_64/NewKOF.dll',
                 'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll')
PHASE_RE = re.compile(r'^\[PerfProbe\][^]]*phase=(\S+) ms=([0-9.]+)')
FIRST_RE = re.compile(r'^\[PerfProbe\][^]]*phase=battle-first-frames n=(\d+) maxMs=([0-9.]+)')
HITCH_RE = re.compile(r'^\[PerfProbe\] hitch ms=([0-9.]+)')
FPS_RE = re.compile(r'Project FPS: (\d+)')
BACKLOG_RE = re.compile(r'\[MvpRealtime\] backlog=(\d+)')


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def package_fingerprint(package):
    hashes = {name: digest(package / name) for name in PACKAGE_FILES}
    combined = hashlib.sha256('\n'.join(f'{name}:{hashes[name]}' for name in PACKAGE_FILES).encode()).hexdigest()
    return {'hashes': hashes, 'combinedSha256': combined}


def expected_matches(expected, actual):
    hashes = expected.get('hashes', expected)
    return all(hashes.get(name) == actual['hashes'][name] for name in PACKAGE_FILES)


def user_profile_hashes():
    base = Path(os.environ.get('APPDATA', '')) / 'Godot' / 'app_userdata' / 'NewKOF'
    result = {}
    for name in ('settings.json', 'input_bindings.json'):
        path = base / name
        if path.exists():
            result[name] = digest(path)
    return result


def load_bindings():
    path = Path(os.environ.get('APPDATA', '')) / 'Godot' / 'app_userdata' / 'NewKOF' / 'input_bindings.json'
    if not path.exists():
        raise FileNotFoundError(path)
    data = json.loads(path.read_text(encoding='utf-8-sig'))
    return data.get('p1', {})


def hold_keys(args, event, binding, action, first, last):
    key = binding[action][0]
    args.append(f'--ui-logic-key={event}{first}:down:{key}')
    args.append(f'--ui-logic-key={event}{last}:up:{key}')
    return [f'{action}:{first}-{last}:{key}']


def build_scenarios(bindings, output):
    scenarios = []
    opens = {
        'pvp': ['--ui-auto-start=pvp', '--ui-auto-stage=wing-cathedral'],
        'training': ['--ui-auto-start=training', '--ui-training-cycles=2'],
    }
    tiers = {
        '30': (['--disable-vsync', '--max-fps', '30'], ['--ui-maxfps=30'], 950),
        '60': (['--disable-vsync', '--max-fps', '60'], ['--ui-maxfps=60'], 1500),
        'high': ([], [], 2600),
    }
    for tier, (engine_limit, ui_limit, quit_frames) in tiers.items():
        scenarios.append({
            'name': f'first-{tier}',
            'tier': tier,
            'engine_args': engine_limit,
            'user_args': [*opens['pvp'], *ui_limit, '--perf-probe', '--ui-fps-audit',
                          f'--ui-quit-frame={quit_frames}'],
            'expect_battles': 1,
        })
        scenarios.append({
            'name': f'reenter-{tier}',
            'tier': tier,
            'engine_args': engine_limit,
            'user_args': [*opens['training'], *ui_limit, '--perf-probe', '--ui-fps-audit',
                          '--ui-quit-frame=2300'],
            'expect_battles': 3,
        })
        continuous = [*opens['pvp'], *ui_limit, '--perf-probe', '--ui-fps-audit',
                      '--power=3000', '--power-audit', f'--ui-quit-frame={quit_frames}']
        inputs = []
        inputs += hold_keys(continuous, '', bindings, 'Right', 35, 50)
        inputs += hold_keys(continuous, '', bindings, 'Left', 60, 70)
        for offset, action, first, last in (
                (0, 'Down', 0, 8), (0, 'Right', 4, 12), (0, 'Down', 12, 20),
                (0, 'Right', 16, 24), (0, 'LightPunch', 20, 24)):
            inputs += hold_keys(continuous, '', bindings, action, 120 + first, 120 + last)
        scenarios.append({
            'name': f'continuous-{tier}',
            'tier': tier,
            'engine_args': engine_limit,
            'user_args': continuous,
            'expect_battles': 1,
            'inputs': inputs,
        })
    for scenario in scenarios:
        scenario['shot_dir'] = output / scenario['name'] / 'shots'
    return scenarios


def run_scenario(package, scenario, output):
    folder = output / scenario['name']
    folder.mkdir(parents=True)
    scenario['shot_dir'].mkdir()
    log = folder / 'game.log'
    args = [str(package / 'NewKOF.exe'), '--log-file', str(log), *scenario['engine_args'], '--',
            *scenario['user_args'], f'--ui-shot-dir={scenario["shot_dir"]}']
    (folder / 'arguments.json').write_text(json.dumps(args, indent=2) + '\n', encoding='utf-8')
    started = time.monotonic()
    completed = subprocess.run(args, cwd=package, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                               timeout=180)
    elapsed = time.monotonic() - started
    lines = log.read_text(encoding='utf-8-sig', errors='replace').splitlines()
    phases = []
    first_frames = []
    hitches = []
    fps = []
    backlog = []
    battle_marks = 0
    battle_fps = []
    after_battle = False
    for line in lines:
        if line.startswith('[MvpScreen] Battle'):
            battle_marks += 1
            after_battle = True
        match = PHASE_RE.match(line)
        if match:
            phases.append({'phase': match[1], 'ms': float(match[2])})
        match = FIRST_RE.match(line)
        if match:
            first_frames.append({'frames': int(match[1]), 'maxMs': float(match[2])})
        match = HITCH_RE.match(line)
        if match:
            hitches.append(float(match[1]))
        match = FPS_RE.search(line)
        if match:
            value = int(match[1])
            fps.append(value)
            if after_battle:
                battle_fps.append(value)
        match = BACKLOG_RE.search(line)
        if match:
            backlog.append(int(match[1]))
    grouped = {}
    for item in phases:
        grouped.setdefault(item['phase'], []).append(item['ms'])
    errors = [line for line in lines if line.startswith(('SCRIPT ERROR:', 'ERROR:', 'USER ERROR:'))]
    warnings_drop = [line for line in lines if '丢弃' in line]
    battle_entry = grouped.get('battle-entry-total', [])
    result = {
        'name': scenario['name'],
        'tier': scenario['tier'],
        'exitCode': completed.returncode,
        'seconds': round(elapsed, 3),
        'logSha256': digest(log),
        'battleEntries': battle_marks,
        'expectedBattles': scenario['expect_battles'],
        'firstEntryMs': battle_entry[0] if battle_entry else None,
        'battleEntryMs': battle_entry,
        'firstBattleFrames': first_frames,
        'phaseMs': grouped,
        'firstBattleFps': battle_fps[:12],
        'minBattleFpsAfterEntry': min(battle_fps) if battle_fps else None,
        'fpsSamples': fps,
        'maxBacklog': max(backlog) if backlog else None,
        'dropWarnings': warnings_drop,
        'hitchesOver25ms': hitches,
        'maxHitchMs': max(hitches) if hitches else 0.0,
        'errors': errors,
    }
    problems = []
    if completed.returncode != 0:
        problems.append(f'exitCode={completed.returncode}')
    if battle_marks < scenario['expect_battles']:
        problems.append(f'battles={battle_marks} < {scenario["expect_battles"]}')
    if not battle_entry or not first_frames:
        problems.append('missing perf-probe battle phases')
    if warnings_drop:
        problems.append(f'logic drop warnings={len(warnings_drop)}')
    if any(value > 0 for value in backlog):
        problems.append(f'maxBacklog={max(backlog)}')
    if errors:
        problems.append(f'errors={len(errors)}')
    if scenario['tier'] == '30' and battle_fps and min(battle_fps) < 25:
        problems.append(f'30fps tier minimum={min(battle_fps)}')
    if scenario['tier'] == '60' and battle_fps and min(battle_fps) < 50:
        problems.append(f'60fps tier minimum={min(battle_fps)}')
    result['problems'] = problems
    result['ok'] = not problems
    (folder / 'result.json').write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package-dir', type=Path, default=ROOT / 'build' / 'windows')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--expected-fingerprint', type=Path)
    parser.add_argument('--only', action='append',
                        help='Run only these scenario names (default: all nine).')
    options = parser.parse_args()
    options.output = options.output.resolve()
    if options.output.exists():
        raise FileExistsError(options.output)
    options.output.mkdir(parents=True)
    package = options.package_dir.resolve()
    fingerprint = package_fingerprint(package)
    fingerprint_ok = None
    if options.expected_fingerprint is not None:
        expected = json.loads(options.expected_fingerprint.read_text(encoding='utf-8-sig'))
        fingerprint_ok = expected_matches(expected, fingerprint)
        fingerprint['matchesExpected'] = fingerprint_ok
        if not fingerprint_ok:
            raise SystemExit('package fingerprint mismatch: EXE/PCK/DLL version consistency failed')
    profile_before = user_profile_hashes()
    bindings = load_bindings()
    scenarios = build_scenarios(bindings, options.output)
    if options.only:
        scenarios = [s for s in scenarios if s['name'] in set(options.only)]
    results = []
    for scenario in scenarios:
        result = run_scenario(package, scenario, options.output)
        results.append(result)
        print(f"{result['name']}: ok={result['ok']} exit={result['exitCode']} "
              f"entryMs={result['firstEntryMs']} firstMaxMs="
              f"{result['firstBattleFrames'][0]['maxMs'] if result['firstBattleFrames'] else None} "
              f"fightFps={result['minBattleFpsAfterEntry']} backlog={result['maxBacklog']} "
              f"hitches={len(result['hitchesOver25ms'])} {result['problems']}", flush=True)
    profile_after = user_profile_hashes()
    summary = {
        'packageDir': str(package),
        'package': fingerprint,
        'fingerprintConsistent': fingerprint_ok,
        'userProfileUnchanged': profile_before == profile_after,
        'userProfileHashes': profile_before,
        'results': results,
    }
    (options.output / 'summary.json').write_text(json.dumps(summary, indent=2) + '\n', encoding='utf-8')
    if not all(result['ok'] for result in results) or profile_before != profile_after:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
