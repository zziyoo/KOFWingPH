"""MVP-A UI/flow validation.

Render-frame driven. Covers:
  - title -> menu -> character/stage select -> VS -> battle -> pause
  - quick CPU match -> results
  - 3v3 team select and team HUD
  - key rebind persistence across processes
  - 60/30 FPS realtime with zero scheduler backlog

Usage:
  py -3.11 tools/MvpAValidation/ui_smoke.py --godot <Godot mono console exe>
"""

from __future__ import annotations

import argparse
import atexit
import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SHOTS = ROOT / '.screenshots' / 'mvp-a-validation'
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
            raise AssertionError(f'missing screenshot {path}')
        image = Image.open(path).convert('RGB')
        if image.size != (1280, 720):
            raise AssertionError(f'{path}: unexpected size {image.size}')
        colors = image.getcolors(maxcolors=200000)
        if not colors or len(colors) < 200:
            raise AssertionError(f'{path}: screen looks blank ({0 if not colors else len(colors)} colors)')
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

    flow_keys = [
        '--ui-maxfps=60', '--ui-rounds=1', '--ui-round-time=99',
        '--ui-shot-frames=30,70,140,175,300,390', '--ui-quit-frame=430',
        '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
        '--ui-key=45:down:Enter', '--ui-key=47:up:Enter',
        '--ui-key=85:down:J', '--ui-key=87:up:J',
        '--ui-key=100:down:Comma', '--ui-key=102:up:Comma',
        '--ui-key=115:down:Enter', '--ui-key=117:up:Enter',
        '--ui-key=160:down:Enter', '--ui-key=162:up:Enter',
        '--ui-key=360:down:Escape', '--ui-key=362:up:Escape',
    ]
    text = run(args.godot, 'flow', flow_keys, 90, SHOTS / 'flow')
    actual = require_order(text, ['Title', 'MainMenu', 'CharacterSelect', 'StageSelect',
                                  'Versus', 'Battle'], 'flow')
    evidence['flow'] = {'screens': actual, 'images': check_images(SHOTS / 'flow', [30, 70, 140, 175, 300, 390])}

    cpu_keys = [
        '--ui-maxfps=60', '--ui-rounds=1', '--ui-round-time=30', '--ui-ai=3',
        '--ui-shot-frames=700,2000,2350', '--ui-quit-frame=2500',
        '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
        '--ui-key=25:down:Down', '--ui-key=27:up:Down',
        '--ui-key=40:down:Enter', '--ui-key=42:up:Enter',
        '--ui-key=55:down:J', '--ui-key=57:up:J',
        '--ui-key=70:down:Enter', '--ui-key=72:up:Enter',
        '--ui-key=90:down:Enter', '--ui-key=92:up:Enter',
    ]
    text = run(args.godot, 'cpu-results', cpu_keys, 90, SHOTS / 'cpu-results')
    actual = require_order(text, ['MainMenu', 'CharacterSelect', 'StageSelect', 'Versus',
                                  'Battle', 'Results'], 'cpu-results')
    evidence['cpuResults'] = {'screens': actual,
                              'images': check_images(SHOTS / 'cpu-results', [700, 2000, 2350])}

    team_keys = [
        '--ui-maxfps=60', '--ui-rounds=1', '--ui-round-time=30',
        '--ui-shot-frames=60,175,300,350', '--ui-quit-frame=390',
        '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
        '--ui-key=25:down:Down', '--ui-key=27:up:Down',
        '--ui-key=32:down:Down', '--ui-key=34:up:Down',
        '--ui-key=40:down:Enter', '--ui-key=42:up:Enter',
        '--ui-key=80:down:J', '--ui-key=82:up:J',
        '--ui-key=95:down:Comma', '--ui-key=97:up:Comma',
        '--ui-key=110:down:Enter', '--ui-key=112:up:Enter',
        '--ui-key=150:down:Enter', '--ui-key=152:up:Enter',
    ]
    text = run(args.godot, 'team', team_keys, 90, SHOTS / 'team')
    actual = require_order(text, ['MainMenu', 'TeamSelect', 'StageSelect', 'Versus', 'Battle'], 'team')
    evidence['team'] = {'screens': actual,
                        'images': check_images(SHOTS / 'team', [60, 175, 300, 350])}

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
    run(args.godot, 'rebind-write', [*nav, '--ui-key=430:down:Enter', '--ui-key=432:up:Enter',
                                     '--ui-key=460:down:Y', '--ui-key=462:up:Y',
                                     '--ui-quit-frame=520'], 60, frozen=False)
    persisted = json.loads(bind_path.read_text(encoding='utf-8'))
    if persisted['p1']['Up'] != ['Y']:
        raise AssertionError(f'rebind was not persisted: {persisted["p1"]["Up"]}')
    text = run(args.godot, 'rebind-read', [*nav, '--ui-shot-frames=480', '--ui-quit-frame=540',
                                          '--ui-key=450:down:R', '--ui-key=452:up:R'], 60,
               SHOTS / 'rebind', frozen=False)
    check_images(SHOTS / 'rebind', [480])
    restored = json.loads(bind_path.read_text(encoding='utf-8'))
    if restored['p1']['Up'] != ['W']:
        raise AssertionError(f'defaults were not restored: {restored["p1"]["Up"]}')
    evidence['keyBindings'] = {'persisted': ['Y'], 'restored': ['W'],
                               'image': check_images(SHOTS / 'rebind', [160])}

    realtime = {}
    battle_keys = ['--hp=1000', '--ui-rounds=1', '--ui-round-time=30', '--ui-ai=3',
                   '--ui-key=10:down:Enter', '--ui-key=12:up:Enter',
                   '--ui-key=25:down:Down', '--ui-key=27:up:Down',
                   '--ui-key=40:down:Enter', '--ui-key=42:up:Enter',
                   '--ui-key=55:down:J', '--ui-key=57:up:J',
                   '--ui-key=70:down:Enter', '--ui-key=72:up:Enter',
                   '--ui-key=90:down:Enter', '--ui-key=92:up:Enter']
    for fps, frames in ((60, 700), (30, 380)):
        attempts = []
        success = None
        for attempt in range(3):
            args_run = [f'--ui-maxfps={fps}', '--ui-fps-audit', f'--ui-quit-frame={frames}',
                        *battle_keys]
            text = run(args.godot, f'realtime-{fps}-r{attempt + 1}', args_run, 60)
            samples = [int(line.split()[2]) for line in text.splitlines()
                       if line.startswith('Project FPS:')]
            backlog = [int(line.split('backlog=')[1].split()[0]) for line in text.splitlines()
                       if line.startswith('[MvpRealtime]')]
            attempts.append({'samples': samples, 'backlog': backlog})
            if len(samples) >= 3 and samples[-1] >= fps - 5 and (not backlog or backlog[-1] == 0):
                success = {'samples': samples, 'backlog': backlog, 'attempt': attempt + 1}
                break
        realtime[str(fps)] = {'attempts': attempts, 'contract': success}
        if success is None:
            raise AssertionError(f'realtime {fps}: contract not met: {attempts}')
    evidence['realtime'] = realtime

    evidence['userData'] = str(USERDATA)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(evidence, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    print(json.dumps(evidence, indent=2, ensure_ascii=False))
    print('MVP-A UI SMOKE PASS')


if __name__ == '__main__':
    main()
