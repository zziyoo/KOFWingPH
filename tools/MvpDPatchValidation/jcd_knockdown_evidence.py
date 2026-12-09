"""MVP-D-Patch P7 evidence: knockdown visual chain (JCD and ground CD).

Runs training mode with frozen default bindings, drives a real hit, and records
the *defender's* authoritative state plus the sprite clip/action resolved for
every logic frame.

PASS requires, for each scenario, the defender to walk
  AirHitstun -> Knockdown -> Wakeup -> Standing
with launch_Fall / launch_Impact|launch_Lying / launch_Wakeup sprite actions
instead of falling back to the idle pose.

Usage:
  python tools/MvpDPatchValidation/jcd_knockdown_evidence.py --godot <Godot console exe>
"""

from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build' / 'mvp-d-patch1-jcd'
SHOTS = ROOT / 'docs' / 'mvp-d' / 'screenshots' / 'patch1-jcd'

# Frozen default P1 bindings: jump=W, CD shortcut=P.
SCENARIOS = {
    # Standing ground CD connects at the default training distance.
    'ground-cd': ['100:down:P', '103:up:P'],
    # Vertical jump keeps the JCD hitbox over a standing dummy on the descent.
    'jcd': ['100:down:W', '110:up:W', '116:down:P', '119:up:P'],
}

LAUNCH_FALL = 5050
LAUNCH_IMPACT = 5100
LAUNCH_LYING = 5110
LAUNCH_WAKEUP = 5120
LAUNCH_BOUNCE = 5160
LAUNCH_LYING_IMPACT = 5170


def keys(steps: list[str]) -> list[str]:
    return ['--ui-logic-key=' + step for step in steps]


def run(godot: Path, name: str, extra: list[str], quit_frame: int) -> str:
    folder = OUT / name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    command = [
        str(godot), '--path', str(ROOT),
        '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
        '--audio-driver', 'Dummy', '--',
        '--ui-maxfps=60', '--ui-logic', '--frozen-default-bindings',
        '--ui-auto-start=training',
        f'--ui-shot-dir={folder.as_posix()}',
        f'--ui-quit-frame={quit_frame}',
        *extra,
    ]
    log = folder / 'run.log'
    with log.open('wb') as stream:
        result = subprocess.run(command, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT,
                                timeout=240)
    text = log.read_bytes().decode('utf-8', errors='replace')
    if result.returncode != 0:
        raise RuntimeError(f'{name}: Godot exit {result.returncode}; see {log}')
    for line in text.splitlines():
        if line.startswith(('ERROR:', 'SCRIPT ERROR:')):
            raise RuntimeError(f'{name}: {line}')
    return text


def parse_move(text: str) -> dict[int, dict]:
    rows: dict[int, dict] = {}
    for line in text.splitlines():
        if not line.startswith('[MoveAudit]') or 'fighter=1 ' not in line:
            continue
        match = re.search(r'logic=(\d+) fighter=1 .*?state=(\w+) move=(\S*) elapsed=(\d+) '
                          r'phase=(-?\d+) stop=(\d+) stun=(\d+) .*? y=(-?\d+)', line)
        if match:
            rows[int(match.group(1))] = {
                'state': match.group(2), 'move': match.group(3),
                'elapsed': int(match.group(4)), 'stop': int(match.group(6)),
                'stun': int(match.group(7)), 'y': int(match.group(8)) / 65536,
            }
    return rows


def parse_sprite(text: str) -> dict[int, dict]:
    rows: dict[int, dict] = {}
    for line in text.splitlines():
        if not line.startswith('[SpriteFrameAudit]') or 'fighter=1' not in line:
            continue
        logic = re.search(r'logic=(\d+)', line)
        state = re.search(r'state=(\w+)', line)
        clip = re.search(r'clip=(\S+)', line)
        action = re.search(r'action=(\d+)', line)
        if logic and state:
            rows[int(logic.group(1))] = {
                'state': state.group(1),
                'clip': clip.group(1) if clip else '',
                'action': int(action.group(1)) if action else -1,
            }
    return rows


def first(rows: dict[int, dict], state: str, after: int = -1) -> int:
    for logic in sorted(rows):
        if logic > after and rows[logic]['state'] == state:
            return logic
    return -1


