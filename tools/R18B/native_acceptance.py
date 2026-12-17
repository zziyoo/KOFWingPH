"""Exercise the independent R18-B package in Windows Vulkan with isolated user files."""
import argparse
import re
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/R17'))
from r17q_acceptance import Acceptance, key, require, tokens, rows

NAMES = {1100: '弱突进拳', 1110: '强突进拳', 1300: '弱跃进踢', 1310: '强跃进踢'}
TIMING = {1100: (13, 10, 18, 23), 1110: (17, 19, 20, 36), 1300: (5, 12, 21, 25), 1310: (9, 20, 19, 35)}


def mid(state):
    return f'Terry{"BurnKnuckle" if state < 1200 else "CrackShoot"}{state}'


def verify_contacts(text, seat, state, outcome, health):
    """A queued guard key is not proof of a block. Inspect the committed battle events."""
    contacts = []
    for line in text.splitlines():
        if not line.startswith('[VisualAudit] '):
            continue
        for event in re.findall(r'BattleEvent [{] ([^{}]*)[}]', line):
            fields = dict(part.strip().partition(' = ')[::2] for part in event.split(', '))
            if fields.get('Type') not in ('Hit', 'Blocked'):
                continue
            require((fields['SourceFighterId'], fields['TargetFighterId'], fields['MoveId'])
                    == (str(seat), str(1-seat), mid(state)), f'Unexpected contact source: {event}')
            contacts.append((fields['Type'], f"F{fields['Frame']}:{fields['Type']}({fields['Amount']})"))
    observed = [detail for _, detail in contacts]
    if outcome == 'whiff':
        require(not contacts and health == 1000, f'Unexpected contact at whiff distance: {observed}, health={health}')
    else:
        expected = 'Blocked' if outcome == 'guard' else 'Hit'
        require(contacts, f'Expected contact absent: expected={expected}, health={health}')
        require(all(kind == expected for kind, _ in contacts),
                f'Wrong contact outcome: expected={expected}, observed={observed}, health={health}')
        require(health < 1000, f'Target health unchanged after {observed}')
    return observed


def case(suite, mode, state, seat, outcome, corner=False):
    name = f'{mode}-{state}-p{seat+1}-{outcome}' + ('-corner' if corner else '')
    down, back, forward = ('S', 'A', 'D') if seat == 0 else ('Down', 'Right', 'Left')
    button = ({1100: 'J', 1110: 'K', 1300: 'U', 1310: 'I'} if seat == 0 else
              {1100: 'Comma', 1110: 'Period', 1300: 'Slash', 1310: 'Semicolon'})[state]
    cast = 194 if corner else 54
    args = ['--ui-auto-start=pvp', '--ui-auto-stage=wing-twin-dragon-tower', '--ui-quit-frame=620',
            '--move-audit', '--visual-audit', '--sprite-frame-audit', '--audio-audit', '--bound-effect-audit',
            f'--ui-shot-logic={cast+8},{cast+17},{cast+30},{cast+55},{cast+80}']
    args += ['--ui-mode2'] if mode == 'mode2' else ['--ui-p2-default']
    if corner:
        args += key(1, forward, 180, logic=True)
    elif outcome == 'whiff':
        args += key(10, back, 45, logic=True)
        args += key(10, 'Right' if seat == 0 else 'A', 45, logic=True)
    else:
        args += key(10, forward, 22, logic=True)
    args += key(cast-4, down, cast, logic=True) + key(cast-2, back, cast+2, logic=True) + key(cast, button, cast+2, logic=True)
    if outcome == 'guard':
        args += key(cast+2, 'Right' if seat == 0 else 'A', cast+170, logic=True)

    def verify(text, folder):
        moves = tokens(text, 'MoveAudit')
        actor = [r for r in moves if r.get('fighter') == str(seat) and r.get('move') == mid(state)]
        require(actor, 'Physical command did not start')
        require(max(int(r['elapsed']) for r in actor) == sum(TIMING[state][:3])-1, 'Incomplete move timeline')
        target = [r for r in moves if r.get('fighter') == str(1-seat)]
        health = min(int(r['health']) for r in target)
        contacts = verify_contacts(text, seat, state, outcome, health)
        if corner:
            before = [r for r in target if int(r['logic']) < int(actor[0]['logic'])]
            require(before and abs(int(before[-1]['x'])/65536) == 235, 'Target not at stage wall')
        sprites = [r for r in tokens(text, 'SpriteFrameAudit') if r.get('fighter') == str(seat) and r.get('action') in [str(state), str(state+5)]]
        require({r['action'] for r in sprites} == {str(state), str(state+5)}, 'Missing root or landing artwork')
        sounds = [r for r in tokens(text, 'AudioAudit') if r.get('move') == mid(state) and r.get('seat') == str(seat)]
        ticks = {int(r['tick']) for r in sounds}
        require(TIMING[state][3] in ticks, 'Missing landing sound')
        if state < 1200:
            effects = [r for r in tokens(text, 'BoundEffectAudit') if r.get('move') == mid(state) and r.get('fighter') == str(seat)]
            require(effects, 'Missing moving flame')
            for e in effects:
                require(any(int(r['elapsed']) == int(e['tick'])+TIMING[state][0] and r['x'] == e['x'] and r['y'] == e['y'] for r in actor), 'Flame detached from its committed owner pose')
        require(list((folder/'shots').glob('*.png')), 'No captures')
        return {'mode': mode, 'state': state, 'seat': seat, 'outcome': outcome, 'corner': corner,
                'minimumTargetHealth': health, 'contacts': contacts,
                'sampledMoveRows': len(actor), 'spriteRows': len(sprites),
                'soundTicks': sorted(ticks), 'positionBounds': [min(int(r['x'])/65536 for r in actor), max(int(r['x'])/65536 for r in actor)]}
    suite.run(name, args, verify)


