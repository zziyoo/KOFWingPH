"""D0-A real-window evidence for Terry's five air attacks.

Runs the normal game entry (Game.tscn, Vulkan) with frozen default bindings.
Phase 1: logic-frame scheduled inputs + presentation audits, no screenshots.
Phase 2: identical inputs without audits; screenshots taken at the authoritative
logic frames found in phase 1 (hit, hitstop, landing, attack start).

Usage:
  python tools/MvpDValidation/d0_air_evidence.py --godot <Godot console exe>
"""

from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build' / 'mvp-d0-air'
SHOTS = ROOT / 'docs' / 'mvp-d' / 'screenshots' / 'air'

# Frozen default bindings: P1 LP=J, LK=U, HP=K, HK=I, CD=P, jump=W, forward=D,
# back=A, AB=O; P2 confirm=Comma.
MOVES = {
    'JA': 'J',
    'JB': 'U',
    'JC': 'K',
    'JD': 'I',
    'JCD': 'P',
}
EXPECTED_ACTION = {'JA': 600, 'JB': 610, 'JC': 630, 'JD': 640, 'JCD': 650}

def scheme(situation: str, key: str, move: str = 'JA', contact: int | None = None) -> list[str]:
    """Logic-frame input schedule for one situation."""
    common: list[str] = []
    press = 118 if move == 'JCD' else 132
    cross_press = 214 if move == 'JCD' else 220
    if situation == 'hit':
        # Release the direction before the attack: holding D at J would match the
        # ground BackKnuckle command and suppress the AirAttack until landing.
        schedule = ['100:down:D', '100:down:W', '110:up:W',
                    f'{press}:down:' + key, f'{press + 3}:up:' + key, '120:up:D']
    elif situation == 'guard':
        # High jump so the active frames can cover the last low ticks before landing.
        guard_press = 186 if move == 'JCD' else (199 if move == 'JC' else 198)
        # P2 stops retreating early so P1 can close the initial gap; guard is
        # re-applied shortly before contact instead of walking away from the jump.
        schedule = ['90:down:Right', '90:down:D', '110:up:Right', '160:up:D',
                    '165:down:W', '175:up:W',
                    '190:down:Right',
                    f'{guard_press}:down:' + key, f'{guard_press + 10}:up:' + key,
                    '240:up:Right']
    elif situation == 'whiff':
        schedule = ['100:down:A', '100:down:W', '110:up:W',
                    f'{press}:down:' + key, f'{press + 3}:up:' + key, '150:up:A']
    elif situation == 'cross':
        # AB finishes behind the target. Jump straight up and attack on the
        # descent; the flipped facing keeps the target inside the hitbox.
        jump_press = 228 if move == 'JCD' else (241 if move == 'JC' else 240)
        schedule = ['80:down:D', '150:up:D', '155:down:O', '165:up:O',
                    '205:down:W', '215:up:W',
                    f'{jump_press}:down:' + key, f'{jump_press + 6}:up:' + key]
    else:
        raise ValueError(situation)
    return common + ['--ui-logic-key=' + step for step in schedule]


def run(godot: Path, name: str, extra: list[str], quit_frame: int,
        training: bool = False) -> str:
    folder = OUT / name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    command = [
        str(godot), '--path', str(ROOT),
        '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
        '--audio-driver', 'Dummy', '--', '--ui-maxfps=60', '--ui-logic',
        '--frozen-default-bindings',
        '--ui-auto-start=' + ('training' if training else 'duel'),
        f'--ui-shot-dir={folder.as_posix()}',
        f'--ui-quit-frame={quit_frame}', *extra,
    ]
    log = folder / 'run.log'
    with log.open('wb') as stream:
        result = subprocess.run(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=180)
    text = log.read_bytes().decode('utf-8', errors='replace')
    if result.returncode != 0:
        raise RuntimeError(f'{name}: Godot exit {result.returncode}; {log}')
    for line in text.splitlines():
        if line.startswith(('ERROR:', 'SCRIPT ERROR:')):
            raise RuntimeError(f'{name}: {line}')
    return text