def scenario(godot: Path, name: str, schedule: list[str]) -> dict:
    text = run(godot, f'{name}-audit',
               [*keys(schedule), '--sprite-frame-audit', '--move-audit', '--ui-shot-frames=1'], 900)
    if '[MvpScreen] Battle' not in text:
        raise RuntimeError(f'{name}: battle never started')
    move = parse_move(text)
    sprite = parse_sprite(text)

    hit = next((logic for logic in sorted(move) if move[logic]['state'] == 'AirHitstun'), -1)
    knockdown = first(move, 'Knockdown', hit)
    wakeup = first(move, 'Wakeup', knockdown)
    standing = first(move, 'Standing', wakeup)

    def action_at(logic: int) -> int:
        return sprite.get(logic, {}).get('action', -1)

    fall_actions = {action_at(logic) for logic in range(hit, knockdown)} if knockdown > hit else set()
    # 反弹（launch_Bounce）会短暂回到 AirHitstun，只统计真正处于 Knockdown 的帧。
    knockdown_actions = {action_at(logic) for logic in range(knockdown, wakeup)
                         if move.get(logic, {}).get('state') == 'Knockdown'} if wakeup > knockdown else set()
    wake_actions = {action_at(logic) for logic in range(wakeup, standing)} if standing > wakeup else set()
    bounced = any(move.get(logic, {}).get('state') == 'AirHitstun' for logic in range(knockdown, wakeup))

    checks = {
        'air-hitstun-attained': hit >= 0,
        'knockdown-after-air-hitstun': knockdown > hit,
        'wakeup-after-knockdown': wakeup > knockdown,
        'standing-after-wakeup': standing > wakeup,
        'air-hitstun-uses-launch-fall': LAUNCH_FALL in fall_actions,
        'knockdown-uses-ground-actions':
            bool(knockdown_actions) and
            knockdown_actions <= {LAUNCH_IMPACT, LAUNCH_LYING, LAUNCH_BOUNCE, LAUNCH_LYING_IMPACT},
        'knockdown-reaches-lying': LAUNCH_LYING in knockdown_actions,
        'wakeup-uses-launch-wakeup': LAUNCH_WAKEUP in wake_actions,
        'no-idle-fallback-during-chain':
            bool(sprite) and all(action_at(logic) > 0 for logic in range(hit, standing) if logic in sprite),
        'ground-bounce-present': name != 'ground-cd' or bounced,
    }

    points = sorted({p for p in (
        hit, hit + 4,
        knockdown, knockdown + 2, knockdown + 8,
        wakeup, wakeup + 6, standing) if p > 0})
    run(godot, f'{name}-visual', [*keys(schedule), '--ui-shot-logic=' + ','.join(map(str, points))], 900)
    shots = []
    for path in sorted((OUT / f'{name}-visual').glob('*.png')):
        shutil.copy2(path, SHOTS / f'{name}-{path.name}')
        shots.append(path.name)

    return {
        'scenario': name,
        'hit': hit, 'knockdown': knockdown, 'wakeup': wakeup, 'standing': standing,
        'fall_actions': sorted(fall_actions),
        'knockdown_actions': sorted(knockdown_actions),
        'wakeup_actions': sorted(wake_actions),
        'chain': [
            {'logic': logic, **move[logic], **sprite.get(logic, {})}
            for logic in (hit, hit + 4, knockdown, knockdown + 2, knockdown + 8, wakeup, wakeup + 6)
            if logic > 0 and logic in move
        ],
        'checks': checks,
        'screenshots': shots,
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument('--godot', required=True)
    args = parser.parse_args()
    godot = Path(args.godot)
    OUT.mkdir(parents=True, exist_ok=True)
    SHOTS.mkdir(parents=True, exist_ok=True)

    results = []
    failures = []
    for name, schedule in SCENARIOS.items():
        evidence = scenario(godot, name, schedule)
        results.append(evidence)
        for check, ok in evidence['checks'].items():
            print(f'{name} {check}: {"PASS" if ok else "FAIL"}')
            if not ok:
                failures.append(f'{name}.{check}')
        print(f'{name} chain=' + json.dumps(evidence['chain'], ensure_ascii=False))
        print(f'{name} screenshots=' + ','.join(evidence['screenshots']))

    (OUT / 'evidence.json').write_text(json.dumps({'scenarios': results}, indent=2), encoding='utf-8')
    if failures:
        print('FAILED: ' + ','.join(failures))
        return 1
    print('JCD/GROUND-CD KD CHAIN PASS')
    return 0


if __name__ == '__main__':
    sys.exit(main())