def cross_case(suite, mode, seat):
    down, back, forward = ('S', 'A', 'D') if seat == 0 else ('Down', 'Right', 'Left')
    kick, punch = ('I', 'J') if seat == 0 else ('Semicolon', 'Comma')
    other_down = 'Down' if seat == 0 else 'S'
    args = ['--ui-auto-start=pvp', '--ui-quit-frame=620', '--move-audit', '--sprite-frame-audit',
            '--ui-shot-logic=74,80,90,106,130']
    args += ['--ui-mode2'] if mode == 'mode2' else ['--ui-p2-default']
    args += key(1, forward, 35, True) + key(1, other_down, 280, True)
    args += key(50, down, 54, True) + key(52, back, 56, True) + key(54, kick, 56, True)
    # The first move crossed sides. Its new Back direction is the previous Forward.
    args += key(120, down, 124, True) + key(122, forward, 126, True) + key(124, punch, 126, True)

    def verify(text, folder):
        moves = tokens(text, 'MoveAudit')
        actor = [r for r in moves if r.get('fighter') == str(seat)]
        kick_rows = [r for r in actor if r.get('move') == mid(1310)]
        punch_rows = [r for r in actor if r.get('move') == mid(1100)]
        require(kick_rows and punch_rows, 'Missing crossed-side command')
        targets = {r['logic']: r for r in moves if r.get('fighter') == str(1-seat)}
        end = kick_rows[-1]
        crossed = int(end['x']) > int(targets[end['logic']]['x']) if seat == 0 else int(end['x']) < int(targets[end['logic']]['x'])
        require(crossed, 'Strong kick failed to pass crouching target')
        require(punch_rows[0]['facing'] == ('Left' if seat == 0 else 'Right'), 'New input did not use crossed-side facing')
        return {'mode': mode, 'seat': seat, 'kickEndX': int(end['x'])/65536,
                'targetX': int(targets[end['logic']]['x'])/65536, 'nextMoveFacing': punch_rows[0]['facing']}
    suite.run(f'{mode}-p{seat+1}-crossover', args, verify)


def menu(suite, mode):
    args = ['--ui-auto-start=pvp', '--ui-move-list-audit', '--ui-quit-frame=1560', '--ui-shot-frames=880,1380']
    args += ['--ui-mode2'] if mode == 'mode2' else ['--ui-p2-default']
    args += key(540, 'Escape') + key(560, 'Up') + key(580, 'Up') + key(600, 'Enter') + key(615, 'Right') + key(630, 'Right')
    for t in range(650, 951, 10): args += key(t, 'Down')
    args += key(1000, 'Enter') + key(1015, 'Right') + key(1030, 'Right')
    for t in range(1050, 1351, 10): args += key(t, 'Down')

    def verify(text, folder):
        groups = rows(text, 'MoveListAudit')
        found = {state: 0 for state in NAMES}
        for group in groups:
            for label in group['labels']:
                match = next((s for s, name in NAMES.items() if label['text'] == name), None)
                if match is None: continue
                cells = sorted([l for l in group['labels'] if l['y'] == label['y'] and l['x'] > label['x']], key=lambda l: l['x'])
                want = [str(x) for x in TIMING[match][:3]] + ['5', '18', '至落地' if match < 1200 else '19']
                require([c['text'] for c in cells] == want, f'Wrong automatic frame values for {match}: {[c["text"] for c in cells]}')
                require(all(l['neededWidth'] <= l['width']+1 and l['neededHeight'] <= l['height']+1 for l in [label, *cells]), 'Clipped text')
                found[match] += 1
        require(all(n >= 2 for n in found.values()), f'Missing rows for both seats: {found}')
        return {'mode': mode, 'matchingRows': found}
    suite.run('move-list-'+mode, args, verify)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package-dir', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--pilot', action='store_true')
    parser.add_argument('--menu-only', action='store_true')
    parser.add_argument('--corner-only', action='store_true')
    parser.add_argument('--whiff-only', action='store_true')
    parser.add_argument('--cross-only', action='store_true')
    parser.add_argument('--only', help='Run one named combat case')
    args = parser.parse_args()
    suite = Acceptance(args.package_dir, args.output)
    for mode in ['default', 'mode2']:
        if args.cross_only:
            for seat in [0, 1]: cross_case(suite, mode, seat)
            continue
        if args.menu_only:
            menu(suite, mode)
            continue
        for state in TIMING:
            for seat in [0, 1]:
                for outcome in ['whiff'] if args.whiff_only else ['hit', 'guard']:
                    name = f'{mode}-{state}-p{seat+1}-{outcome}' + ('-corner' if args.corner_only else '')
                    if args.only and args.only != name:
                        continue
                    case(suite, mode, state, seat, outcome, args.corner_only)
                    if args.pilot: raise SystemExit(0 if suite.results[-1]['status'] == 'verified' else 1)
    require(suite.results, 'No case matched the requested selection')
    raise SystemExit(0 if all(r['status'] == 'verified' for r in suite.results) else 1)
