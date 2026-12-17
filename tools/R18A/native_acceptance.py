"""R18-A isolated Windows Vulkan player-entry/animation/sound checks."""
import argparse
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/R17'))
from r17q_acceptance import Acceptance, key, require, tokens, rows


def case(suite, mode, seat, strong, guard):
    number = (1010 if strong else 1000) if mode == 'default' else (1060 if strong else 1050)
    name = f'{mode}-p{seat+1}-{"strong" if strong else "weak"}-{"guard" if guard else "hit"}'
    args = ['--ui-auto-start=pvp', '--ui-quit-frame=620', '--move-audit', '--visual-audit',
            '--entity-audit', '--sprite-frame-audit', '--audio-audit', '--projectile-box-audit',
            '--ui-shot-frames=335,345,355,365,385']
    if mode == 'mode2':
        args += ['--ui-mode2']
    else:
        args += ['--ui-p2-default']
    down, forward, button = ('S', 'D', 'K' if strong else 'J') if seat == 0 else ('Down', 'Left', 'Period' if strong else 'Comma')
    args += key(50, down, 54, logic=True) + key(52, forward, 56, logic=True) + key(54, button, 56, logic=True)
    if guard:
        args += key(40, 'Right' if seat == 0 else 'A', 220, logic=True)

    def verify(text, folder):
        moves = tokens(text, 'MoveAudit')
        started = [r for r in moves if r.get('fighter') == str(seat) and r.get('move') == f'TerryPowerWave{number}']
        require(started, 'Expected real player command did not start')
        require('ProjectileBlocked' in text if guard else 'ProjectileHit' in text, 'Expected contact absent')
        other = [r for r in moves if r.get('fighter') == str(1-seat)]
        require(other and min(int(r['health']) for r in other) < 1000, 'No damage/chip')
        anchors = tokens(text, 'ProjectileAnchorAudit')
        wave = [r for r in anchors if 'Wave' in r.get('type', '')]
        require(wave and all(r.get('fallback') == 'False' for r in wave), 'Missing projectile sprites')
        sounds = tokens(text, 'AudioAudit')
        if strong:
            played = [r for r in sounds if r.get('move') == f'TerryPowerWave{number}']
            require({r['tick'] for r in played} == {'0', '18' if mode == 'default' else '17'}, 'Missing authored SND cues')
            if mode == 'mode2': require('[ProjectileEndAudit]' in text, 'Missing 1075 end animation')
        require(list((folder / 'shots').glob('*.png')), 'No frame captures')
        return {'state': number, 'seat': seat, 'sampledMoveTicks': len(started),
                'minimumTargetHealth': min(int(r['health']) for r in other),
                'spriteSamples': len(wave), 'soundCues': len(sounds)}
    suite.run(name, args, verify)


def menu(suite, mode):
    args = ['--ui-auto-start=pvp', '--ui-move-list-audit', '--ui-quit-frame=1260',
            '--ui-shot-frames=860,1200']
    args += ['--ui-mode2'] if mode == 'mode2' else ['--ui-p2-default']
    args += key(540, 'Escape') + key(560, 'Up') + key(580, 'Up') + key(600, 'Enter') + key(615, 'Right') + key(630, 'Right')
    for t in range(650, 851, 10): args += key(t, 'Down')
    args += key(900, 'Enter') + key(915, 'Right') + key(930, 'Right')
    for t in range(950, 1151, 10): args += key(t, 'Down')

    def verify(text, folder):
        groups = rows(text, 'MoveListAudit')
        expected = ['19', '1', '38', '5', '18', '至落地/19'] if mode == 'default' else ['17', '1', '39', '5', '18', '19']
        found = []
        for group in groups:
            for label in group['labels']:
                if label['text'] != '强能量波': continue
                cells = sorted([l for l in group['labels'] if l['y'] == label['y'] and l['x'] > label['x']], key=lambda l: l['x'])
                require([l['text'] for l in cells] == expected, f'Unexpected strong wave UI cells: {cells}')
                require(all(l['neededWidth'] <= l['width'] + 1 and l['neededHeight'] <= l['height'] + 1 for l in [label, *cells]), 'Clipped wave data')
                found.append(group)
        require(len(found) >= 2, 'Strong wave not shown for both seats')
        return {'matchingStrongRows': len(found), 'expectedCells': expected}
    suite.run('move-list-' + mode, args, verify)


def corner_case(suite, seat, strong, guard):
    name = f'corner-p{seat+1}-{"strong" if strong else "weak"}-{"guard" if guard else "hit"}'
    down, forward, button = ('S', 'D', 'K' if strong else 'J') if seat == 0 else ('Down', 'Left', 'Period' if strong else 'Comma')
    args = ['--ui-auto-start=pvp', '--ui-mode2', '--ui-auto-stage=wing-twin-dragon-tower',
            '--ui-quit-frame=700', '--move-audit', '--visual-audit', '--entity-audit',
            '--projectile-box-audit', '--ui-shot-frames=470,485,495,505,525']
    # Push the idle opponent all the way to the wall through normal player movement.
    args += key(1, forward, 180, logic=True)
    args += key(190, down, 194, logic=True) + key(192, forward, 196, logic=True) + key(194, button, 196, logic=True)
    if guard: args += key(180, 'Right' if seat == 0 else 'A', 280, logic=True)

    def verify(text, folder):
        moves = tokens(text, 'MoveAudit')
        expected = 'TerryPowerWave1060' if strong else 'TerryPowerWave1050'
        cast = [r for r in moves if r.get('fighter') == str(seat) and r.get('move') == expected]
        require(cast, 'Expected corner command did not start')
        before = [r for r in moves if r.get('fighter') == str(1-seat) and int(r['logic']) < int(cast[0]['logic'])]
        require(before and abs(int(before[-1]['x']) / 65536) == 235, 'Opponent did not reach the wall')
        health = [int(r['health']) for r in moves if r.get('fighter') == str(1-seat)]
        event = 'ProjectileBlocked' if guard else 'ProjectileHit'
        require(f'Type = {event},' in text, 'Corner wave never contacted the opponent')
        require(min(health) == 1000 - (9 if guard else 99 if strong else 84), 'Unexpected corner damage')
        return {'seat': seat, 'strong': strong, 'guard': guard,
                'targetWallX': int(before[-1]['x']) / 65536,
                'casterX': int(cast[0]['x']) / 65536, 'minimumHealth': min(health)}
    suite.run(name, args, verify)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package-dir', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--pilot', action='store_true')
    parser.add_argument('--menu-only', action='store_true')
    parser.add_argument('--corner-only', action='store_true')
    opts = parser.parse_args()
    suite = Acceptance(opts.package_dir, opts.output)
    if opts.corner_only:
        for seat in [0, 1]:
            for strong in [True, False]:
                for guard in [False, True]: corner_case(suite, seat, strong, guard)
        raise SystemExit(0 if all(r['status'] == 'verified' for r in suite.results) else 1)
    for mode in ['default', 'mode2']:
        if opts.menu_only:
            menu(suite, mode)
            continue
        for seat in [0, 1]:
            for strong, guard in [(True, False), (True, True), (False, False)]:
                case(suite, mode, seat, strong, guard)
                if opts.pilot: break
            if opts.pilot: break
        if opts.pilot: break
    raise SystemExit(0 if all(r['status'] == 'verified' for r in suite.results) else 1)