def rows(text: str, tag: str) -> list[str]:
    return [line for line in text.splitlines() if line.startswith('[' + tag + ']')]


def audit(godot: Path, situation: str, key: str, move: str, contact: int | None = None) -> dict:
    name = f'{situation}-audit'
    text = run(godot, name, scheme(situation, key, move, contact) + [
        '--sprite-frame-audit', '--move-audit', '--visual-audit',
        '--ui-shot-frames=1'], 900, False)
    if '[MvpScreen] Battle' not in text:
        raise RuntimeError(f'{situation}: battle never started')
    p1: dict[int, dict] = {}
    for line in rows(text, 'MoveAudit'):
        match = re.search(r'logic=(\d+) fighter=0 .*?state=(\w+) move=(\S*) elapsed=(\d+) .*?'
                          r'stop=(\d+).*?facing=(\w+) x=(-?\d+) y=(-?\d+)', line)
        if not match:
            continue
        logic = int(match.group(1))
        p1[logic] = {
            'state': match.group(2), 'move': match.group(3), 'elapsed': int(match.group(4)),
            'stop': int(match.group(5)), 'facing': match.group(6),
            'x': int(match.group(7)) / 65536, 'y': int(match.group(8)) / 65536,
        }
    attack = {logic: row for logic, row in p1.items() if row['state'] == 'AirAttack'}
    landing = {logic: row for logic, row in p1.items()
               if row['state'] == 'Landing' or row['state'] == 'Standing'
               and logic > (min(attack) if attack else 10 ** 9)}
    events: list[dict] = []
    for line in rows(text, 'VisualAudit'):
        frame = int(re.search(r'frame=(\d+)', line).group(1))
        for kind in ('Hit', 'Blocked'):
            if f'Type = {kind},' in line:
                events.append({'logic': frame, 'type': kind})
        if events and events[-1]['logic'] != frame:
            pass
    hitstop = [logic for logic, row in attack.items() if row['stop'] > 0]
    clip = {}
    for line in rows(text, 'SpriteFrameAudit'):
        if 'fighter=0' not in line or 'state=AirAttack' not in line:
            continue
        logic = int(re.search(r'logic=(\d+)', line).group(1))
        action = re.search(r'action=(\d+)', line)
        if action:
            clip[logic] = int(action.group(1))
    start = min(attack) if attack else -1
    end = max(attack) if attack else -1
    land = next((logic for logic in sorted(landing) if logic > end), -1)
    first_event = next((event for event in events if event['logic'] >= start), None) \
        if start >= 0 else None
    return {
        'situation': situation, 'move': attack.get(start, {}).get('move'),
        'attack_start': start, 'attack_end': end, 'landing': land,
        'event': first_event, 'hitstop': hitstop,
        'actions': sorted(set(clip.values())),
        'clip_action_by_logic': {str(k): v for k, v in sorted(clip.items())},
        'p1_at_event': p1.get(first_event['logic']) if first_event else None,
        'p1_at_landing': p1.get(land) if land >= 0 else None,
    }


