"""Build the Stage 32 strong Rising Tackle (States 1210/1215) candidate profile.

Derived from the signed native whiff/hit traces in `local-mugen/stage32-native-*` and the
pinned Terry AIR. The output inherits `terry98-stage31-recovery-r2` and never rewrites it.
"""

import argparse
from copy import deepcopy
from fractions import Fraction
import hashlib
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools' / 'MugenImporter'))

from mugen_importer.air import parse_air  # noqa: E402
from mugen_importer import state200, state210  # noqa: E402

PARENT = 'terry98-stage31-recovery-r2'
MOVE_ID = 'TerryRisingTackle1210'
COMMAND = 'TerryRisingTackle1210'
WEAK_MOVE = 'TerryRisingTackle1200'
PRESETS = {'default': ('TerryStrongRisingTackle', 'terry98-stage32-default'),
           'mode2': ('TerryStrongRisingTackleMode2', 'terry98-stage32-mode2')}

WHIFF = 'default-standing-heavy-kick-1210-whiff'
HIT = 'default-standing-heavy-kick-1210-hit'
TAKEOFF = 9
LANDING = 52
TOTAL = 68
DURATIONS_1210 = [2, 3, 4, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 5, 6, 11]
DURATIONS_1215 = [2, 14]
WINDOWS = [(5, 8), (9, 9), (12, 13), (16, 17), (20, 21), (24, 25), (28, 29)]
CLSN1_INTERVALS = [(2, 9), (12, 13), (16, 17), (20, 21), (24, 25), (28, 29)]
RESET_TICKS = [5, 9, 12, 16, 20, 24, 28]
CONTACT_DAMAGE = [69, 29, 15, 15, 15, 7]


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def fraction(value):
    value = Fraction(value)
    return {'numerator': value.numerator, 'denominator': value.denominator}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def box_fields(box):
    left, top, right, bottom = box
    return {
        'offsetForward': fraction(Fraction(left + right, 2)),
        'offsetUp': fraction(Fraction(-top - bottom, 2)),
        'halfWidth': fraction(Fraction(right - left, 2)),
        'halfHeight': fraction(Fraction(bottom - top, 2)),
    }


def rows(directory, case):
    path = directory / f'{case}.jsonl'
    require(path.is_file(), f'missing native trace {path}')
    return [row for row in (json.loads(line) for line in path.read_text(encoding='utf-8').splitlines())
            if row.get('phase') == 'after-command']


def flight_positions():
    """Closed-form height/velocity per tick under the audited takeoff and gravity."""
    y, velocity, positions = Fraction(0), Fraction(21, 2), {}
    for tick in range(TAKEOFF, LANDING):
        if tick > TAKEOFF:
            velocity -= Fraction(1, 2)
        y += velocity
        positions[tick] = (y, velocity)
    return positions


def inspect_size(path):
    """Read the pinned [Size] constants used by the native Clsn3 player push."""
    sections = state200.read_sections(path.read_text(encoding='latin-1'))
    size = state200.unique((section for section in sections if section.title == 'size'),
                           'Size constants')
    values = {key: int(size.one(key)) for key in
              ('ground.front', 'ground.back', 'air.front', 'air.back', 'height')}
    require(values == {'ground.front': 15, 'ground.back': 16, 'air.front': 11,
                       'air.back': 12, 'height': 60}, f'Size constants changed: {values}')
    return values


