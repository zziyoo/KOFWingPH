"""Apply the D1 original-contract corrections to the imported Terry profiles.

- Air State 630 keeps Clsn1 for 14 ticks (AIR 630, seven 2-tick elements).
- Normal dodge States 700/700N/710 have PlayerPush=0 but no strike invulnerability
  (original HitBy still allows SCA/NT/ST/HT); guard-cancel invulnerability is D6.

Usage:
  python tools/MvpDValidation/apply_d1_contract.py [--write]
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PROFILES = (
    ROOT / 'data' / 'characters' / 'terry98-stage32-default' / 'default.fighter.json',
    ROOT / 'data' / 'characters' / 'terry98-stage33-mode2' / 'mode2.fighter.json',
)
DODGES = {'TerryDodgeForward700', 'TerryDodgeForward700N', 'TerryDodgeBack710'}


def patch(path: Path, write: bool) -> list[str]:
    data = json.loads(path.read_text(encoding='utf-8'))
    changes = []
    for move in data['moves']:
        move_id = move['moveId']
        if move_id == 'TerryAirHeavyPunch630':
            if move.get('activeFrames') != 14:
                changes.append(f'{path.name}:630 active {move.get("activeFrames")} -> 14')
                move['activeFrames'] = 14
            for attack in move.get('attacks', []):
                if attack.get('lastActiveFrame') != 13:
                    changes.append(f'{path.name}:630 lastActive {attack.get("lastActiveFrame")} -> 13')
                    attack['lastActiveFrame'] = 13
            target = move['startupFrames'] + move['activeFrames'] + move['recoveryFrames']
            timeline = move['hurtboxTimeline']
            total = sum(entry['frames'] for entry in timeline)
            if total < target:
                # Original AIR 630 uses seven 2-tick Clsn2 elements; extend the
                # active hurtbox with copies of the extended active boxes.
                active_boxes = timeline[-2]['boxes'] if len(timeline) > 1 else timeline[-1]['boxes']
                deficit = target - total
                extra = [{'frames': 2, 'boxes': active_boxes} for _ in range(deficit // 2)]
                if deficit % 2:
                    extra.append({'frames': 1, 'boxes': active_boxes})
                timeline[-1:-1] = extra
                changes.append(f'{path.name}:630 hurtbox {total} -> {target} frames')
        if move_id in DODGES and 'invulnerableFrames' in move:
            changes.append(f'{path.name}:{move_id} invulnerableFrames '
                           f'{move["invulnerableFrames"]} -> removed')
            del move['invulnerableFrames']
    if write and changes:
        path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--write', action='store_true')
    args = parser.parse_args()
    changes = []
    for path in PROFILES:
        changes += patch(path, args.write)
    for change in changes:
        print(change)
    print(f'{len(changes)} changes' + ('' if args.write else ' (dry run)'))


if __name__ == '__main__':
    main()