def capture(godot: Path, situation: str, key: str, move: str, evidence: dict,
            contact: int | None = None) -> dict:
    points = set()
    event = evidence.get('event')
    if event:
        points.update({event['logic'], event['logic'] + 2, event['logic'] + 5})
    if evidence['attack_start'] >= 0:
        points.update({evidence['attack_start'] + 2, evidence['attack_end']})
    if evidence['landing'] >= 0:
        points.add(evidence['landing'])
    points = sorted(p for p in points if p >= 0)
    name = f'{situation}-visual'
    text = run(godot, name, scheme(situation, key, move, contact) +
               ['--ui-shot-logic=' + ','.join(map(str, points))], 900, False)
    files = sorted(p.name for p in (OUT / name).glob('*.png'))
    states = {}
    for filename in files:
        match = re.search(r'state-(\d+)\.png$', filename)
        if match:
            states[int(match.group(1))] = filename
    return {'points': points, 'files': files, 'by_logic': states}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--situation', action='append',
                        choices=['hit', 'guard', 'whiff', 'cross'])
    parser.add_argument('--move', action='append', choices=list(MOVES))
    parser.add_argument('--contact', type=int)
    args = parser.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    SHOTS.mkdir(parents=True, exist_ok=True)
    situations = args.situation or ['hit', 'guard', 'whiff', 'cross']
    moves = args.move or list(MOVES)
    report = {'godot': args.godot.name, 'moves': {}, 'checks': []}
    for move in moves:
        key = MOVES[move]
        report['moves'][move] = {'key': key, 'expectedAction': EXPECTED_ACTION[move],
                                 'situations': {}}
        contact = args.contact
        for situation in situations:
            evidence = audit(args.godot, situation, key, move, contact)
            if situation == 'hit' and evidence['event']:
                contact = evidence['event']['logic']
            visual = capture(args.godot, situation, key, move, evidence, contact)
            evidence['visual'] = visual
            report['moves'][move]['situations'][situation] = evidence
            action_ok = EXPECTED_ACTION[move] in evidence['actions']
            if situation in ('hit', 'guard', 'cross'):
                expected = 'Hit' if situation != 'guard' else 'Blocked'
                event_ok = bool(evidence['event'] and evidence['event']['type'] == expected)
            else:
                event_ok = evidence['event'] is None
            check = {
                'move': move, 'situation': situation,
                'attackActionOk': action_ok,
                'eventOk': event_ok,
                'event': evidence['event'],
                'moveId': evidence['move'],
                'attackStart': evidence['attack_start'],
                'landing': evidence['landing'],
                'hitstopFrames': len(evidence['hitstop']),
                'captureFrames': evidence['visual']['by_logic'],
            }
            report['checks'].append(check)
            status = 'PASS' if action_ok and event_ok and evidence['landing'] >= 0 else 'FAIL'
            print(f'{move} {situation}: {status} move={evidence["move"]} '
                  f'action={sorted(set(evidence["actions"]))} event={evidence["event"]} '
                  f'hitstop={len(evidence["hitstop"])} landing={evidence["landing"]} '
                  f'shots={sorted(visual["by_logic"])}', flush=True)
            if status == 'PASS':
                event_logic = evidence['event']['logic'] if evidence['event'] else None
                picks = []
                if event_logic is not None:
                    picks.append(('hit', event_logic))
                    if situation == 'hit':
                        picks.append(('hitstop', event_logic + 2))
                if evidence['attack_start'] >= 0:
                    picks.append(('attack', evidence['attack_start'] + 2))
                if evidence['landing'] >= 0:
                    picks.append(('landing', evidence['landing']))
                for label, logic in picks:
                    nearest = min(visual['by_logic'], key=lambda value: abs(value - logic)) \
                        if visual['by_logic'] else None
                    if nearest is None:
                        continue
                    source = OUT / f'{situation}-visual' / visual['by_logic'][nearest]
                    target = SHOTS / f'{move}-{situation}-{label}.png'
                    shutil.copyfile(source, target)
    path = ROOT / 'docs' / 'mvp-d' / 'evidence.json'
    existing = {}
    if path.is_file():
        existing = json.loads(path.read_text(encoding='utf-8'))
    previous = existing.get('air', {})
    previous_moves = previous.get('moves', {})
    previous_moves.update(report['moves'])
    kept_checks = [check for check in previous.get('checks', [])
                   if check['move'] not in report['moves']]
    report['moves'] = previous_moves
    report['checks'] = kept_checks + report['checks']
    existing['air'] = report
    path.write_text(json.dumps(existing, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    failures = [c for c in report['checks'] if not (c['attackActionOk'] and c['eventOk'])]
    print(f'{len(report["checks"])} checks, {len(failures)} failed', flush=True)
    raise SystemExit(1 if failures else 0)


if __name__ == '__main__':
    main()