def inspect_native(directory):
    whiff = rows(directory, WHIFF)
    by_frame = {row['frame']: row['chars'][0] for row in whiff}
    start = next(frame for frame in sorted(by_frame) if by_frame[frame]['state'] == 1210)
    landing = next(frame for frame in sorted(by_frame) if by_frame[frame]['state'] == 1215)
    resumed = next(frame for frame in sorted(by_frame) if frame > landing and by_frame[frame]['state'] == 0)
    require(landing - start == LANDING, 'State 1210 tick count changed')
    require(resumed - landing == sum(DURATIONS_1215), 'State 1215 tick count changed')
    require([by_frame[start + offset]['animTime'] for offset in (0, 1)] == [-51, -50],
            'Action 1210 duration changed')

    tick = lambda offset: by_frame[start + offset]  # noqa: E731
    expected = flight_positions()
    for offset in range(TAKEOFF, LANDING):
        height, velocity = expected[offset]
        require(Fraction(str(-tick(offset)['pos'][1])) == height,
                f'native height differs at tick {offset}')
        if offset > TAKEOFF:
            require(Fraction(str(-tick(offset)['vel'][1])) == velocity,
                    f'native vertical velocity differs at tick {offset}')
    require(Fraction(str(-tick(TAKEOFF)['pos'][1])) == Fraction(21, 2), 'takeoff height changed')
    require(Fraction(str(tick(TAKEOFF)['vel'][1])) == Fraction(-21, 2), 'takeoff velocity changed')
    require(Fraction(str(tick(LANDING - 1)['pos'][1])) == 0, 'last airborne tick must reach the floor')
    require(Fraction(str(tick(LANDING - 1)['vel'][1])) == Fraction(21, 2),
            'the floor tick must retain the downward velocity')
    require(tick(LANDING - 1)['stateType'] == 4, 'the floor tick must stay StateType A')
    require(tick(LANDING - 1)['ctrl'] is False, 'the floor tick must not take control')
    require(tick(LANDING)['pos'][1] == 0 and tick(LANDING)['vel'][1:3] == [0, 0],
            'State 1215 must reset height and velocity')

    steps = {offset: Fraction(str(tick(offset)['pos'][0] - tick(offset - 1)['pos'][0]))
             for offset in (0, 2, 5) if offset > 0}
    require(all(value == 8 for value in steps.values()), 'initial displacement steps changed')
    require(Fraction(str(tick(TAKEOFF)['pos'][0] - tick(TAKEOFF - 1)['pos'][0])) == 6,
            'takeoff forward velocity changed')

    boxes = {}
    for offset in range(TOTAL):
        entry = tick(offset).get('frame') or {}
        boxes[offset] = (entry.get('clsn1'), entry.get('clsn2'))
    intervals, current = [], None
    for offset in range(TOTAL):
        active = boxes[offset][0] is not None
        if active and current is None:
            current = [offset, offset]
        elif active:
            current[1] = offset
        elif current is not None:
            intervals.append(tuple(current))
            current = None
    if current is not None:
        intervals.append(tuple(current))
    require(intervals == CLSN1_INTERVALS, f'native Clsn1 intervals changed: {intervals}')
    for first, last in WINDOWS:
        require(any(start <= first and last <= end for start, end in intervals),
                f'HitDef window {first}-{last} is outside a Clsn1 interval')
    for first, last in WINDOWS[1:]:
        require(boxes[first][0] == [[0, -132, 31, -45]], 'air attack box geometry changed')
    require(boxes[5][0] == [[12, -72, 51, -33]], 'ground attack box geometry changed')

    hit = rows(directory, HIT)
    life = [row['chars'][1]['life'] for row in hit]
    drops = [before - after for before, after in zip(life, life[1:]) if after != before]
    require(drops == CONTACT_DAMAGE, f'native contact damage sequence changed: {drops}')
    return {
        'entryFrame': start, 'landingFrame': landing, 'resumeFrame': resumed,
        'attackWindows': [list(window) for window in WINDOWS],
        'contactDamage': drops, 'takeoffHeight': '21/2', 'takeoffVelocity': '-21/2',
        'lastAirTickHeight': 0, 'lastAirTickVelocity': '21/2',
        'whiffTraceSha256': digest(directory / f'{WHIFF}.jsonl'),
        'hitTraceSha256': digest(directory / f'{HIT}.jsonl'),
    }


def air_action(actions, number):
    found = [action for action in actions if action['action'] == number]
    require(len(found) == 1, f'AIR Action {number} must be unique')
    action = found[0]
    durations = [frame['time'] for frame in action['frames']]
    rendered = {'id': number, 'durations': durations,
                'clsn1': state200.collision_boxes(action, 1, normalize_edges=True),
                'clsn2': state200.collision_boxes(action, 2, normalize_edges=True)}
    return rendered, durations


