"""MVP-C real-window validation: Chinese UI, stage carousel, air/CD/AB, settings.

Usage:
  python tools/MvpCValidation/ui_smoke.py --godot <Godot mono console exe>
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import subprocess
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SHOTS = ROOT / '.screenshots' / 'mvp-c-validation'
USERDATA = Path(os.environ.get('APPDATA', '')) / 'Godot' / 'app_userdata' / 'NewKOF'


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run(godot: Path, name: str, args: list[str], timeout: int = 120):
    log = SHOTS / f'{name}.log'
    log.parent.mkdir(parents=True, exist_ok=True)
    shot_dir = SHOTS / name
    shot_dir.mkdir(parents=True, exist_ok=True)
    command = [str(godot), '--path', str(ROOT), '--rendering-method', 'forward_plus',
               '--rendering-driver', 'vulkan', '--audio-driver', 'Dummy', '--',
               '--frozen-default-bindings',
               f'--ui-shot-dir={shot_dir.as_posix()}', *args]
    (SHOTS / f'{name}.args.txt').write_text(subprocess.list2cmdline(command) + '\n', encoding='utf-8')
    with log.open('wb') as handle:
        result = subprocess.run(command, cwd=ROOT, stdout=handle, stderr=subprocess.STDOUT,
                                timeout=timeout)
    text = log.read_bytes().decode('utf-8', errors='replace')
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


def images(run_name: str, frames: list[int]):
    directory = SHOTS / run_name
    results = []
    for frame in frames:
        path = directory / f'ui-{frame:05d}.png'
        if not path.is_file():
            raise AssertionError(f'missing screenshot {path}')
        image = Image.open(path).convert('RGB')
        if image.size != (1280, 720):
            raise AssertionError(f'{path}: size {image.size}')
        colors = image.getcolors(maxcolors=200000)
        if not colors or len(colors) < 200:
            raise AssertionError(f'{path}: blank screen')
        results.append({'frame': frame, 'file': path.name, 'sha256': sha256(path),
                        'colors': len(colors)})
    return results


def down(frame: int, key: str):
    return [f'--ui-key={frame}:down:{key}', f'--ui-key={frame + 2}:up:{key}']


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--output', type=Path, default=ROOT / 'docs' / 'mvp-c' / 'ui-evidence.json')
    args = parser.parse_args()
    SHOTS.mkdir(parents=True, exist_ok=True)
    evidence: dict[str, object] = {'engine': args.godot.name, 'build': {}}
    debug = ROOT / '.godot' / 'mono' / 'temp' / 'bin' / 'Debug'
    for name in ('NewKOF.dll', 'NewKOF.BattleCore.dll'):
        path = debug / name
        if path.is_file():
            evidence['build'][name] = sha256(path)

    menu = ['--ui-maxfps=60', '--ui-shot-frames=20,45', '--ui-quit-frame=70', *down(8, 'Enter')]
    text = run(args.godot, 'menu', menu)
    require_order(text, ['Title', 'MainMenu'], 'menu')
    evidence['menu'] = images('menu', [20, 45])

    # PvP through 6-stage carousel to the Wing galaxy stage.
    flow = ['--ui-maxfps=60', '--ui-shot-frames=70,120,300,520', '--ui-quit-frame=560',
            *down(8, 'Enter'), *down(18, 'Enter'), *down(26, 'J'), *down(32, 'Comma'),
            *down(42, 'Enter'), *down(52, 'Right'), *down(56, 'Left'),
            *down(72, 'Enter'), *down(82, 'Enter')]
    text = run(args.godot, 'pvp', flow)
    require_order(text, ['Title', 'MainMenu', 'CharacterSelect', 'StageSelect',
                         'Versus', 'Battle'], 'pvp')
    evidence['pvp'] = images('pvp', [70, 300])

    # Practice: ground CD (P), AB (O), diagonal/neutral jump air punch (W then J).
    practice = ['--ui-maxfps=60',
                '--ui-shot-frames=300,720,815,920', '--ui-quit-frame=980',
                *down(8, 'Enter'), *down(16, 'Down'), *down(22, 'Down'), *down(28, 'Down'),
                *down(34, 'Enter'), *down(42, 'J'), *down(48, 'Comma'),
                *down(54, 'Enter'), *down(60, 'Enter'), *down(68, 'Enter'),
                *down(700, 'P'), *down(800, 'O'),
                *down(900, 'W'), *down(910, 'J')]
    text = run(args.godot, 'practice', practice)
    require_order(text, ['Title', 'MainMenu', 'CharacterSelect', 'StageSelect', 'Versus', 'Battle'],
                  'practice')
    practice_log = (SHOTS / 'practice.log').read_text(encoding='utf-8', errors='replace')
    if '[MvpTraining] start' not in practice_log:
        raise AssertionError('practice: training start marker missing')
    evidence['practice'] = images('practice', [720, 815, 920])

    # Settings -> input test (13 rows below language) and key config (11 rows).
    def settings_enter():
        return [*down(8, 'Enter'), *down(16, 'Down'), *down(22, 'Down'), *down(28, 'Down'),
                *down(34, 'Down'), *down(40, 'Enter')]

    input_test = ['--ui-maxfps=60', '--ui-shot-frames=260', '--ui-quit-frame=300',
                  *settings_enter()]
    for i in range(13):
        input_test += down(70 + i * 8, 'Down')
    input_test += down(190, 'Enter')
    text = run(args.godot, 'input-test', input_test)
    require_order(text, ['Title', 'MainMenu', 'Settings', 'InputTest'], 'input-test')
    evidence['inputTest'] = images('input-test', [260])

    key_config = ['--ui-maxfps=60', '--ui-shot-frames=260', '--ui-quit-frame=300',
                  *settings_enter()]
    for i in range(11):
        key_config += down(70 + i * 8, 'Down')
    key_config += down(180, 'Enter')
    text = run(args.godot, 'key-config', key_config)
    require_order(text, ['Title', 'MainMenu', 'Settings', 'KeyConfig'], 'key-config')
    evidence['keyConfig'] = images('key-config', [260])

    bindings = USERDATA / 'input_bindings.json'
    if bindings.is_file():
        data = json.loads(bindings.read_text(encoding='utf-8'))
        for seat in ('p1', 'p2'):
            for action in ('Avoid', 'Blowback'):
                if action not in data[seat]:
                    raise AssertionError(f'{seat}.{action} missing from bindings')
        evidence['bindings'] = {'schemaVersion': data.get('schemaVersion'),
                                'p1Avoid': data['p1']['Avoid'],
                                'p1Blowback': data['p1']['Blowback']}

    # CPU quick match to Chinese results.
    results = ['--ui-maxfps=60', '--ui-rounds=1', '--ui-round-time=5', '--ui-ai=3', '--hp=10',
               '--ui-shot-frames=760', '--ui-quit-frame=820',
               *down(8, 'Enter'), *down(16, 'Down'), *down(22, 'Enter'), *down(32, 'J'),
               *down(42, 'Enter'), *down(52, 'Enter')]
    text = run(args.godot, 'results', results)
    require_order(text, ['Title', 'MainMenu', 'CharacterSelect', 'StageSelect',
                         'Versus', 'Battle', 'Results'], 'results')
    evidence['results'] = images('results', [760])

    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(evidence, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(evidence, ensure_ascii=False, indent=2))


if __name__ == '__main__':
    main()
