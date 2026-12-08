"""D0-D shortcut/binding migration evidence.

Verifies default AB/CD, schema-4 migration that only fills missing rows, preservation
of legal custom bindings, settings persistence, double-key and pad shortcuts.

The live user config is backed up and restored.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
USERDATA = Path(os.environ['APPDATA']) / 'Godot' / 'app_userdata' / 'NewKOF'
BINDINGS = USERDATA / 'input_bindings.json'
BACKUP = ROOT / 'local-mugen' / 'mvp-d0-binding-backup.json'
OUT = ROOT / 'build' / 'mvp-d0-shortcuts'

BASE_P1 = {
    'Up': ['W'], 'Down': ['S'], 'Left': ['A'], 'Right': ['D'],
    'LightPunch': ['J'], 'HeavyPunch': ['K'], 'LightKick': ['U'], 'HeavyKick': ['I'],
}


def run(godot: Path, name: str, extra: list[str], quit_frame: int = 40) -> str:
    OUT.mkdir(parents=True, exist_ok=True)
    log = OUT / f'{name}.log'
    command = [
        str(godot), '--path', str(ROOT), '--rendering-method', 'forward_plus',
        '--rendering-driver', 'vulkan', '--audio-driver', 'Dummy', '--',
        '--ui-maxfps=60', f'--ui-quit-frame={quit_frame}', *extra,
    ]
    with log.open('wb') as stream:
        result = subprocess.run(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=180)
    text = log.read_bytes().decode('utf-8', errors='replace')
    if result.returncode != 0:
        raise RuntimeError(f'{name}: exit {result.returncode}; {log}')
    return text


def bindings_line(text: str) -> str:
    lines = [line for line in text.splitlines() if line.startswith('[Bindings]')]
    if not lines:
        raise RuntimeError('missing [Bindings] line')
    return lines[0]


def read_bindings() -> dict:
    return json.loads(BINDINGS.read_text(encoding='utf-8'))


def write_fixture(path: Path, schema: int, p1: dict, p2: dict,
                   menu: dict | None = None, pad: dict | None = None):
    data = {'schemaVersion': schema, 'p1': p1, 'p2': p2}
    data['menu'] = menu or {'Confirm': ['Enter'], 'Back': ['Escape'], 'Pause': ['F1']}
    if pad:
        data['p1Pad'] = pad
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def scenario(godot: Path, name: str, schema: int, p1: dict, p2: dict,
             expect_p1: dict, expect_menu_pause: str | None = None) -> dict:
    write_fixture(BINDINGS, schema, p1, p2,
                  menu={'Confirm': ['Enter'], 'Back': ['Escape'], 'Pause': ['F2']},
                  pad={'LightPunch': ['A'], 'Avoid': ['LeftShoulder']})
    text = run(godot, name, [], 30)
    line = bindings_line(text)
    saved = read_bindings()
    result = {
        'name': name, 'bindingsLine': line,
        'schema': saved.get('schemaVersion'),
        'p1Avoid': saved['p1'].get('Avoid'),
        'p1Blowback': saved['p1'].get('Blowback'),
        'menuPause': saved.get('menu', {}).get('Pause'),
        'p1PadAvoid': saved.get('p1Pad', {}).get('Avoid'),
    }
    checks = {
        'avoid': saved['p1'].get('Avoid') == expect_p1['Avoid'],
        'blowback': saved['p1'].get('Blowback') == expect_p1['Blowback'],
        'schema4': saved.get('schemaVersion') == 4,
        'menuPreserved': saved.get('menu', {}).get('Pause') == (expect_menu_pause or ['F2']),
        'padPreserved': saved.get('p1Pad', {}).get('Avoid') == ['LeftShoulder'],
    }
    result['checks'] = checks
    return result


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    USERDATA.mkdir(parents=True, exist_ok=True)
    if BINDINGS.is_file():
        shutil.copyfile(BINDINGS, BACKUP)
    report: dict[str, object] = {'godot': args.godot.name, 'scenarios': [], 'checks': []}
    try:
        # 1. Fresh install: defaults in memory, no file required.
        if BINDINGS.exists():
            BINDINGS.unlink()
        text = run(args.godot, 'fresh', [], 30)
        line = bindings_line(text)
        report['fresh'] = {'bindingsLine': line}
        report['checks'].append({'name': 'fresh-defaults',
                                 'pass': 'p1.AB=O' in line and 'p1.CD=P' in line,
                                 'line': line})

        # 2. Legacy schema 3 that never had shortcut rows -> fill O/P.
        p1 = dict(BASE_P1)
        p2 = dict(BASE_P1)
        result = scenario(args.godot, 'legacy-missing', 3, p1, p2,
                          {'Avoid': ['O'], 'Blowback': ['P']})
        report['scenarios'].append(result)
        report['checks'].append({'name': 'legacy-missing', 'pass': all(result['checks'].values()),
                                 **result['checks']})

        # 3. Legacy custom Blowback=Space and no Avoid -> keep Space, add O.
        p1 = dict(BASE_P1)
        p1['Blowback'] = ['Space']
        result = scenario(args.godot, 'legacy-custom', 3, p1, dict(BASE_P1),
                          {'Avoid': ['O'], 'Blowback': ['Space']})
        report['scenarios'].append(result)
        report['checks'].append({'name': 'legacy-custom', 'pass': all(result['checks'].values()),
                                 **result['checks']})

        # 4. Both custom rows survive untouched.
        p1 = dict(BASE_P1)
        p1['Avoid'] = ['L']
        p1['Blowback'] = ['Apostrophe']
        result = scenario(args.godot, 'legacy-both-custom', 3, p1, dict(BASE_P1),
                          {'Avoid': ['L'], 'Blowback': ['Apostrophe']})
        report['scenarios'].append(result)
        report['checks'].append({'name': 'legacy-both-custom',
                                 'pass': all(result['checks'].values()), **result['checks']})

        # 4b. Double-key and pad shortcuts through InputBuffer/Command.
        def move_ids(text: str) -> list[str]:
            found = []
            for line in text.splitlines():
                if line.startswith('[VisualAudit]') and 'Type = MoveStarted,' in line:
                    match = re.search(r'MoveId = (\w+)', line)
                    if match:
                        found.append(match.group(1))
            return found

        double = run(args.godot, 'double-keys', [
            '--ui-logic', '--frozen-default-bindings', '--ui-auto-start=duel',
            '--move-audit', '--visual-audit',
            '--ui-logic-key=110:down:J', '--ui-logic-key=110:down:U',
            '--ui-logic-key=112:up:J', '--ui-logic-key=112:up:U',
            '--ui-logic-key=200:down:K', '--ui-logic-key=200:down:I',
            '--ui-logic-key=202:up:K', '--ui-logic-key=202:up:I',
        ], 600)
        ids = move_ids(double)
        double_ok = any('Dodge' in m for m in ids) and any('Blowback' in m for m in ids)
        report['checks'].append({'name': 'double-keys', 'pass': double_ok, 'moves': ids})

        pad = run(args.godot, 'pad-shortcuts', [
            '--ui-logic', '--frozen-default-bindings', '--ui-auto-start=duel',
            '--sim-pad', '--sim-pad-p1',
            '--move-audit', '--visual-audit',
            '--ui-logic-pad=110:down:LeftShoulder:0',
            '--ui-logic-pad=112:up:LeftShoulder:0',
            '--ui-logic-pad=200:down:RightShoulder:0',
            '--ui-logic-pad=202:up:RightShoulder:0',
        ], 600)
        pad_ids = move_ids(pad)
        pad_ok = any('Dodge' in m for m in pad_ids) and any('Blowback' in m for m in pad_ids)
        report['checks'].append({'name': 'pad-shortcuts', 'pass': pad_ok, 'moves': pad_ids})

        # 5. Settings UI rebind P1 Avoid -> Y, saved and reloaded.
        if BACKUP.is_file():
            shutil.copyfile(BACKUP, BINDINGS)
        nav = ['--ui-key=20:down:Enter', '--ui-key=22:up:Enter',
               '--ui-key=50:down:Down', '--ui-key=52:up:Down',
               '--ui-key=70:down:Down', '--ui-key=72:up:Down',
               '--ui-key=90:down:Down', '--ui-key=92:up:Down',
               '--ui-key=110:down:Down', '--ui-key=112:up:Down',
               '--ui-key=130:down:Enter', '--ui-key=132:up:Enter']
        nav += [f'--ui-key={160 + 20 * i}:down:Down' for i in range(11)]
        nav += [f'--ui-key={162 + 20 * i}:up:Down' for i in range(11)]
        nav += ['--ui-key=400:down:Enter', '--ui-key=402:up:Enter']
        nav += [f'--ui-key={430 + 20 * i}:down:Down' for i in range(8)]
        nav += [f'--ui-key={432 + 20 * i}:up:Down' for i in range(8)]
        nav += ['--ui-key=610:down:Enter', '--ui-key=612:up:Enter',
                '--ui-key=640:down:Y', '--ui-key=642:up:Y']
        run(args.godot, 'rebind-y', nav, 700)
        saved = read_bindings()
        rebound = saved.get('p1', {}).get('Avoid') == ['Y']
        text = run(args.godot, 'rebind-reload', [], 30)
        reloaded = 'p1.AB=Y' in bindings_line(text)
        report['checks'].append({'name': 'settings-rebind-persist',
                                 'pass': rebound and reloaded,
                                 'saved': saved.get('p1', {}).get('Avoid'),
                                 'reloadedLine': bindings_line(text)})

        # 6. Fresh config exposes AB/CD physical keys in the key-config screen.
        if BACKUP.is_file():
            shutil.copyfile(BACKUP, BINDINGS)
        shot = OUT / 'keyconfig'
        shot.mkdir(exist_ok=True)
        nav = ['--ui-key=20:down:Enter', '--ui-key=22:up:Enter',
               '--ui-key=50:down:Down', '--ui-key=52:up:Down',
               '--ui-key=70:down:Down', '--ui-key=72:up:Down',
               '--ui-key=90:down:Down', '--ui-key=92:up:Down',
               '--ui-key=110:down:Down', '--ui-key=112:up:Down',
               '--ui-key=130:down:Enter', '--ui-key=132:up:Enter']
        run(args.godot, 'keyconfig-shot', nav + [
            f'--ui-shot-dir={shot.as_posix()}', '--ui-shot-frames=260'], 300)
        report['keyConfigScreenshot'] = (shot / 'ui-00260.png').as_posix()
    finally:
        if BACKUP.is_file():
            shutil.copyfile(BACKUP, BINDINGS)
    path = ROOT / 'docs' / 'mvp-d' / 'evidence.json'
    existing = json.loads(path.read_text(encoding='utf-8')) if path.is_file() else {}
    existing['shortcuts'] = report
    path.write_text(json.dumps(existing, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    for check in report['checks']:
        print(check['name'], 'PASS' if check['pass'] else 'FAIL', flush=True)
    failures = [check for check in report['checks'] if not check['pass']]
    raise SystemExit(1 if failures else 0)


if __name__ == '__main__':
    main()
