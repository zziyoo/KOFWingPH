"""MVP-B real-window UI and regression validation.

Covers PvP, CPU results, 3v3, practice/training menu/move list, settings/input
test, key persistence, animated stage layer, and 30/60 FPS backlog.

Usage:
  python tools/MvpBValidation/ui_smoke.py --godot <Godot mono console exe>
"""

from __future__ import annotations

import argparse
import atexit
import hashlib
import json
import os
import subprocess
from pathlib import Path

from PIL import Image, ImageChops

ROOT = Path(__file__).resolve().parents[2]
SHOTS = ROOT / '.screenshots' / 'mvp-b-validation'
USERDATA = Path(os.environ.get('APPDATA', '')) / 'Godot' / 'app_userdata' / 'NewKOF'


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def preserve_user_bindings():
    path = USERDATA / 'input_bindings.json'
    original = path.read_bytes() if path.is_file() else None

    def restore():
        if original is None:
            if path.is_file():
                path.unlink()
        else:
            path.write_bytes(original)

    atexit.register(restore)


def run(godot: Path, name: str, args: list[str], timeout: int, shot_dir: Path | None = None,
        frozen: bool = True):
    log = SHOTS / f'{name}.log'
    log.parent.mkdir(parents=True, exist_ok=True)
    if shot_dir is not None:
        shot_dir.mkdir(parents=True, exist_ok=True)
        args = [*args, f'--ui-shot-dir={shot_dir.as_posix()}']
    if frozen:
        args = [*args, '--frozen-default-bindings']
    command = [str(godot), '--path', str(ROOT), '--rendering-method', 'forward_plus',
               '--rendering-driver', 'vulkan', '--audio-driver', 'Dummy', '--', *args]
    (SHOTS / f'{name}.args.txt').write_text(subprocess.list2cmdline(command) + '\n', encoding='utf-8')
    with log.open('wb') as handle:
        result = subprocess.run(command, cwd=ROOT, stdout=handle, stderr=subprocess.STDOUT,
                                timeout=timeout)
    data = log.read_bytes()
    text = data.decode('utf-8', errors='replace')
    if result.returncode != 0:
        raise AssertionError(f'{name}: Godot exit {result.returncode}; see {log}')
    for marker in ('Godot Engine v4.7.2.stable.mono.', 'Vulkan ', ' - Forward+ - '):
        if marker not in text:
            raise AssertionError(f'{name}: runtime marker missing: {marker}')
    for line in text.splitlines():
        if line.startswith(('ERROR:', 'SCRIPT ERROR:')):
            raise AssertionError(f'{name}: runtime error: {line}')
    return text


def screens(text: str) -> list[str]:
    return [line.split('] ', 1)[1] for line in text.splitlines() if line.startswith('[MvpScreen] ')]


def require_order(text: str, expected: list[str], name: str):
    actual = screens(text)
    cursor = 0
    for item in expected:
        while cursor < len(actual) and actual[cursor] != item:
            cursor += 1
        if cursor == len(actual):
            raise AssertionError(f'{name}: screen {item} missing; saw {actual}')
        cursor += 1
    return actual


