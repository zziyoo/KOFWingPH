"""D0-C evidence: held Up must jump only after legal control return.

Covers standing/crouching normals, close-range hit, guard, whiff, a special move,
HitStop, and a side-switch sample. Early release is the negative sample.
"""

from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build' / 'mvp-d0-jump'

CASES = {
    'lp-whiff-held': {
        'schedule': ['100:down:J', '103:up:J', '108:down:W'],
        'jump': True, 'event': None,
    },
    'hp-whiff-early': {
        'schedule': ['100:down:K', '112:up:K', '112:down:W', '114:up:W'],
        'jump': False, 'event': None,
    },
    'hp-whiff-held': {
        'schedule': ['100:down:K', '108:up:K', '110:down:W', '240:up:W'],
        'jump': True, 'event': None,
    },
    'crouch-lk-held': {
        'schedule': ['100:down:S', '105:down:U', '112:up:U', '114:up:S', '114:down:W',
                     '240:up:W'],
        'jump': True, 'event': None,
    },
    'rising-held': {
        'schedule': ['90:down:D', '96:up:D', '98:down:S', '102:down:D',
                     '104:down:K', '112:up:K', '114:up:S', '114:up:D',
                     '118:down:W', '280:up:W'],
        'jump': True, 'event': None, 'move': 'RisingTackle',
    },
    'lp-hit-held': {
        'schedule': ['80:down:D', '118:up:D', '120:down:J', '128:up:J',
                     '130:down:W', '280:up:W'],
        'jump': True, 'event': 'Hit',
    },
    'lp-hit-early': {
        'schedule': ['80:down:D', '118:up:D', '120:down:J', '128:up:J',
                     '130:down:W', '140:up:W'],
        'jump': False, 'event': 'Hit',
    },
    'lp-guard-held': {
        'schedule': ['80:down:Right', '80:down:D', '170:up:D',
                     '180:down:J', '190:up:J', '192:down:W',
                     '300:up:W', '300:up:Right'],
        'jump': True, 'event': 'Blocked',
    },
    'ab-side-held': {
        'schedule': ['80:down:D', '150:up:D', '155:down:O', '165:up:O',
                     '205:down:J', '215:up:J', '218:down:W', '340:up:W'],
        'jump': True, 'event': 'Hit', 'move': 'SideSwitch',
    },
}


def run(godot: Path, name: str, schedule: list[str], guard: bool = False) -> str:
    folder = OUT / name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    command = [
        str(godot), '--path', str(ROOT), '--rendering-method', 'forward_plus',
        '--rendering-driver', 'vulkan', '--audio-driver', 'Dummy', '--',
        '--ui-maxfps=60', '--ui-logic', '--frozen-default-bindings',
        '--ui-auto-start=duel', f'--ui-shot-dir={(folder / "shots").as_posix()}',
        '--ui-shot-frames=1', '--ui-quit-frame=600', '--move-audit', '--visual-audit',
        *['--ui-logic-key=' + step for step in schedule],
    ]
    log = folder / 'run.log'
    with log.open('wb') as stream:
        result = subprocess.run(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=180)
    text = log.read_bytes().decode('utf-8', errors='replace')
    if result.returncode != 0:
        raise RuntimeError(f'{name}: exit {result.returncode}; {log}')
    return text


def parse(text: str) -> dict:
    p1: dict[int, dict] = {}
    for line in text.splitlines():
        if not line.startswith('[MoveAudit]') or 'fighter=0' not in line:
            continue
        logic = int(re.search(r'logic=(\d+)', line).group(1))
        state = re.search(r'state=(\w+)', line).group(1)
        move = re.search(r'move=(\S+)', line).group(1)
        stop = int(re.search(r'stop=(\d+)', line).group(1))
        p1[logic] = {'state': state, 'move': move, 'stop': stop}
    events = []
    for line in text.splitlines():
        if not line.startswith('[VisualAudit]'):
            continue
        frame = int(re.search(r'frame=(\d+)', line).group(1))
        for kind in ('Hit', 'Blocked'):
            if f'Type = {kind},' in line:
                events.append((frame, kind))
    move_states = {'Startup', 'Active', 'Recovery'}
    spans = []
    start = None
    for logic in sorted(p1):
        row = p1[logic]
        if row['state'] in move_states:
            if start is None:
                start = logic
        elif start is not None:
            spans.append((start, logic - 1, p1[start]['move']))
            start = None
    if start is not None:
        spans.append((start, max(p1), p1[start]['move']))
    jump = [logic for logic in sorted(p1)
            if p1[logic]['state'] in ('PreJump', 'Airborne')]
    hitstop = [logic for logic in sorted(p1) if p1[logic]['stop'] > 0]
    return {'rows': p1, 'spans': spans, 'jumps': jump, 'events': events,
            'hitstop': hitstop}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--case', action='append', choices=list(CASES))
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    report = {'cases': [], 'checks': []}
    for name in (args.case or list(CASES)):
        spec = CASES[name]
        text = run(args.godot, name, spec['schedule'])
        if '[MvpScreen] Battle' not in text:
            raise RuntimeError(f'{name}: battle never started')
        parsed = parse(text)
        span = parsed['spans'][-1] if parsed['spans'] else None
        move_end = span[1] if span else -1
        jump_after = [logic for logic in parsed['jumps'] if logic > move_end] if span else []
        jump_before = [logic for logic in parsed['jumps'] if span and logic <= move_end]
        events = [kind for _, kind in parsed['events']]
        expected_event = spec['event']
        if expected_event is None:
            event_ok = not events
        else:
            event_ok = expected_event in events
        move_ok = span is not None
        if spec.get('move') == 'RisingTackle':
            move_ok = bool(span and 'RisingTackle' in span[2])
        elif spec.get('move') == 'SideSwitch':
            move_ok = bool(span)
        if spec['jump']:
            jump_ok = bool(jump_after) and not jump_before
        else:
            jump_ok = not jump_after and not jump_before
        check = {
            'case': name,
            'pass': event_ok and move_ok and jump_ok,
            'moveSpan': span,
            'jumpBefore': jump_before[:5],
            'jumpAfter': jump_after[:5],
            'jumpCount': len(jump_after),
            'events': parsed['events'],
            'hitstopFrames': len(parsed['hitstop']),
            'expectJump': spec['jump'],
        }
        report['cases'].append({**check, 'rows': len(parsed['rows'])})
        report['checks'].append(check)
        print(f'{name}: {"PASS" if check["pass"] else "FAIL"} span={span} '
              f'jumpAfter={jump_after} before={jump_before} events={parsed["events"]} '
              f'hitstop={len(parsed["hitstop"])}', flush=True)
    path = ROOT / 'docs' / 'mvp-d' / 'evidence.json'
    existing = json.loads(path.read_text(encoding='utf-8')) if path.is_file() else {}
    previous = existing.get('jump', {})
    previous_cases = {case['case']: case for case in previous.get('cases', [])}
    for case in report['cases']:
        previous_cases[case['case']] = case
    previous_checks = {check['case']: check for check in previous.get('checks', [])}
    for check in report['checks']:
        previous_checks[check['case']] = check
    report['cases'] = list(previous_cases.values())
    report['checks'] = list(previous_checks.values())
    existing['jump'] = report
    path.write_text(json.dumps(existing, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    failures = [check for check in report['checks'] if not check['pass']]
    raise SystemExit(1 if failures else 0)


if __name__ == '__main__':
    main()
