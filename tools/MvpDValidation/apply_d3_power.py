"""Apply original Terry HitDef getpower/givepower values to game fighter profiles.

Reads the pinned Terry-N.cns / Terry.cns read-only, extracts each Statedef's
HitDef power formula base values, and maps them to moves by the numeric State
suffix in the move id. fvar(8) is the wrapper mode scale (default 1); var(40)
is the original Mode 2 / MAX suppression flag (default 0), so the base values
are used here. Both hit and guard use the same original getpower pair.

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


def base_value(expression: str) -> int:
    # floor(ifelse(var(40),0,6)*fvar(8)) -> 6; floor(1*fvar(8)) -> 1
    match = re.search(r'ifelse\s*\([^,]+,\s*\d+\s*,\s*(\d+)\s*\)', expression)
    if match:
        return int(match.group(1))
    match = re.search(r'floor\s*\(\s*(\d+)', expression)
    if match:
        return int(match.group(1))
    number = re.search(r'\d+', expression)
    return int(number.group(0)) if number else 0


def parse_power() -> dict[int, list[tuple[int, int]]]:
    states: dict[int, list[tuple[int, int]]] = {}
    for name in ('Terry-N.cns', 'Terry.cns'):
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
                get = base_value(found.group(1))
                continue
            found = GIVE.match(line)
            if found:
                give = base_value(found.group(1))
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
        if not powers:
            continue
        for index, attack in enumerate(move.get('attacks') or []):
            get, give = powers[index] if index < len(powers) else powers[-1]
            if get == 0 and give == 0:
                continue
            fields = {
                'getPowerHit': get,
                'getPowerGuard': get,
                'givePowerHit': give,
                'givePowerGuard': give,
            }
            for key, value in fields.items():
                if attack.get(key) != value:
                    changes.append(f'{path.name}:{move["moveId"]}[{index}] {key} -> {value}')
                    attack[key] = value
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