def check_images(directory: Path, frames: list[int]):
    results = []
    for frame in frames:
        path = directory / f'ui-{frame:05d}.png'
        if not path.is_file():
            matches = sorted(directory.glob(f'ui-{frame:05d}-state-*.png'))
            if not matches:
                raise AssertionError(f'missing screenshot {path}')
            path = matches[0]
        image = Image.open(path).convert('RGB')
        if image.size != (1280, 720):
            raise AssertionError(f'{path}: unexpected size {image.size}')
        colors = image.getcolors(maxcolors=200000)
        if not colors or len(colors) < 200:
            raise AssertionError(f'{path}: screen looks blank')
        results.append({'frame': frame, 'file': path.name, 'sha256': sha256(path),
                        'size': list(image.size), 'colors': len(colors)})
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--output', type=Path, default=SHOTS / 'evidence.json')
    args = parser.parse_args()
    SHOTS.mkdir(parents=True, exist_ok=True)
    preserve_user_bindings()
    evidence: dict[str, object] = {'engine': args.godot.name, 'build': {}}
    debug = ROOT / '.godot' / 'mono' / 'temp' / 'bin' / 'Debug'
    for name in ('NewKOF.dll', 'NewKOF.BattleCore.dll'):
        path = debug / name
        if path.is_file():
            evidence['build'][name] = sha256(path)

    pvp = [
        '--ui-maxfps=60', '--ui-shot-frames=160,300,380', '--ui-quit-frame=450',
        '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
        '--ui-key=20:down:Enter', '--ui-key=22:up:Enter',
        '--ui-key=40:down:J', '--ui-key=42:up:J',
        '--ui-key=50:down:Comma', '--ui-key=52:up:Comma',
        '--ui-key=60:down:Enter', '--ui-key=62:up:Enter',
        '--ui-key=80:down:Enter', '--ui-key=82:up:Enter',
        '--ui-key=350:down:Escape', '--ui-key=352:up:Escape',
    ]
    text = run(args.godot, 'pvp', pvp, 90, SHOTS / 'pvp')
    actual = require_order(text, ['Title', 'MainMenu', 'CharacterSelect', 'StageSelect',
                                  'Versus', 'Battle'], 'pvp')
    evidence['pvp'] = {'screens': actual, 'images': check_images(SHOTS / 'pvp', [160, 300, 380])}

    cpu = [
        '--ui-maxfps=60', '--ui-rounds=1', '--ui-round-time=5', '--ui-ai=3', '--hp=50',
        '--ui-shot-frames=500,900,1300', '--ui-quit-frame=1500',
        '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
        '--ui-key=20:down:Down', '--ui-key=22:up:Down',
        '--ui-key=30:down:Enter', '--ui-key=32:up:Enter',
        '--ui-key=50:down:J', '--ui-key=52:up:J',
        '--ui-key=70:down:Enter', '--ui-key=72:up:Enter',
        '--ui-key=90:down:Enter', '--ui-key=92:up:Enter',
    ]
    text = run(args.godot, 'cpu-results', cpu, 90, SHOTS / 'cpu-results')
    actual = require_order(text, ['MainMenu', 'CharacterSelect', 'StageSelect', 'Versus',
                                  'Battle', 'Results'], 'cpu-results')
    evidence['cpuResults'] = {'screens': actual,
                              'images': check_images(SHOTS / 'cpu-results', [500, 900, 1300])}

    team = [
        '--ui-maxfps=60', '--ui-shot-frames=180,650', '--ui-quit-frame=700',
        '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
        '--ui-key=20:down:Down', '--ui-key=22:up:Down',
        '--ui-key=30:down:Down', '--ui-key=32:up:Down',
        '--ui-key=40:down:Enter', '--ui-key=42:up:Enter',
        '--ui-key=80:down:J', '--ui-key=82:up:J',
        '--ui-key=100:down:Comma', '--ui-key=102:up:Comma',
        '--ui-key=120:down:Enter', '--ui-key=122:up:Enter',
        '--ui-key=150:down:Enter', '--ui-key=152:up:Enter',
    ]
    text = run(args.godot, 'team', team, 90, SHOTS / 'team')
    actual = require_order(text, ['MainMenu', 'TeamSelect', 'StageSelect', 'Versus', 'Battle'], 'team')
    evidence['team'] = {'screens': actual,
                        'images': check_images(SHOTS / 'team', [180, 650])}

    practice = [
        '--ui-maxfps=60', '--training-audit',
        '--ui-shot-frames=450,600,800', '--ui-quit-frame=880',
        '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
        '--ui-key=20:down:Down', '--ui-key=22:up:Down',
        '--ui-key=30:down:Down', '--ui-key=32:up:Down',
        '--ui-key=40:down:Down', '--ui-key=42:up:Down',
        '--ui-key=50:down:Enter', '--ui-key=52:up:Enter',
        '--ui-key=60:down:J', '--ui-key=62:up:J',
        '--ui-key=70:down:Comma', '--ui-key=72:up:Comma',
        '--ui-key=80:down:Enter', '--ui-key=82:up:Enter',
        '--ui-key=100:down:Enter', '--ui-key=102:up:Enter',
        '--ui-key=500:down:Escape', '--ui-key=502:up:Escape',
        '--ui-key=520:down:Down', '--ui-key=522:up:Down',
        '--ui-key=530:down:Enter', '--ui-key=532:up:Enter',
        '--ui-key=560:down:Right', '--ui-key=570:down:Right', '--ui-key=580:down:Right',
        *[f'--ui-key={f}:down:Down' for f in range(620, 750, 10)],
        '--ui-key=760:down:Enter', '--ui-key=762:up:Enter',
    ]
    text = run(args.godot, 'practice', practice, 90, SHOTS / 'practice')
    actual = require_order(text, ['MainMenu', 'CharacterSelect', 'StageSelect', 'Versus', 'Battle'],
                           'practice')
    if '[MvpTraining] start' not in text or '[TrainingAudit]' not in text:
        raise AssertionError('practice: training markers missing')
    if '[MvpTraining] move-list' not in text:
        raise AssertionError('practice: move list marker missing')
    evidence['practice'] = {'screens': actual,
                            'images': check_images(SHOTS / 'practice', [450, 600, 800])}

    settings_keys = [
        '--ui-maxfps=60', '--ui-shot-frames=120,240', '--ui-quit-frame=300',
        '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
        '--ui-key=20:down:Down', '--ui-key=22:up:Down',
        '--ui-key=30:down:Down', '--ui-key=32:up:Down',
        '--ui-key=40:down:Down', '--ui-key=42:up:Down',
        '--ui-key=50:down:Down', '--ui-key=52:up:Down',
        '--ui-key=60:down:Enter', '--ui-key=62:up:Enter',
    ]
    for i in range(13):
        frame = 70 + i * 10
        settings_keys += [f'--ui-key={frame}:down:Down', f'--ui-key={frame + 2}:up:Down']
    settings_keys += ['--ui-key=200:down:Enter', '--ui-key=202:up:Enter']
    text = run(args.godot, 'settings-input', settings_keys, 60, SHOTS / 'settings')
    require_order(text, ['MainMenu', 'Settings', 'InputTest'], 'settings-input')
    evidence['settings'] = {'images': check_images(SHOTS / 'settings', [120, 240])}

    bind_path = USERDATA / 'input_bindings.json'
    nav = ['--ui-maxfps=60',
           '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
           '--ui-key=40:down:Down', '--ui-key=42:up:Down',
           '--ui-key=60:down:Down', '--ui-key=62:up:Down',
           '--ui-key=80:down:Down', '--ui-key=82:up:Down',
           '--ui-key=100:down:Down', '--ui-key=102:up:Down',
           '--ui-key=130:down:Enter', '--ui-key=132:up:Enter']
    for i in range(11):
        frame = 160 + i * 20
        nav += [f'--ui-key={frame}:down:Down', f'--ui-key={frame + 2}:up:Down']
    nav += ['--ui-key=400:down:Enter', '--ui-key=402:up:Enter']
    run(args.godot, 'rebind-write', [*nav,
                                     '--ui-key=430:down:Enter', '--ui-key=432:up:Enter',
                                     '--ui-key=460:down:Y', '--ui-key=462:up:Y',
                                     '--ui-quit-frame=520'], 60, frozen=False)
    persisted = json.loads(bind_path.read_text(encoding='utf-8'))
    if persisted['p1']['Up'] != ['Y'] or persisted.get('schemaVersion') != 4:
        raise AssertionError(f'rebind not persisted: {persisted}')
    run(args.godot, 'rebind-reset', [*nav,
                                     '--ui-key=430:down:R', '--ui-key=432:up:R',
                                     '--ui-quit-frame=500'], 60, frozen=False)
    restored = json.loads(bind_path.read_text(encoding='utf-8'))
    if restored['p1']['Up'] != ['W']:
        raise AssertionError(f'defaults not restored: {restored["p1"]["Up"]}')
    evidence['keyBindings'] = {'persisted': ['Y'], 'restored': ['W'], 'schema': 4}

    realtime = {}
    battle_keys = ['--ui-rounds=1', '--ui-round-time=30', '--ui-ai=3',
                   '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
                   '--ui-key=20:down:Down', '--ui-key=22:up:Down',
                   '--ui-key=30:down:Enter', '--ui-key=32:up:Enter',
                   '--ui-key=50:down:J', '--ui-key=52:up:J',
                   '--ui-key=70:down:Enter', '--ui-key=72:up:Enter',
                   '--ui-key=90:down:Enter', '--ui-key=92:up:Enter']
    for fps, frames in ((60, 800), (30, 500)):
        samples = []
        backlog = []
        for attempt in range(3):
            text = run(args.godot, f'realtime-{fps}-r{attempt + 1}',
                       [f'--ui-maxfps={fps}', '--ui-fps-audit', f'--ui-quit-frame={frames}',
                        *battle_keys], 90)
            samples = [int(line.split()[2]) for line in text.splitlines()
                       if line.startswith('Project FPS:')]
            backlog = [int(line.split('backlog=')[1].split()[0]) for line in text.splitlines()
                       if line.startswith('[MvpRealtime]')]
            if len(samples) >= 3 and samples[-1] >= fps - 5 and backlog and backlog[-1] == 0:
                break
        if not samples or samples[-1] < fps - 5 or not backlog or backlog[-1] != 0:
            raise AssertionError(f'realtime {fps}: samples={samples} backlog={backlog}')
        realtime[str(fps)] = {'samples': samples, 'backlog': backlog}
    evidence['realtime'] = realtime

    evidence['userData'] = str(USERDATA)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(evidence, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    print(json.dumps(evidence, indent=2, ensure_ascii=False))
    print('MVP-B UI SMOKE PASS')


if __name__ == '__main__':
    main()
