"""D0-B evidence: AB dodge passes through via original PlayerPush=0.

Verifies both seats, simultaneous dodge, far/closing distance, stage edge clamp,
push restoration, and an attack during the dodge window. Throw interaction is
recorded as pending until the D5 throw work lands.
"""

from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'build' / 'mvp-d0-ab'
STAGE = json.loads((ROOT / 'data' / 'stages' / 'wing-twin-dragon-tower.json')
                   .read_text(encoding='utf-8'))
PLAY_RIGHT = STAGE['playBounds']['right']
PLAY_LEFT = STAGE['playBounds']['left']

CASES = {
    'forward-close': {
        'schedule': ['80:down:D', '150:up:D', '155:down:O', '157:up:O'],
        'expect_cross': True,
    },
    'back-close': {
        'schedule': ['80:down:D', '150:up:D', '155:down:L', '157:up:L'],
        'expect_cross': True, 'seat': 1,
    },
    'simultaneous': {
        'schedule': ['80:down:D', '150:up:D',
                     '155:down:O', '157:up:O', '155:down:L', '157:up:L'],
        'expect_cross': True, 'both': True,
    },
    'forward-far': {
        'schedule': ['100:down:O', '102:up:O'],
        'expect_cross': False,
    },
    'edge-clamp': {
        'schedule': ['80:down:D', '260:up:D', '262:down:O', '264:up:O'],
        'expect_cross': False, 'edge': True,
    },
    'dodge-vs-attack': {
        # P2 punches into P1's normal dodge. Original 700/710 has no strike
        # invulnerability, so the hit must land and stop the cross.
        'schedule': ['80:down:D', '118:up:D', '120:down:O', '128:up:O',
                     '118:down:Period', '128:up:Period'],
        'expect_cross': False, 'attack': True, 'expect_damage': True,
    },
    'dodge-vs-attack-d1': {
        'schedule': ['80:down:D', '118:up:D', '120:down:O', '128:up:O',
                     '118:down:Period', '128:up:Period'],
        'expect_cross': False, 'attack': True, 'expect_damage': True,
    },
}


