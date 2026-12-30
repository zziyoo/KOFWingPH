"""R15 practice-mode acceptance checks on an exported Windows package.

Runs the real NewKOF.exe with frozen default bindings, real key events and fixed
60 Hz steps; verifies training start, dummy AI, guard modes, reset without intro,
recording/playback, dynamic move list, input-test exit safety and resolutions.
"""
import argparse
from datetime import date
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]
PACKAGE_FILES = ('NewKOF.exe', 'NewKOF.pck', 'data_NewKOF_windows_x86_64/NewKOF.dll',
                 'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll')


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def profile_hashes():
    base = Path(os.environ.get('APPDATA', '')) / 'Godot' / 'app_userdata' / 'NewKOF'
    out = {}
    for name in ('settings.json', 'input_bindings.json'):
        p = base / name
        out[name] = sha(p) if p.is_file() else None
    return out


def taps(frames, key, hold=1):
    args = []
    for frame in frames:
        args += [f'--ui-key={frame}:down:{key}', f'--ui-key={frame + hold}:up:{key}']
    return args


def open_training_menu(start=520):
    return (taps([start], 'Escape') + taps([start + 20], 'Down') +
            taps([start + 40], 'Enter'))


def run_case(exe, folder, name, extra, timeout=120, engine_args=()):
    folder.mkdir(parents=True, exist_ok=True)
    log = folder / 'game.log'
    shots = folder / 'shots'
    shots.mkdir(exist_ok=True)
    # A minimized Windows viewport can skip FramePostDraw. Keep capture runs drawable.
    display = [] if any(a.startswith('--ui-shot-frames=') for a in extra) else ['--minimized']
    args = [str(exe), '--fixed-fps', '60', '--log-file', str(log), *display,
            '--disable-vsync', '--audio-driver', 'Dummy', *engine_args, '--',
            '--frozen-default-bindings', f'--ui-shot-dir={shots}', *extra]
    env = dict(os.environ, APPDATA=str(folder / 'profile'), LOCALAPPDATA=str(folder / 'local'))
    proc = subprocess.run(args, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=timeout)
    text = log.read_text(encoding='utf-8-sig', errors='replace') if log.is_file() else ''
    errors = [line for line in text.splitlines()
              if line.startswith(('SCRIPT ERROR', 'ERROR', 'Unhandled exception'))]
    result = {
        'name': name, 'exit': proc.returncode, 'logSha256': sha(log) if log.is_file() else None,
        'shots': sorted(p.name for p in shots.glob('*.png')), 'errors': errors[:5],
    }
    return result, text


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package-dir', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    options = parser.parse_args()
    pkg = options.package_dir.resolve()
    out = options.output.resolve()
    if out.exists():
        raise FileExistsError(out)
    out.mkdir(parents=True)
    exe = pkg / 'NewKOF.exe'
    before = profile_hashes()
    hashes = {name: sha(pkg / name) for name in PACKAGE_FILES}
    combined = hashlib.sha256(''.join(hashes[name] for name in PACKAGE_FILES).encode()).hexdigest()
    results = []

    def case(name, extra, check, timeout=120):
        folder = out / name
        result, text = run_case(exe, folder, name, extra, timeout)
        try:
            require(result['exit'] == 0, f'exit={result["exit"]}')
            require(not result['errors'], f'log errors: {result["errors"]}')
            require('Vulkan ' in text, 'package did not run on the expected renderer')
            check(text, result)
            result['status'] = 'verified'
        except AssertionError as error:
            result['status'] = 'FAILED'
            result['reason'] = str(error)
        results.append(result)
        print(f'{name}: {result["status"]} {result.get("reason", "")}', flush=True)

    # 1. Basic training entry + HUD data + screenshot.
    def check_basic(text, result):
        require('[MvpTraining] start ' in text, 'missing training start')
        require('[MvpTraining] dummy stance=Stand guard=Never' in text, 'missing dummy defaults')
        require('[TrainingAudit]' in text, 'missing training audit')
        frames = [int(m.group(1)) for m in re.finditer(r'\[TrainingAudit\] f=(\d+)', text)]
        require(frames and max(frames) >= 90, f'training did not advance: {max(frames) if frames else None}')
        require(result['shots'], 'missing training screenshot')
    case('training-basic', ['--ui-auto-start=training', '--training-audit', '--ui-quit-frame=720',
                            '--ui-shot-frames=450'], check_basic)

    # 2. Training menu rows: AI level/tactic, meter regen, recording direction.
    keys = open_training_menu(520) + taps([600, 610], 'Down')
    keys += taps([620], 'Right')  # AI difficulty -> Hard
    keys += taps([630], 'Down') + taps([640], 'Right')  # AI tactic
    keys += taps([650, 660], 'Down') + taps([670], 'Right')  # meter regen -> 1
    # Return from PowerRegen to the first row, then wrap past Back and ClearRecording.
    # Inserting GuardThreat before Record changed the old absolute Down count.
    keys += taps([690 + i * 10 for i in range(8)], 'Up') + taps([830], 'Right')  # World

    def check_menu(text, result):
        require('[MvpTraining] menu open' in text, 'menu did not open')
        require(re.search(r'ai=Hard/Balanced .*setting=AiDifficulty', text), 'AI difficulty row did not apply')
        require(re.search(r'ai=Hard/(?!Balanced)\w+ .*setting=AiTactic', text), 'AI tactic row did not apply')
        require(re.search(r'powerRegen=1 .*setting=PowerRegen', text), 'meter regen row did not apply')
        require('recordDir=World setting=RecordDirection' in text, 'record direction row did not apply')
        require(result['shots'], 'missing menu screenshot')
    case('training-menu', ['--ui-auto-start=training', '--ui-quit-frame=960', '--ui-shot-frames=590,920'] + keys,
         check_menu)

    # 3. Reset position / state from the training menu resumes directly.
    for name, row_index, marker in (('reset-position', 12, 'reset-position='),):
        keys = open_training_menu(520) + taps([600 + i * 10 for i in range(row_index)], 'Down')
        keys += taps([600 + row_index * 10 + 20], 'Enter')
        def check_reset(text, result, marker=marker):
            require(marker in text, f'missing {marker}')
            after = text.split(marker, 1)[1]
            frames = [int(m.group(1)) for m in re.finditer(r'\[TrainingAudit\] f=(\d+)', after)]
            require(frames and max(frames) >= 30, f'logic did not resume after reset: {frames[-3:]}')
            require(text.count('[MvpTraining] start ') == 1, 'reset restarted the training session')
        case(name, ['--ui-auto-start=training', '--training-audit', '--ui-quit-frame=960'] + keys, check_reset)

    # 4. Existing pause->reset automation (no intro replay / no stuck pause).
    def check_reset_auto(text, result):
        require('[MvpReset] done failures=0' in text, 'MvpReset failures')
        require(re.search(r'\[MvpReset\].*running=True', text), 'logic did not resume after pause reset')
    case('training-reset-auto', ['--ui-auto-start=training', '--ui-training-reset',
                                 '--ui-quit-frame=900'], check_reset_auto)

    # 5. Repeated training entry cycle.
    def check_cycle(text, result):
        cycles = re.findall(r'\[MvpCycle\] cycle=(\d+) entry=\d+ now=\d+ running=True', text)
        require(cycles == ['1', '2'], f'cycles={cycles}')
    case('training-cycles', ['--ui-auto-start=training', '--ui-training-cycles=2',
                             '--ui-quit-frame=1500'], check_cycle, timeout=180)

    # 6. Recording and loop playback via F7/F9 hotkeys (logic-frame recording).
    keys = taps([520], 'F7') + taps([660], 'F7') + taps([700], 'F9') + taps([860], 'F9')
    def check_record(text, result):
        require('[MvpTraining] record-start ' in text, 'record did not start')
        match = re.search(r'\[MvpTraining\] record-stop frames=(\d+)', text)
        require(match and int(match.group(1)) > 0, 'record did not capture frames')
        require('playback-start loop=true' in text, 'loop playback did not start')
        require('playback-stop' in text, 'loop playback did not stop')
        require('p2bits=Left' in text, 'recorded dummy input was not walking')
    case('record-playback', ['--ui-auto-start=training', '--training-stance=WalkToward',
                             '--training-audit', '--ui-quit-frame=960'] + keys, check_record)

    # 7. R14 AI drives the dummy through ordinary inputs.
    def check_ai(text, result):
        require('[MvpTraining] dummy stance=Ai guard=Never' in text, 'AI stance not selected')
        require('stance=Ai' in text, 'training audit did not use AI')
        health = [int(m.group(1)) for m in re.finditer(r'p1health=(\d+)', text)]
        outcomes = re.findall(r'outcome1=(\w+)', text)
        require((health and min(health) < 1000) or 'Hit' in outcomes,
                'AI dummy never landed a hit')
    case('dummy-ai', ['--ui-auto-start=training', '--training-stance=Ai', '--training-audit',
                      '--ui-quit-frame=1500'], check_ai, timeout=180)

    # 8. Guard modes: standing/crouch/smart/first-hit after a real low attack.
    guard_keys = taps([350], 'S', hold=170) + taps([380], 'I', hold=4)
    for guard, expect_block in (('smart', True), ('crouch', True), ('never', False), ('always', False)):
        def check_guard(text, result, expect_block=expect_block):
            require(f'guard={guard.capitalize()}' in text or f'guard={guard.title()}' in text
                    or f'guard={guard[0].upper() + guard[1:]}' in text, f'guard {guard} not logged')
            require(('outcome0=Block' in text) == expect_block,
                    f'{guard}: unexpected block outcome')
            health = [int(m.group(1)) for m in re.finditer(r'p2health=(\d+)', text)]
            if expect_block:
                require(health and min(health) == 1000, f'{guard}: dummy took damage while blocking')
            else:
                require(health and min(health) < 1000, f'{guard}: dummy did not take damage')
        case(f'guard-{guard}', ['--ui-auto-start=training', '--training-spot=2',
                                f'--ui-training-guard={guard}', '--training-audit',
                                '--ui-quit-frame=800'] + guard_keys, check_guard)

    # 9. Dynamic move list: categories, scroll clamp, seat switch, screenshots.
    keys = taps([520], 'Escape') + taps([540, 560], 'Up')
    keys += taps([750], 'Enter')  # Normal
    keys += taps([780, 800, 820], 'Right')  # CommandNormal, Special, Super
    keys += taps([840 + i * 6 for i in range(40)], 'Down')  # clamp after final Super
    keys += taps([1100], 'Enter')  # switch to dummy seat
    keys += taps([1120, 1140], 'Right')  # CommandNormal, Special

    def check_movelist(text, result):
        require('[MvpPause] move-list' in text, 'move list did not open')
        require('move-list seat=0 category=CommandNormal' in text, 'P1 command normal switch failed')
        require('move-list seat=0 category=Special' in text, 'P1 category switch failed')
        require('move-list seat=0 category=Super' in text, 'P1 super category switch failed')
        require('move-list seat=1' in text, 'seat switch failed')
        require('move-list seat=1 category=Special' in text, 'P2 category switch failed')
        scrolls = re.findall(r'\[MvpTraining\] move-list scroll seat=0 offset=(\d+) max=(\d+)', text)
        require(scrolls, 'move list did not scroll')
        require(all(int(offset) <= int(maximum) for offset, maximum in scrolls), 'scroll exceeded list end')
        require(int(scrolls[-1][0]) == int(scrolls[-1][1]) and len(scrolls) == int(scrolls[-1][1]),
                f'scroll did not clamp at end: {scrolls}')
        require(result['shots'], 'missing move list screenshot')
    case('move-list', ['--ui-auto-start=training', '--ui-quit-frame=1200',
                       '--ui-shot-frames=770,1080,1160'] + keys, check_movelist)

    # 10. Input test ignores battle keys and exits only via menu back/Escape.
    keys = taps([20], 'Enter')
    keys += taps([40, 50, 60, 70], 'Down') + taps([90], 'Enter')  # Settings
    keys += taps([110 + i * 10 for i in range(13)], 'Down') + taps([260], 'Enter')  # InputTest
    keys += taps([300], 'J') + taps([380], 'Escape')
    def check_input_test(text, result):
        screens = re.findall(r'\[MvpScreen\] (\w+)', text)
        require(screens == ['Title', 'MainMenu', 'Settings', 'InputTest', 'Settings'], f'screens={screens}')
    case('input-test-exit', ['--ui-quit-frame=460'] + keys, check_input_test)

    # 11. Different resolutions still lay out and run.
    def check_resolution(text, result):
        require('[TrainingAudit]' in text and result['shots'], 'training did not render')
    for size in ('960x540', '1600x900'):
        case(f'resolution-{size}', ['--ui-auto-start=training', '--training-audit',
                                    f'--ui-initial-window={size}', '--ui-quit-frame=520',
                                    '--ui-shot-frames=450'], check_resolution)

    after = profile_hashes()
    summary = {
        'date': date.today().isoformat(),
        'package': {'hashes': hashes, 'combinedSha256': combined},
        'userProfileUnchanged': before == after,
        'cases': results,
    }
    (out / 'summary.json').write_text(json.dumps(summary, ensure_ascii=False, indent=2) + '\n',
                                      encoding='utf-8')
    failed = [r for r in results if r['status'] != 'verified']
    print(f'cases={len(results)} failed={len(failed)} combined={combined[:12]} '
          f'profileUnchanged={before == after}')
    if failed or before != after:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
