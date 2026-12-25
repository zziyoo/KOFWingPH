"""Windows Vulkan functional acceptance for the four R19-Q preview characters.

Runs the exported Windows package with isolated profiles, real key events and fixed
60 Hz steps.  Verifies both seats, side swap, preview normal inputs, guard (standing and
crouching block clip) and Terry-driven hit/knockdown/wakeup recovery.  It does not claim
attack/damage acceptance for the four characters: their fighter data intentionally has
no attacks while source translation is blocked.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACKAGE_FILES = ('NewKOF.exe', 'NewKOF.pck', 'data_NewKOF_windows_x86_64/NewKOF.dll',
                 'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll')
CHARACTERS = [('rugal-2002', 'Rugal2002'), ('kyo-orochi', 'KyoOrochiType'),
              ('krizalid', 'Krizalid'), ('clone-zero-2000', 'CloneZero2000')]
TERRY_VISUAL = 'terry98-mvp-d-default'
FROZEN_KEYS = {  # player 1 / player 2 default bindings
    1: {'up': 'W', 'down': 'S', 'left': 'A', 'right': 'D',
        'a': 'J', 'c': 'K', 'b': 'U', 'd': 'I'},
    2: {'up': 'Up', 'down': 'Down', 'left': 'Left', 'right': 'Right',
        'a': 'Comma', 'c': 'Period', 'b': 'Slash', 'd': 'Semicolon'},
}


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def key(logic: int, name: str, up: int | None = None) -> list[str]:
    return [f'--ui-logic-key={logic}:down:{name}', f'--ui-logic-key={up or logic + 1}:up:{name}']


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def sprite_rows(text: str, fighter: int | None = None) -> list[dict]:
    rows = []
    pattern = re.compile(r'\[SpriteFrameAudit\] fighter=(\d+) logic=(\d+) state=(\w+) move=(\S+) '
                         r'frozen=(\w+) facing=(\w+) clip=(\S+) action=(\d+)')
    for line in text.splitlines():
        match = pattern.match(line)
        if not match:
            continue
        row = {'fighter': int(match[1]), 'logic': int(match[2]), 'state': match[3],
               'move': match[4], 'facing': match[6], 'clip': match[7], 'action': int(match[8])}
        if fighter is None or row['fighter'] == fighter:
            rows.append(row)
    return rows


def move_rows(text: str, fighter: int | None = None) -> list[dict]:
    rows = []
    pattern = re.compile(r'\[MoveAudit\] logic=(\d+) fighter=(\d+) id=(\S+) state=(\w+) move=(\S+) '
                         r'elapsed=(\d+) phase=(\d+) stop=(\d+) stun=(\d+) facing=(\w+) x=(-?\d+) '
                         r'y=(-?\d+) vx=(-?\d+) vy=(-?\d+) health=(\d+)')
    for line in text.splitlines():
        match = pattern.match(line)
        if not match:
            continue
        row = {'logic': int(match[1]), 'fighter': int(match[2]), 'id': match[3], 'state': match[4],
               'move': match[5], 'facing': match[10], 'x': int(match[11]), 'y': int(match[12]),
               'health': int(match[15])}
        if fighter is None or row['fighter'] == fighter:
            rows.append(row)
    return rows


class Suite:
    def __init__(self, package: Path, output: Path, legacy_guard: bool, only: list[str] | None):
        self.package = package.resolve()
        self.output = output.resolve()
        if self.output.exists():
            raise SystemExit(f'output directory already exists: {self.output}')
        self.output.mkdir(parents=True)
        self.legacy_guard = legacy_guard
        self.only = only
        self.fingerprint = {name: sha(self.package / name) for name in PACKAGE_FILES}
        roster = json.loads((ROOT / 'data/roster.json').read_text(encoding='utf-8'))
        self.entries = {}
        for visual, fighter in CHARACTERS:
            entry = next(e for e in roster['characters'] if e['visualId'] == visual)
            require(entry['fighterId'] == fighter, f'roster mismatch for {visual}')
            self.entries[visual] = entry
        self.terry = next(e for e in roster['characters'] if e['visualId'] == TERRY_VISUAL)
        self.results = []

    def selected(self, name: str) -> bool:
        return not self.only or any(token in name for token in self.only)

    def roster_file(self, folder: Path, entries: list[dict]) -> Path:
        path = folder / 'roster.json'
        characters = []
        for entry in entries:
            copy = dict(entry)
            if copy['visualId'] != TERRY_VISUAL:
                copy['hidden'] = False
            characters.append(copy)
        path.write_text(json.dumps({'schemaVersion': 1, 'characters': characters},
                                   ensure_ascii=False), encoding='utf-8')
        return path

    def run(self, name: str, entries: list[dict], args: list[str], verify):
        if not self.selected(name):
            return
        folder = self.output / name
        folder.mkdir(parents=True)
        roster = self.roster_file(folder, entries)
        profile = folder / 'profile'
        settings_dir = profile / 'Godot/app_userdata/NewKOF'
        settings_dir.mkdir(parents=True)
        (settings_dir / 'settings.json').write_text(
            json.dumps({'schemaVersion': 1, 'language': 'zh_CN'}), encoding='utf-8')
        settings_before = sha(settings_dir / 'settings.json')
        command = [str(self.package / 'NewKOF.exe'), '--fixed-fps', '60', '--disable-vsync',
                   '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
                   '--audio-driver', 'Dummy', '--log-file', str(folder / 'game.log'), '--',
                   '--ui-maxfps=60', '--frozen-default-bindings', f'--ui-roster={roster}',
                   '--ui-flow-audit', '--move-audit', '--sprite-frame-audit',
                   f'--ui-shot-dir={folder / "shots"}', *args]
        (folder / 'arguments.json').write_text(json.dumps(command, ensure_ascii=False, indent=2),
                                               encoding='utf-8')
        env = {**os.environ, 'APPDATA': str(profile), 'LOCALAPPDATA': str(folder / 'cache')}
        result = {'name': name, 'status': 'FAILED'}
        try:
            with (folder / 'console.log').open('w', encoding='utf-8') as console:
                proc = subprocess.run(command, cwd=self.package, env=env, stdout=console,
                                      stderr=subprocess.STDOUT, timeout=180)
            text = (folder / 'game.log').read_text(encoding='utf-8-sig', errors='replace')
            require(proc.returncode == 0, f'exit={proc.returncode}')
            require('Vulkan' in text and 'Forward+' in text, 'expected Windows Vulkan renderer')
            errors = [line for line in text.splitlines()
                      if line.startswith(('ERROR', 'SCRIPT ERROR', 'Unhandled exception', '[RosterError]'))]
            require(not errors, str(errors[:4]))
            require(sha(settings_dir / 'settings.json') == settings_before, 'test settings changed')
            shots = sorted(p.name for p in (folder / 'shots').glob('*.png')) if (folder / 'shots').is_dir() else []
            result['evidence'] = verify(text, shots)
            result['shots'] = shots
            result['status'] = 'verified'
        except Exception as error:  # noqa: BLE001 - report every scenario failure in summary
            result['reason'] = str(error)
        self.results.append(result)
        print(name, result['status'], result.get('reason', '')[:500], flush=True)
        self.save()

    def save(self):
        summary = {'package': str(self.package), 'fingerprint': self.fingerprint,
                   'scope': 'Windows Vulkan functional checks, fixed 60 Hz; preview combat data only',
                   'legacyGuardExpectation': self.legacy_guard,
                   'attackAcceptance': False,
                   'passed': sum(1 for r in self.results if r['status'] == 'verified'),
                   'total': len(self.results), 'cases': self.results}
        (self.output / 'summary.json').write_text(
            json.dumps(summary, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def training_args(quit_frame: int, shots: str, extra: list[str] | None = None) -> list[str]:
    return ['--ui-auto-start=training', '--ui-auto-stage=interactive-training',
            f'--ui-quit-frame={quit_frame}', f'--ui-shot-logic={shots}', *(extra or [])]


def pvp_args(quit_frame: int, shots: str, extra: list[str] | None = None) -> list[str]:
    return ['--ui-auto-start=pvp', f'--ui-quit-frame={quit_frame}',
            f'--ui-shot-logic={shots}', *(extra or [])]


def scenario_basics(suite: Suite, visual: str, fighter: str):
    entry = suite.entries[visual]
    k = FROZEN_KEYS[1]
    keys = (key(20, k['right'], 60) + key(70, k['left'], 105) + key(115, k['down'], 150) +
            key(160, k['up'], 162) + key(175, k['a'], 177))
    shots = '35,90,140,168,178,205'

    def verify(text, shot_files):
        require(f'[MvpTraining] start p1={fighter} dummy={fighter}' in text, 'wrong training pair')
        rows = sprite_rows(text, 0)
        require(rows, 'missing sprite audit rows')
        clips = {r['clip'] for r in rows}
        states = {r['state'] for r in rows}
        for clip in ('idle', 'walk', 'walk_back', 'crouch', 'pre_jump', 'jump', 'move_600', 'landing'):
            require(clip in clips, f'missing clip {clip}; seen {sorted(clips)}')
        for state in ('Standing', 'Crouching', 'PreJump', 'Airborne', 'Landing'):
            require(state in states, f'missing state {state}; seen {sorted(states)}')
        dummy = move_rows(text, 1)
        require(dummy and all(r['health'] == 1000 for r in dummy), 'preview dummy lost health')
        require(shot_files, 'missing screenshots')
        return {'clipsObserved': sorted(clips), 'statesObserved': sorted(states),
                'screenshots': len(shot_files)}

    suite.run(f'basics-{visual}', [entry], training_args(820, shots, keys), verify)


def scenario_normals(suite: Suite, visual: str, fighter: str):
    entry = suite.entries[visual]
    k = FROZEN_KEYS[1]
    timeline = [(20, 'a', None), (70, 'c', None), (120, 'b', None), (170, 'd', None),
                (225, 'a', 'down'), (275, 'c', 'down'), (325, 'b', 'down'), (375, 'd', 'down'),
                (440, 'a', 'air'), (510, 'c', 'air'), (580, 'b', 'air'), (650, 'd', 'air')]
    keys: list[str] = [f'--ui-logic-key=220:down:{k["down"]}',
                       f'--ui-logic-key=392:up:{k["down"]}']
    for tick, button, stance in timeline:
        if stance == 'air':
            # A two-frame Up tap is a short hop; press the attack near its apex.
            keys += key(tick - 15, k['up'], tick - 13)
        keys += key(tick, k[button], tick + 2)
    shots = '25,75,125,175,232,282,332,382,448,518,588,658'

    def verify(text, shot_files):
        require(f'[MvpTraining] start p1={fighter} dummy={fighter}' in text, 'wrong training pair')
        # The actual move-id suffix set differs per character; derive it from MoveAudit prefix.
        executed = {r['move'] for r in move_rows(text, 0) if r['move'].startswith(fighter + 'Normal')}
        require(len(executed) == 12, f'expected 12 distinct preview moves, got {sorted(executed)}')
        clips = {r['clip'] for r in sprite_rows(text, 0) if r['clip'].startswith('move_')}
        require(len(clips) == 12, f'expected 12 move clips, got {sorted(clips)}')
        dummy = move_rows(text, 1)
        require(dummy and all(r['health'] == 1000 for r in dummy), 'preview move dealt damage')
        require(shot_files, 'missing screenshots')
        return {'movesExecuted': sorted(executed), 'moveClips': sorted(clips),
                'dummyHealthUnchanged': True, 'screenshots': len(shot_files)}

    suite.run(f'normals-{visual}', [entry], training_args(1120, shots, keys), verify)


def guard_scenarios(suite: Suite, visual: str, fighter: str):
    entry = suite.entries[visual]
    k = FROZEN_KEYS[1]

    def verify_stand(text, shot_files):
        require(f'[MvpTraining] start p1=TerryStrongRisingTackle dummy={fighter}' in text, 'wrong guard pair')
        rows = sprite_rows(text, 1)
        block = [r for r in rows if r['state'] == 'Blockstun']
        require(block, 'defender never entered Blockstun')
        require(block[0]['clip'] == 'guard', f"standing block clip was {block[0]['clip']}")
        require(all(r['clip'] == 'guard' for r in block), 'standing block clip changed mid-stun')
        target = move_rows(text, 1)
        require(target and all(r['health'] == 1000 for r in target), 'standing guard took damage')
        require(shot_files, 'missing screenshots')
        return {'blockedFrames': len(block), 'clip': 'guard', 'health': 1000}

    suite.run(f'guard-stand-{visual}', [suite.terry, entry],
              training_args(900, '60,115', ['--ui-training-guard=always'] +
                            key(5, k['right'], 95) + key(100, k['a'], 102)), verify_stand)

    def verify_crouch(text, shot_files):
        require(f'[MvpTraining] start p1=TerryStrongRisingTackle dummy={fighter}' in text, 'wrong guard pair')
        require('[MvpTraining] dummy stance=Crouch guard=Always' in text, 'dummy not crouching+guarding')
        rows = sprite_rows(text, 1)
        block = [r for r in rows if r['state'] == 'Blockstun']
        require(block, 'defender never entered crouching Blockstun')
        clips = sorted({r['clip'] for r in block})
        expected = 'guard' if suite.legacy_guard else 'guard_crouch'
        require(clips == [expected], f'crouching block clips {clips}, expected {expected}')
        target = move_rows(text, 1)
        require(target and all(r['health'] == 1000 for r in target), 'crouching guard took damage')
        require(shot_files, 'missing screenshots')
        return {'blockedFrames': len(block), 'clip': expected,
                'legacyBehaviour': suite.legacy_guard, 'health': 1000}

    suite.run(f'guard-crouch-{visual}', [suite.terry, entry],
              training_args(760, '55,62', ['--ui-training-guard=always', '--training-stance=Crouch'] +
                            key(5, k['right'], 45) + key(50, k['down'], 75) + key(52, k['a'], 54)),
              verify_crouch)


def scenario_recovery(suite: Suite, visual: str, fighter: str):
    entry = suite.entries[visual]
    k = FROZEN_KEYS[1]
    keys = key(5, k['right'], 60) + key(55, k['down'], 130) + key(60, k['d'], 62)

    def verify(text, shot_files):
        require(f'[MvpTraining] start p1=TerryStrongRisingTackle dummy={fighter}' in text, 'wrong recovery pair')
        rows = sprite_rows(text, 1)
        states = [r['state'] for r in rows]
        for state in ('AirHitstun', 'Knockdown', 'Wakeup', 'Standing'):
            require(state in states, f'missing defender state {state}')
        order = [states.index(state) for state in ('AirHitstun', 'Knockdown', 'Wakeup')]
        require(order == sorted(order), 'recovery states out of order')
        clips = {r['clip'] for r in rows}
        for clip in ('air_hurt', 'knockdown', 'wakeup'):
            require(clip in clips, f'missing recovery clip {clip}; seen {sorted(clips)}')
        target = move_rows(text, 1)
        require(target, 'missing defender audit rows')
        require(any(r['health'] < 1000 for r in target), 'defender was never damaged')
        require(any(r['state'] == 'Standing' and r['health'] < 1000 for r in target),
                'defender did not recover to Standing')
        require(shot_files, 'missing screenshots')
        return {'statesObserved': ['AirHitstun', 'Knockdown', 'Wakeup', 'Standing'],
                'clipsObserved': ['air_hurt', 'knockdown', 'wakeup'],
                'minimumHealth': min(r['health'] for r in target)}

    suite.run(f'recovery-{visual}', [suite.terry, entry],
              training_args(1200, '70,120,150,170', keys), verify)


def pvp_scenarios(suite: Suite, visual: str, fighter: str):
    entry = suite.entries[visual]

    def verify_p1(text, shot_files):
        rows = move_rows(text)
        p1 = [r for r in rows if r['fighter'] == 0]
        p2 = [r for r in rows if r['fighter'] == 1]
        require(p1 and p2, 'missing PvP move audit')
        require(f'id={fighter}' in text and 'id=TerryStrongRisingTackle' in text, 'wrong PvP pairing')
        before = next((a for a in p1 if a['logic'] >= 30), p1[0])
        b2 = next((b for b in p2 if b['logic'] == before['logic']), p2[0])
        require(before['x'] < b2['x'], 'P1 did not start left of P2')
        after_rows = [a for a in p1 if a['logic'] >= 110]
        a2_rows = [b for b in p2 if b['logic'] == after_rows[-1]['logic']]
        require(after_rows and a2_rows and after_rows[-1]['x'] > a2_rows[-1]['x'],
                'side swap did not cross P1 to the right of P2')
        require(after_rows[-1]['facing'] == 'Left', 'P1 did not turn after crossing')
        clips = {r['clip'] for r in sprite_rows(text, 0)}
        require({'walk', 'pre_jump', 'jump_forward'}.issubset(clips), f'missing swap clips {sorted(clips)}')
        require(shot_files, 'missing screenshots')
        return {'crossed': True, 'facingAfter': after_rows[-1]['facing'],
                'xBefore': before['x'], 'xAfter': after_rows[-1]['x']}

    keys_p1 = key(30, 'D', 70) + key(71, 'W', 100) + key(71, 'D', 100)
    suite.run(f'pvp-swap-{visual}', [entry, suite.terry],
              pvp_args(640, '45,85,105,125', keys_p1), verify_p1)

    def verify_p2(text, shot_files):
        rows = move_rows(text)
        p1 = [r for r in rows if r['fighter'] == 0]
        p2 = [r for r in rows if r['fighter'] == 1]
        require(p1 and p2, 'missing PvP move audit')
        require(f'id={fighter}' in text and 'id=TerryStrongRisingTackle' in text, 'wrong PvP pairing')
        moves = {r['move'] for r in p2 if r['move'] != '-'}
        require(any(m.endswith('Normal200') for m in moves), f'P2 normal not executed: {sorted(moves)}')
        start = next((b for b in p2 if b['logic'] <= 30), p2[0])
        mate = next((a for a in p1 if a['logic'] == start['logic']), p1[0])
        require(start['x'] > mate['x'], 'P2 did not start right of P1')
        after = [b for b in p2 if b['logic'] >= 110]
        mate_after = [a for a in p1 if a['logic'] == after[-1]['logic']]
        require(after and mate_after and after[-1]['x'] < mate_after[-1]['x'],
                'P2 jump did not cross to the left of P1')
        require(after[-1]['facing'] == 'Right', 'P2 did not turn after crossing')
        clips = {r['clip'] for r in sprite_rows(text, 1)}
        require({'walk', 'jump_forward'}.issubset(clips), f'missing P2 clips {sorted(clips)}')
        require(shot_files, 'missing screenshots')
        return {'p2MoveExecuted': any(m.endswith('Normal200') for m in moves),
                'crossed': True, 'facingAfter': after[-1]['facing']}

    keys_p2 = (key(25, 'Comma', 27) + key(30, 'Left', 70) +
               key(71, 'Up', 100) + key(71, 'Left', 100))
    suite.run(f'pvp-p2-{visual}', [suite.terry, entry],
              pvp_args(680, '45,85,105,125', keys_p2), verify_p2)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package-dir', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--only', action='append')
    parser.add_argument('--legacy-guard', action='store_true',
                        help='baseline evidence mode: expect the pre-fix crouching block clip name')
    args = parser.parse_args()
    suite = Suite(args.package_dir, args.output, args.legacy_guard, args.only)
    for visual, fighter in CHARACTERS:
        scenario_basics(suite, visual, fighter)
        scenario_normals(suite, visual, fighter)
        guard_scenarios(suite, visual, fighter)
        scenario_recovery(suite, visual, fighter)
        pvp_scenarios(suite, visual, fighter)
    summary = json.loads((suite.output / 'summary.json').read_text(encoding='utf-8'))
    print(f"passed {summary['passed']}/{summary['total']}")
    if summary['passed'] != summary['total']:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