def run(godot: Path, name: str, schedule: list[str]) -> str:
    folder = OUT / name
    if folder.exists():
        shutil.rmtree(folder)
    folder.mkdir(parents=True)
    command = [
        str(godot), '--path', str(ROOT), '--rendering-method', 'forward_plus',
        '--rendering-driver', 'vulkan', '--audio-driver', 'Dummy', '--',
        '--ui-maxfps=60', '--ui-logic', '--frozen-default-bindings',
        '--ui-auto-start=duel', f'--ui-shot-dir={(folder / "shots").as_posix()}',
        '--ui-shot-frames=1', '--ui-quit-frame=700', '--move-audit', '--visual-audit',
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


def positions(text: str) -> tuple[dict[int, float], dict[int, float]]:
    p1: dict[int, float] = {}
    p2: dict[int, float] = {}
    for line in text.splitlines():
        if not line.startswith('[MoveAudit]'):
            continue
        logic = int(re.search(r'logic=(\d+)', line).group(1))
        x = int(re.search(r' x=(-?\d+)', line).group(1)) / 65536
        if 'fighter=0' in line:
            p1[logic] = x
        elif 'fighter=1' in line:
            p2[logic] = x
    return p1, p2


def dodge_spans(text: str, seat: int) -> list[tuple[int, int]]:
    spans = []
    start = None
    rows = {}
    for line in text.splitlines():
        if not line.startswith('[MoveAudit]') or f'fighter={seat}' not in line:
            continue
        logic = int(re.search(r'logic=(\d+)', line).group(1))
        move = re.search(r'move=(\S+)', line).group(1)
        rows[logic] = move
    for logic in sorted(rows):
        if rows[logic].startswith('TerryDodge'):
            if start is None:
                start = logic
        elif start is not None:
            spans.append((start, logic - 1))
            start = None
    if start is not None:
        spans.append((start, max(rows)))
    return spans


def health(text: str) -> dict[str, dict[int, int]]:
    result = {'p1': {}, 'p2': {}}
    for line in text.splitlines():
        if not line.startswith('[VisualAudit]'):
            continue
        frame = int(re.search(r'frame=(\d+)', line).group(1))
        result['p1'][frame] = int(re.search(r'p1=(\d+)', line).group(1))
        result['p2'][frame] = int(re.search(r'p2=(\d+)', line).group(1))
    return result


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
        p1, p2 = positions(text)
        seat = spec.get('seat', 0)
        spans = dodge_spans(text, seat)
        if spec.get('both'):
            spans = dodge_spans(text, 0) + dodge_spans(text, 1)
        span = spans[0] if spans else None
        evidence = {'case': name, 'spans': spans}
        checks = {}
        if span:
            start, end = span
            if spec.get('both'):
                xs = [(p1.get(l), p2.get(l)) for l in range(start, end + 1)]
                crossed = any(a is not None and b is not None and a > b for a, b in xs)
                evidence['swapSamples'] = xs[:1] + xs[-1:]
            else:
                before = p1.get(start - 1), p2.get(start - 1)
                during = [(p1.get(l), p2.get(l)) for l in range(start, end + 1)]
                after = p1.get(end + 10), p2.get(end + 10)
                advanced = (p1 if seat == 0 else p2)
                others = p2 if seat == 0 else p1
                crossed = any(advanced.get(l) is not None and others.get(l) is not None and
                              (advanced[l] - others[l]) * (before[0] - before[1]) < 0
                              for l in range(start, end + 1))
                evidence.update({'before': before, 'after': after})
            evidence['crossed'] = crossed
            checks['crossing'] = crossed == spec['expect_cross']
            if len(spans) == 1 and seat == 0:
                distance = abs(p1.get(end + 10, 0) - p2.get(end + 10, 0))
                checks['pushRestored'] = distance >= 20
                evidence['separationAfter'] = distance
        else:
            checks['crossing'] = not spec['expect_cross']
            evidence['crossed'] = False
        if spec.get('edge'):
            maximum = max(p1.values()) if p1 else 0
            minimum = min(p1.values()) if p1 else 0
            checks['edgeClamp'] = maximum <= PLAY_RIGHT + 0.5 and minimum >= PLAY_LEFT - 0.5
            evidence.update({'maxX': maximum, 'minX': minimum,
                             'bounds': [PLAY_LEFT, PLAY_RIGHT]})
        if spec.get('attack'):
            hp = health(text)
            start = span[0] if span else 0
            end = span[1] if span else 0
            damaged = any(hp['p1'].get(l, 1000) < 1000 for l in range(start - 2, end + 3))
            evidence['defenderDamagedDuringDodge'] = damaged
            evidence['player1Health'] = min(hp['p1'].values()) if hp['p1'] else None
            if spec.get('expect_damage') is not None:
                checks['damageDuringDodge'] = damaged == spec['expect_damage']
        evidence['checks'] = checks
        check = {'case': name, 'pass': all(checks.values()), **checks,
                 'crossed': evidence.get('crossed'),
                 'separationAfter': evidence.get('separationAfter'),
                 'defenderDamagedDuringDodge': evidence.get('defenderDamagedDuringDodge')}
        report['cases'].append(evidence)
        report['checks'].append(check)
        print(f'{name}: {"PASS" if check["pass"] else "FAIL"} {evidence}', flush=True)
    path = ROOT / 'docs' / 'mvp-d' / 'evidence.json'
    existing = json.loads(path.read_text(encoding='utf-8')) if path.is_file() else {}
    existing['ab'] = report
    path.write_text(json.dumps(existing, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    failures = [check for check in report['checks'] if not check['pass']]
    raise SystemExit(1 if failures else 0)


if __name__ == '__main__':
    main()