def inspect_air(air_path, native):
    actions, _ = parse_air(air_path.read_text(encoding='latin-1'))
    body1210, durations1210 = air_action(actions, 1210)
    body1215, durations1215 = air_action(actions, 1215)
    require(durations1210 == DURATIONS_1210 and durations1215 == DURATIONS_1215,
            'AIR element timing changed')
    require(sum(durations1210) == LANDING and sum(durations1215) == TOTAL - LANDING,
            'AIR duration must match the signed state ticks')
    starts = [sum(durations1210[:index]) for index in range(len(durations1210))]
    element = lambda offset: max(index for index, start in enumerate(starts) if start <= offset)  # noqa: E731
    require(body1210['clsn1'][element(5)] == [[12, -72, 51, -33]], 'ground Clsn1 changed')
    for first, last in native['attackWindows'][1:]:
        require(body1210['clsn1'][element(first)] == [[0, -132, 31, -45]],
                f'air Clsn1 changed at tick {first}')
        require(element(first) == element(last), f'attack window {first}-{last} crosses elements')
    require(body1210['clsn1'][element(2)] == [[8, -72, 55, -25]], 'reversal Clsn1 changed')
    require(len(body1210['clsn2']) == len(DURATIONS_1210) and len(body1215['clsn2']) == 2,
            'AIR Clsn2 element count changed')
    return {'1210': body1210, '1215': body1215}


def strong_attacks(launch_reaction):
    attacks = []
    reaction = {
        'height': 'Mid', 'damage': 0,
        'dynamicDamage': {'normalBase': 10, 'counterBase': 10, 'useContactDivisor': True,
                          'useVariance': True},
        'dynamicGuardDamage': {'normalBase': 1, 'counterBase': 1, 'useContactDivisor': False,
                               'useVariance': False},
        'hitstunFrames': 17, 'blockstunFrames': 17,
        'groundKnockback': fraction(2), 'groundKnockbackFriction': fraction(Fraction(3, 10)),
        'blockKnockback': fraction(Fraction(21, 2)),
        'launchVelocityX': fraction(2), 'launchVelocityY': fraction(10),
        'launchGravity': fraction(Fraction(1, 2)), 'launchReaction': deepcopy(launch_reaction),
        'knockdownFrames': 17, 'wakeupFrames': 25,
        'contactOnEdge': True, 'groundHitReaction': 'Heavy',
        'launchOnAirborneOnly': False, 'rejectsLyingTargets': False, 'rejectsFallingTargets': False,
    }
    boxes = {0: [[12, -72, 51, -33]], 'air': [[0, -132, 31, -45]]}
    pauses = {1: ((11, 13), (11, 11)), 'air': ((3, 5), (3, 3))}
    for group, (first, last) in enumerate(WINDOWS[:6], 1):
        box = boxes[0][0] if group == 1 else boxes['air'][0]
        hit, guard = pauses[1] if group == 1 else pauses['air']
        row = {
            **box_fields(box),
            'firstActiveFrame': first - WINDOWS[0][0],
            'lastActiveFrame': last - WINDOWS[0][0],
            'contactGroup': group, **deepcopy(reaction),
            'groundGuardOnly': group == 1,
            'hitstopFrames': max(*hit),
            'hitstopByOutcome': {'hit': {'attackerFrames': hit[0], 'defenderFrames': hit[1]},
                                 'block': {'attackerFrames': guard[0], 'defenderFrames': guard[1]}},
        }
        # Native `ground.hittime = 17` is spent entirely in State 153 (guard slide) after
        # `guard.pausetime = 11`; NewKOF counts the first post-hitpause tick down before it
        # moves, so the ground-guard row needs 18 to reproduce the 17 native slide ticks.
        if row['groundGuardOnly']:
            row['blockstunFrames'] = 18
        attacks.append(row)

    # Identity per HitDef controller segment; the final retention window reuses the sixth group.
    identities = {1: ('strongGround', [5, 6, 7, 8]),
                  2: ('strongAir1', [9]),
                  3: ('strongAir2', [12, 13]),
                  4: ('strongAir3', [16, 17]),
                  5: ('strongAir4', [20, 21]),
                  6: ('strongAir5', [24, 25])}
    for row in attacks:
        identity, ticks = identities[row['contactGroup']]
        row['retainedHitDef'] = {'identity': identity, 'ticks': ticks, 'onlyWhileUnconfirmed': True}
    # The State-1210 element 14 window never re-executes its HitDef: it keeps the last payload.
    tail = deepcopy(attacks[5])
    tail['firstActiveFrame'] = WINDOWS[6][0] - WINDOWS[0][0]
    tail['lastActiveFrame'] = WINDOWS[6][1] - WINDOWS[0][0]
    attacks.append(tail)
    return attacks


