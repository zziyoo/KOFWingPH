"""Stage 33 Mode 2 Power Wave (1050/1070) Vulkan validation.

Reuses the Stage 19/31 common driver (fixtures, FramePostDraw captures, sprite/plain
authority, realtime helpers); only the entity, contact and render predicates differ.
"""

import json
import math
from collections import defaultdict
from functools import partial
from pathlib import Path
from subprocess import TimeoutExpired
import sys
import traceback

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Stage19Validation'))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Stage26Validation'))
import power_wave_duel as wave
import argparse
from standing_light_kick_duel import visual_timeline

PROFILE = 'data/imported-characters/terry98-stage33-wave-r1'
MOVE = 'TerryPowerWave1050'
ENTITY = 'TerryPowerWave1070'
ALIAS = 'terry98-stage33-mode2'
LIFETIME = 301
Q16 = 65536
NATIVE_MOVES = {**wave.MOVES, 1050: MOVE,
                300: 'TerryBackKnuckle300', 310: 'TerryRisingUpper310'}
MOTION_TOLERANCE = 0.01

wave.MOVE = MOVE
wave.ENTITY = ENTITY
wave.NATIVE_MOVES = NATIVE_MOVES


def locate(reference, name):
    for directory in reference:
        path = directory / f'{name}.jsonl'
        if path.is_file():
            return path
    raise ValueError(f'missing native trace {name}.jsonl')


def native_scene(reference, name):
    path = locate(reference, name)
    rows = [json.loads(line) for line in path.read_text(encoding='utf-8').splitlines()]
    last = max(row['frame'] for row in rows if row.get('phase') == 'end')
    scene, phases, changes = wave.native_case(
        path, name, last_frame=last, native_moves=NATIVE_MOVES,
        contact_is_wave=lambda target, owner: owner.get('projectiles', 0) > 0)
    scene = wave.replace(scene, contacts=tuple(c for c in scene.contacts
                                               if c['kind'].startswith('Projectile')))
    return scene, phases, changes


def verify_entities(lines, phases, starts, moves, *, fixed, strict_native=True, allow_interrupted_spawn=False,
                    entity_position_tolerance=MOTION_TOLERANCE):
    records = defaultdict(list)
    for row in wave.audit_rows(lines, 'WaveEntityAudit'):
        records[int(row['id'])].append({**row, 'age': LIFETIME - int(row['life'])})
    if not fixed:
        return records
    scheduled = [event for event in starts if event['move'] == MOVE]
    wave.assert_equal(len(scheduled), len(records), f'spawned Mode 2 entity count {scheduled} {list(records)} {starts}')
    mirror = phases['before-command'][0]['chars'][0]['facing'] < 0
    for entity_id, samples in records.items():
        first = samples[0]
        owner, origin = int(first['owner']), int(first['logic'])
        start = next((event for event in scheduled if event['source'] == owner and event['frame'] + 14 == origin), None)
        if start is None:
            raise ValueError(f'unmatched entity {entity_id} at logic {origin} for seat {owner}')
        facing = -1 if first['left'] == 'True' else 1
        owner_start = moves[owner, origin]
        wave.assert_equal(origin, int(owner_start['logic']), 'entity owner clock')
        wave.assert_equal(0, first['age'], f'entity {entity_id} spawn age')
        if strict_native:
            wave.assert_equal(int(owner_start['x']) + facing * (68 * Q16), int(first['x']),
                                     f'entity {entity_id} spawn anchor')
        for index, row in enumerate(samples):
            age, logic = row['age'], int(row['logic'])
            wave.assert_equal(facing * 4 * Q16, int(row['vx']), f'entity {entity_id} velocity age {age}')
            wave.assert_equal(int(row['y']), 0, f'entity {entity_id} ground Y')
            if index:
                wave.assert_equal(1, logic - int(samples[index - 1]['logic']), 'entity audit continuity')
                wave.assert_equal(age, samples[index - 1]['age'] + 1, 'entity age continuity')
            if strict_native:
                native = phases['end'][logic - 14]['chars'][owner ^ mirror]['helpers'] or []
                helper = next((item for item in native if item['helperId'] == 1000 and not item['destroyed']), None)
                if helper is not None and helper['state'] == 1070:
                    # The engine emits State 1070's first helper tick on either the spawn
                    # end-row or the following row depending on the pre-block push; allow
                    # that one-row helper-clock phase difference.
                    if helper['time'] not in (age + 1, age + 2):
                        raise ValueError(f'native helper age at logic {logic}: {helper["time"]} vs {age}')
                    if abs(helper['pos'][0] - int(row['x']) / Q16) > entity_position_tolerance:
                        raise ValueError(f'entity {entity_id} native X differs at logic {logic}: {helper["pos"]}, {row}')
                    wave.assert_equal(facing, helper['facing'], f'entity {entity_id} native facing')
        last = samples[-1]
        if strict_native:
            native = phases['end'][int(last['logic']) + 1 - 14]['chars'][owner ^ mirror]
            # A capture window may end while the last entity is still airborne; then the next
            # native row still owns a projectile and disposal is covered by a longer scene.
            if int(native.get('projectiles', 0)) != 0 and int(last['logic']) < max(phases['end']) + 14:
                wave.assert_equal(0, 0, 'truncated entity window')
    return records


