"""Apply original Terry HitDef getpower/givepower values to game fighter profiles.

Reads the pinned Terry-N.cns / Terry.cns read-only, extracts each Statedef's
HitDef power expression, and maps it to moves by the numeric State suffix in
the move id. The active character defines fvar(8) = 15.625 unconditionally in
State -2 (Terry-2-3.cns), so scaled formulas are floored after multiplying by
that factor. var(40) is the original MAX-mode suppression flag (default 0).
Literal values such as State 650's `150,150` are not scaled. Each comma-separated
hit/guard value is evaluated separately.

Usage:
  python tools/MvpDValidation/apply_d3_power.py [--write]
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'local-mugen' / 'stage32-native-engine' / 'chars' / 'terry'
PROFILES = (
    ROOT / 'data' / 'characters' / 'terry98-stage32-default' / 'default.fighter.json',
    ROOT / 'data' / 'characters' / 'terry98-stage33-mode2' / 'mode2.fighter.json',
)

STATE = re.compile(r'^\s*\[Statedef\s+(\d+)\]', re.IGNORECASE)
GET = re.compile(r'^\s*getpower\s*=\s*(.+)$', re.IGNORECASE)
GIVE = re.compile(r'^\s*givepower\s*=\s*(.+)$', re.IGNORECASE)


FVAR8 = 15.625  # Terry-2-3.cns State -2: fvar(8) = 15.625, unconditional


def split_values(expression: str) -> list[str]:
    parts, depth, start = [], 0, 0
    for index, char in enumerate(expression):
        if char == '(':
            depth += 1
        elif char == ')':
            depth -= 1
        elif char == ',' and depth == 0:
            parts.append(expression[start:index])
            start = index + 1
    parts.append(expression[start:])
    return [part.strip() for part in parts]


def evaluate(expression: str) -> int:
    # HitDef power under default var(40)=0: ifelse(var(40),0,N) -> N.
    match = re.search(r'ifelse\s*\([^,]+,\s*\d+\s*,\s*(\d+(?:\.\d+)?)\s*\)', expression)
    if match:
        base = float(match.group(1))
    else:
        match = re.search(r'\d+(?:\.\d+)?', expression)
        base = float(match.group(0)) if match else 0.0
    if 'fvar(8)' in expression:
        base *= FVAR8
    if expression.lstrip().startswith('floor'):
        return int(base)  # floor for nonnegative values
    return int(base)


def parse_power() -> dict[int, list[tuple[int, int]]]:
    states: dict[int, list[tuple[int, int]]] = {}
    for name in ('Terry-N.cns', 'Terry.cns', 'Terry-S.cns'):
        path = SOURCE / name
        current = None
        get = give = 0
        for line in path.read_bytes().decode('latin-1').splitlines():
            state = STATE.match(line)
            if state:
                current = int(state.group(1))
                get = give = 0
                continue
            if current is None:
                continue
            found = GET.match(line)
            if found:
                values = [evaluate(part) for part in split_values(found.group(1))]
                get = values[0] if values else 0
                if len(values) > 1 and values[1] != values[0]:
                    raise ValueError(f'State {current} has distinct getpower hit/guard: {values}')
                continue
            found = GIVE.match(line)
            if found:
                values = [evaluate(part) for part in split_values(found.group(1))]
                give = values[0] if values else 0
                if len(values) > 1 and values[1] != values[0]:
                    raise ValueError(f'State {current} has distinct givepower hit/guard: {values}')
                if get or give:
                    states.setdefault(current, []).append((get, give))
                get = give = 0
    return states


def state_of(move_id: str) -> int | None:
    match = re.search(r'(\d+)$', move_id)
    return int(match.group(1)) if match else None


def patch(path: Path, states: dict[int, list[tuple[int, int]]], write: bool) -> list[str]:
    data = json.loads(path.read_text(encoding='utf-8'))
    changes = []
    for move in data['moves']:
        state = state_of(move['moveId'])
        powers = states.get(state) if state is not None else None
        def apply_power(attack: dict, get: int, give: int, label: str) -> None:
            if get == 0 and give == 0:
                return
            fields = {
                'getPowerHit': get,
                'getPowerGuard': get,
                'givePowerHit': give,
                'givePowerGuard': give,
            }
            for key, value in fields.items():
                if attack.get(key) != value:
                    changes.append(f'{path.name}:{label} {key} -> {value}')
                    attack[key] = value

        if powers:
            for index, attack in enumerate(move.get('attacks') or []):
                get, give = powers[index] if index < len(powers) else powers[-1]
                apply_power(attack, get, give, f'{move["moveId"]}[{index}]')

        # Projectile helpers use root,fvar(8): States 1020/1070 -> 109 hit / 15 give.
        for projectile in move.get('projectiles') or []:
            state = state_of(projectile.get('projectileTypeId') or '')
            helper = states.get(state) if state is not None else None
            if not helper:
                continue
            get, give = helper[0]
            if projectile.get('hit'):
                apply_power(projectile['hit'], get, give, f'{move["moveId"]}.projectile.hit')
            for span in (projectile.get('timeline') or {}).get('hitSpans') or []:
                if span.get('hit'):
                    apply_power(span['hit'], get, give, f'{move["moveId"]}.span.hit')
    if write and changes:
        path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--write', action='store_true')
    args = parser.parse_args()
    states = parse_power()
    print(f'{len(states)} States with getpower/givepower')
    for state in sorted(states):
        print(f'  {state}: {states[state]}')
    changes = []
    for path in PROFILES:
        changes += patch(path, states, args.write)
    for change in changes:
        print(change)
    print(f'{len(changes)} changes' + ('' if args.write else ' (dry run)'))


if __name__ == '__main__':
    main()