def build_profile(native, air, base_fighter, base_binding, mode, size):
    require(mode in PRESETS, f'unknown Stage 32 preset {mode}')
    fighter, binding = deepcopy((base_fighter, base_binding))
    fighter['fighterId'], binding['visualId'] = PRESETS[mode]
    fighter['displayName'] = f'Terry Strong Rising Tackle ({mode})'
    # Stage 32 opt-in compatibility: native physics=A integration order and
    # Clsn3/Clsn2 player push. Only configs that opt in change behaviour.
    fighter['movement']['velocityBeforeGravity'] = True
    fighter['originalPush'] = {'height': fraction(size['height'])}
    expected_widths = {
        'groundBodyWidths': {'front': fraction(size['ground.front']),
                             'back': fraction(size['ground.back'])},
        'airBodyWidths': {'front': fraction(size['air.front']),
                          'back': fraction(size['air.back'])},
    }
    for key, expected in expected_widths.items():
        require(fighter[key] == expected, f'{key} does not match the audited size constants')
    require(not any(move['moveId'] == MOVE_ID for move in fighter['moves']),
            'strong tackle already exists in the parent profile')
    if mode == 'mode2':
        require(not any(command['commandId'] == COMMAND for command in fighter['commands']),
                'Mode 2 must not receive the default-mode strong command')
        return fighter, binding

    weak = next(move for move in fighter['moves'] if move['moveId'] == WEAK_MOVE)
    require(weak['airMotion']['takeoffFrame'] == TAKEOFF and weak['airMotion']['landingFrame'] == 41,
            'parent weak Rising Tackle motion changed')
    weak_command = next(command for command in fighter['commands']
                        if command['commandId'] == WEAK_MOVE)
    require(weak_command['directions'] == ['Forward', 'Down', 'DownForward']
            and weak_command['maxSequenceFrames'] == 14 and weak_command['buttons'] == ['LightPunch'],
            'parent weak Rising Tackle command changed')

    command = {**deepcopy(weak_command), 'commandId': COMMAND, 'buttons': ['HeavyPunch']}
    priorities = {entry['commandId']: entry['priority'] for entry in fighter['commands']}
    require(command['priority'] > priorities['5B'] and command['priority'] > priorities['RisingUpper'],
            'strong command must outrank the plain heavy punch and the close-range router')
    fighter['commands'].append(command)

    attacks = strong_attacks(deepcopy(weak['attacks'][0]['launchReaction']))
    hurtboxes = [*state210.hurtbox_timeline(air['1210']), *state210.hurtbox_timeline(air['1215'])]
    require(sum(span['frames'] for span in hurtboxes) == TOTAL, 'hurtbox timeline must cover the move')
    move = {
        'moveId': MOVE_ID, 'commandId': COMMAND, 'allowedFrom': 'GroundIdle',
        'startupFrames': WINDOWS[0][0], 'activeFrames': WINDOWS[-1][1] - WINDOWS[0][0] + 1,
        'recoveryFrames': TOTAL - WINDOWS[-1][1] - 1,
        'attacks': attacks, 'hurtboxTimeline': hurtboxes,
        'positionSteps': [{'frame': frame, 'x': fraction(8)} for frame in (0, 2, 5)],
        'airMotion': {'takeoffFrame': TAKEOFF, 'landingFrame': LANDING,
                      'forwardVelocity': fraction(6), 'upwardVelocity': fraction(Fraction(21, 2)),
                      'gravity': fraction(Fraction(1, 2)),
                      'horizontalRetention': fraction(Fraction(9, 10))},
        'invulnerableFrames': 5,
        'reversals': [{'firstFrame': 2, 'lastFrame': 4, 'sourceHitstop': 11, 'targetHitstop': 11,
                       'boxes': [{'minX': fraction(8), 'maxX': fraction(55),
                                  'minY': fraction(25), 'maxY': fraction(72)}]}],
        'guardThreatFrames': WINDOWS[-1][1] + 1,
        'faceOpponentOnStart': True,
        'contactResetTicks': list(RESET_TICKS),
        'cancels': [], 'throws': [], 'projectiles': [],
    }
    fighter['moves'].append(move)

    cloned = 0
    for other in fighter['moves']:
        for rule in list(other.get('cancels', [])):
            if rule['targetMoveId'] == WEAK_MOVE:
                other['cancels'].append({**deepcopy(rule), 'targetMoveId': MOVE_ID})
                cloned += 1
        for rule in list(other.get('reservedCancels', [])):
            if rule['commandId'] == WEAK_MOVE:
                other['reservedCancels'].append({**deepcopy(rule), 'commandId': COMMAND})
                cloned += 1
    require(cloned > 0, 'strong tackle needs the audited ordinary-special entry routes')

    binding['clips']['state1210'] = {'action': 1210, 'clock': 'move', 'loop': False}
    binding['clips']['state1215'] = {'action': 1215, 'clock': 'move', 'loop': False}
    binding['moves'][MOVE_ID] = {phase: 'state1210' for phase in ('Startup', 'Active', 'Recovery')}
    binding.setdefault('moveTimelines', {})[MOVE_ID] = [
        {'startTick': 0, 'clip': 'state1210'}, {'startTick': LANDING, 'clip': 'state1215'}]
    binding['hitReactions'][MOVE_ID] = {**deepcopy(binding['hitReactions'][WEAK_MOVE]),
                                        'zeroBasedLaunchClock': True}
    return fighter, binding


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--parent', type=Path, default=ROOT / 'data' / 'imported-characters' / PARENT)
    parser.add_argument('--reference', type=Path, action='append')
    parser.add_argument('--air', type=Path,
                        default=ROOT / 'local-mugen' / 'stage31-native-audit' / 'engine' / 'chars'
                        / 'terry' / 'Terry.air')
    parser.add_argument('--constants', type=Path,
                        default=ROOT / 'local-mugen' / 'stage31-native-audit' / 'engine' / 'chars'
                        / 'terry' / 'Constants.cns')
    parser.add_argument('--output', type=Path)
    args = parser.parse_args()
    try:
        references = args.reference or [ROOT / 'local-mugen' / 'stage32-native-pilot-r1' / 'results']
        native = [inspect_native(directory) for directory in references]
        for entry in native[1:]:
            require({key: entry[key] for key in ('attackWindows', 'contactDamage')} ==
                    {key: native[0][key] for key in ('attackWindows', 'contactDamage')},
                    'native references disagree on the strong tackle windows')
        air = inspect_air(args.air, native[0])
        size = inspect_size(args.constants)
        documents = {}
        parent_hashes = {}
        for mode in PRESETS:
            base = {}
            for kind in ('fighter', 'binding'):
                path = args.parent / f'{mode}.{kind}.json'
                base[kind] = json.loads(path.read_text(encoding='utf-8'))
                parent_hashes[f'{mode}.{kind}'] = digest(path)
            fighter, binding = build_profile(native[0], air, base['fighter'], base['binding'], mode, size)
            documents[f'{mode}.fighter.json'] = fighter
            documents[f'{mode}.binding.json'] = binding
            documents[f'{mode}.source.json'] = {
                'parentDirectory': PARENT, 'parentSha256': parent_hashes,
                'mode': mode, 'native': native, 'airSha256': digest(args.air),
                'constantsSha256': digest(args.constants), 'size': size,
                'stateContract': {'startupFrames': WINDOWS[0][0], 'landingFrame': LANDING,
                                  'totalFrames': TOTAL, 'contactResetTicks': RESET_TICKS,
                                  'attackWindows': [list(window) for window in WINDOWS]},
            }
        if args.output:
            args.output.mkdir(parents=True, exist_ok=True)
            for name, document in documents.items():
                (args.output / name).write_text(
                    json.dumps(document, indent=2, sort_keys=True, ensure_ascii=False) + '\n',
                    encoding='utf-8')
        print(json.dumps({name: len(json.dumps(document)) for name, document in documents.items()},
                         indent=2, sort_keys=True))
    except (AssertionError, OSError, ValueError, KeyError, IndexError) as error:
        parser.exit(2, f'Stage 32 strong tackle: {error}\n')


if __name__ == '__main__':
    main()