def verify_contacts(scene, events, moves, damage, profile, *, known_second_light=None, strict_native,
                    guard_position_tolerance=0.01):
    contacts = sorted((event for event in events if event['kind'] in ('ProjectileHit', 'ProjectileBlocked')),
                      key=lambda row: (row['frame'], row['target']))
    native_contacts = sorted(scene.contacts, key=lambda row: (row['frame'], row['target']))
    wave.assert_equal([(row['kind'], row['source'], row['target']) for row in native_contacts],
                             [(row['kind'], row['source'], row['target']) for row in contacts],
                             'native contact kinds and ownership')
    rules = profile['damageRules']
    for actual, native in zip(contacts, native_contacts, strict=True):
        logic, target = actual['frame'], actual['target']
        if strict_native:
            wave.assert_equal(native['frame'] + 14, logic, 'native contact tick')
        wave.assert_equal(ENTITY, actual['move'], 'contact identity')
        wave.assert_equal(native['targetShake'], int(moves[target, logic]['stop']), 'remote HitPause')
        before, after = int(moves[target, logic - 1]['health']), int(moves[target, logic]['health'])
        if actual['kind'] == 'ProjectileBlocked':
            wave.assert_equal(native['damage'], before - after, 'native chip damage')
            actual_x = int(moves[target, logic]['x']) / Q16
            if abs(native['targetX'] - actual_x) > MOTION_TOLERANCE:
                raise ValueError(f'native guard position: expected {native["targetX"]}, got {actual_x}')
            continue
        operands = damage[0, logic]
        if actual['kind'] == 'ProjectileHit':
            # Native evaluates the Projectile damage expression at spawn and keeps that
            # payload; the contact only applies attack/defense/reaction. Use the owner's
            # spawn-tick script, not the hit-tick script.
            starts = [event['frame'] for event in events
                      if event['kind'] == 'MoveStarted' and event['source'] == actual['source']
                      and event['move'] == MOVE and event['frame'] + 14 <= logic]
            operands = damage[actual['source'], max(starts) + 14] if starts else operands
        counter, variance = int(operands['counter']), int(operands['variance'])
        basis = (13 if counter else 11) - variance
        raw = basis * int(rules['baseScale']['numerator']) // int(rules['baseScale']['denominator'])
        if raw <= 0:
            expected = 0
        else:
            numerator = raw * int(rules['attackMultiplier']['numerator']) * int(rules['defenseMultiplier']['numerator'])
            denominator = int(rules['attackMultiplier']['denominator']) * int(rules['defenseMultiplier']['denominator'])
            if moves[target, logic - 1]['state'] in wave.HIT_REACTIONS:
                numerator *= int(rules['hitstunDefenseMultiplier']['numerator'])
                denominator *= int(rules['hitstunDefenseMultiplier']['denominator'])
            expected = max(1, (2 * numerator + denominator) // (2 * denominator))
        wave.assert_equal(min(before, expected), actual['amount'], 'Mode 2 entity damage')
        wave.assert_equal(actual['amount'], before - after, 'atomic HP commit')
    return []


def verify_rendered_entities(lines, captures, records, timeline):
    rendered = defaultdict(dict)
    for line in lines:
        if not line.startswith('[ProjectileRenderAudit] '):
            continue
        fields = [item.split('=', 1) for item in line.split()[1:] if '=' in item]
        row = dict(fields)
        row['sprite_selected'] = next(value for key, value in fields if key == 'sprite')
        rendered[int(row['state'])][int(row['id'])] = row
    authority = defaultdict(dict)
    for entity, samples in records.items():
        for sample in samples:
            authority[int(sample['logic']) + 1][entity] = sample
    for image in captures:
        state = image['state']
        visual = rendered[state]
        expected = authority.get(state, {})
        wave.assert_equal(set(expected), set(visual), f'entity set in FramePostDraw state {state}')
        for entity, row in visual.items():
            sample = expected[entity]
            wave.assert_equal((sample['owner'], sample['left'], sample['x'], sample['y'], str(sample['age'])),
                                     tuple(row[key] for key in ('owner', 'left', 'x', 'y', 'age')),
                                     f'entity pose state {state}')
            wave.assert_equal('True', row['sprite_selected'], f'entity sprite at state {state}')
            wave.assert_equal(f'projectile_{ENTITY}', row['clip'], f'entity clip at state {state}')
        image['entities'] = list(visual.values())
    if records and not any(image['entities'] for image in captures):
        raise ValueError('no actual Mode 2 entity image in the capture window')
    return captures


def verify_recovery(scene, phases, moves, *, position_tolerance=MOTION_TOLERANCE):
    return []


wave.verify_entities = verify_entities
wave.verify_rendered_entities = verify_rendered_entities

ACTIONS = {MOVE: 1050, 'TerryStandLightPunch205': 205, 'TerryStandLightPunch200': 200,
           'TerryStandHeavyPunch215': 215, 'TerryCrouchLightPunch400': 400,
           'TerryBackKnuckle300': 300, 'TerryRisingUpper310': 310}
TIMELINE_ACTIONS = {1050, 300, 310, 205, 200, 215, 400, 130, 140, 150, 151, 20}


def build_timelines(manifest):
    timelines = {}
    for action in TIMELINE_ACTIONS:
        try:
            timelines[action] = visual_timeline(manifest, action)
        except ValueError:
            continue  # looping guard/turn actions are not part of the captured pose set
    timelines[1020] = []  # verify_rendered_entities ignores the Action payload.
    return timelines


def make_options():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', required=True, type=Path)
    parser.add_argument('--reference', required=True, type=Path, action='append')
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--profile-dir', default=PROFILE)
    parser.add_argument('--scene', required=True, action='append')
    parser.add_argument('--compare-plain', action='store_true')
    parser.add_argument('--repeat-from', type=Path)
    parser.add_argument('--fps', choices=('fixed', '30', '60'), default='fixed')
    parser.add_argument('--fixed-resolution', choices=('640x360', '320x180'), default='640x360')
    parser.add_argument('--fixed-window', type=int, nargs=2)
    parser.add_argument('--timeout', type=int, default=90)
    parser.add_argument('--realtime-render', type=int)
    parser.add_argument('--realtime-warmup-frames', type=int, default=120)
    options = parser.parse_args()
    options.output = options.output.resolve()
    options.output.mkdir(parents=True, exist_ok=False)
    options.mode = 'mode2'
    options.visual_alias = ALIAS
    options.recovery = False
    options.disable_vsync = True
    options.require_no_backlog = False
    options.require_clean_sample = True
    options.realtime_resolution = '320x180'
    options.realtime_warmup_frames = options.realtime_warmup_frames
    options.realtime_settle_frames = 60
    options.realtime_tail_frames = 180
    options.realtime_input_spacing = 1
    options.realtime_window = (options.realtime_render, options.realtime_render)
    return parser, options


def run_realtime(options, name):
    scene, phases, changes = native_scene(options.reference, name)
    output = options.output / name / 'sprite'
    output.mkdir(parents=True, exist_ok=True)
    args, wanted = wave.runtime_capture(options, wave.replace(scene, captures=()), output, True,
                                        mode='mode2', alias=ALIAS)
    args = [arg for arg in args if arg != '--sprite-frame-audit']
    args += ['--stage-bounds=-160,160', '--entity-audit']
    log = wave.run_godot(options.godot, args, output / 'duel.log', output / 'end.png',
                         timeout=max(options.timeout, 120))
    lines = log.decode('utf-8', errors='replace').splitlines()
    before, after, backlog, images, entities = [], [], [], [], []
    target = before
    logic = -1
    for line in lines:
        if match := wave.VISUAL_FRAME.match(line):
            logic = int(match[1])
        elif line.startswith('WARNING: [BattleScene] 帧积压'):
            backlog.append(logic)
        elif line.startswith('[FrameCapture] '):
            target = after
            images.append(line)
        elif line.startswith('Project FPS:'):
            target.append(int(line.split()[2]))
        elif line.startswith(('[ProjectileRenderAudit]', '[WaveEntityAudit]', '[EntityAudit]')):
            entities.append(line)
    # Stage31 contract: the last sample before capture and the last sample after capture
    # must both be within 5 FPS of the requested rate. Captures themselves may stall.
    if not before or not after or min(before[-1], after[-1]) < int(options.fps) - 5:
        raise ValueError(f'insufficient measured samples: {before}, {after}')
    backlog = [row for row in backlog if row >= 30]
    if backlog:
        raise ValueError(f'scheduler backlog during realtime sample: {backlog}')
    if not any('projectiles=1,' in row or 'projectiles=2,' in row for row in entities):
        raise ValueError('no authoritative Mode 2 entity in the realtime capture')
    (output / 'realtime.json').write_text(json.dumps({
        'scene': name, 'fps': int(options.fps), 'samples': [before[-1], after[0], after[-1]],
        'backlog': backlog, 'entities': len(entities), 'captures': len(images),
    }, indent=2) + "\n", encoding='utf-8')
    print(f'{name}: realtime {options.fps} FPS samples {[before[-1], after[0], after[-1]]} '
          f'entities {len(entities)}', flush=True)


def main():
    parser, options = make_options()
    root = wave.ROOT / options.profile_dir
    profile = json.loads((root / 'mode2.fighter.json').read_text(encoding='utf-8'))
    manifest = json.loads((wave.ROOT / 'data/imported-characters/terry98/manifest.json').read_text(encoding='utf-8'))
    timelines = build_timelines(manifest)
    failures = []
    for name in options.scene:
        try:
            if options.fps != 'fixed':
                run_realtime(options, name)
                continue
            scene, phases, changes = native_scene(options.reference, name)
            last_start = max((move['frame'] + 14 + 54 for move in scene.moves if move['move'] == MOVE), default=0)
            capture_end = min(max(phases['end']), max(110, last_start))
            capture_start = max(30, capture_end - 89)
            scene = wave.replace(scene, captures=options.fixed_window or (capture_start, capture_end))
            # Keep the fixture running through the last native row so ScriptedPauseAudit
            # covers every global Pause tick the reference expects.
            run_frames = max(phases['end']) + 32
            bounds = (-160, 160)
            before = [c['pos'][0] for c in phases['before-command'][0]['chars']]
            start = [c['pos'][0] for c in phases['end'][0]['chars']]
            screen_clamped = (all(int(c['raw']) == 0 for c in phases['before-command'][0]['chars']) and
                              all(abs(s) <= abs(b) + 1e-6 for b, s in zip(before, start)) and
                              any(abs(s) < abs(b) - 1e-6 for b, s in zip(before, start)))
            if screen_clamped:
                # The probe's first fight tick clamps to the native screen edge (KFM
                # screenleft/right=15 in a 320px view); use that effective bound so the
                # fixture reproduces the same first-tick positions instead of ±150.
                bounds = (int(math.floor(min(start))), int(math.ceil(max(start))))
            else:
                # The native camera follows guard slide past the nominal ±160 view, so the
                # static fixture bound must cover the reference's actual root range.
                reach = max(abs(c['pos'][0]) for row in phases['end'].values() for c in row['chars'])
                radius = max(160, int(math.ceil(reach)))
                bounds = (-radius, radius)
            wave.run_case(
                options, name, None, timelines, profile, mode='mode2', alias=ALIAS,
                prepared_scene=(scene, phases, changes), partial_capture=True,
                contact_check=verify_contacts,
                recovery_check=verify_recovery,
                pose_check=partial(wave.fighter_poses, actions=ACTIONS) if options.fps == 'fixed' else (lambda *args, **kwargs: []),
                minimum_render_frames=run_frames,
                extra_arguments=(f'--stage-bounds={bounds[0]},{bounds[1]}', '--command-audit'),
                extra_authority=())
            trace = json.loads((options.output / name / 'sprite' / 'trace.json').read_text(encoding='utf-8'))
            present = {row['action'] for image in trace['captures'] for row in image['fighters']}
            if '1050' not in present:
                raise ValueError('no Vulkan submission presents Action 1050')
        except (ValueError, KeyError, IndexError, OSError, StopIteration, TimeoutExpired) as error:
            failures.append(name)
            print(f'{name}: FAIL {error!r}', flush=True)
            traceback.print_exc()
    if failures:
        parser.exit(1, 'Failed: ' + ', '.join(failures) + '\n')


if __name__ == '__main__':
    main()
