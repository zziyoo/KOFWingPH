"""Replay signed Terry strong Rising Tackle (State 1210/1215) inputs and audit real Vulkan submissions.

Reuses the Stage 31 duel framework, parameterising only the state/action/move identity and the
contact oracle. The weak Tackle contract stays in `rising_tackle_duel.py` and is not copied.
"""

import json
from dataclasses import replace
from functools import partial
from pathlib import Path
from subprocess import TimeoutExpired
import sys
import traceback

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Stage31Validation'))
import rising_tackle_duel as base
from rising_tackle_duel import (
    ACTIONS, ROOT, Q16, assert_equal, audit_rows, check_rng, fixture, indexed, local_boxes, locate,
    native_boxes, normal_damage, verify_commands,
)
from standing_light_kick_duel import validation_options, visual_timeline
from power_wave_duel import (
    AUTHORITY, POSE_KEYS, battle_events, fighter_poses, run_case, run_godot, runtime_capture,
    validate_captures, verify_grounded_wave_recovery, verify_move_instances,
)
from compare_damage import committed_damage, damage_roll, raw_damage


PROFILE = 'data/imported-characters/terry98-stage32-tackle-r1'
FAMILY = 'standing-heavy-kick'
TACKLE = 'TerryRisingTackle1210'
PRIMARY = 1210
LAND = 1215
FLIGHT_TICK = 9
PRIMARY_TICKS = 52
LAND_TICKS = 16
REVERSAL_TICKS = range(2, 5)
CONTACT_RESETS = (5, 9, 12, 16, 20, 24, 28)
NATIVE_MOVES = {**base.NATIVE_MOVES, PRIMARY: TACKLE}
RESERVATIONS = dict(base.RESERVATIONS)
CONTACTS = {'Hit', 'Blocked', 'ProjectileHit', 'ProjectileBlocked'}
AUTHORITY_PREFIXES = (*base.AUTHORITY_PREFIXES, b'[HitDefPayloadAudit] ')

# The shared body/route/pose verifiers read these module globals at call time.
base.PRIMARY = PRIMARY
base.LAND = LAND
base.TACKLE = TACKLE
base.FLIGHT_TICK = FLIGHT_TICK
base.PRIMARY_TICKS = PRIMARY_TICKS
base.LAND_TICKS = LAND_TICKS
base.REVERSAL_TICKS = REVERSAL_TICKS
base.NATIVE_MOVES = NATIVE_MOVES
base.RESERVATIONS = RESERVATIONS
# 52 air ticks accumulate more Q16.16 truncation than the 41-tick weak Tackle; 0.01 world units
# (1/100 pixel) still catches any real retention or velocity difference.
base.MOTION_TOLERANCE = 0.01


def strong_damage(profile, phases, attack, frame, owner, guarded):
    """Native contact oracle: prefer the executed HitDef payload over re-evaluating operands."""
    source = phases['after-collision'][frame]['chars'][owner]
    operands = source['vars']
    latched = source['hitDef']['damage']
    computed = raw_damage(attack['dynamicDamage'], operands['var21'], operands['var6'],
                          max(1, operands['var23']), operands['fvar7'])
    is_latched = computed != latched
    if not is_latched:
        draw = next(row for row in reversed(phases['damage-rows'])
                    if row['phase'] == 'var21-draw' and row['seat'] == owner + 1 and row['frame'] <= frame)
        assert_equal(damage_roll(draw['rng'], profile['damageRules']['varianceMaximum']), operands['var21'],
                     'Tackle native variance')
    raw = latched
    victim = owner ^ 1
    # The engine commits the hit with the frame-start defense; a first contact therefore uses the
    # pre-hit reaction multiplier, while later hits already carry it in the frame-start snapshot.
    defense = phases['before-command'][frame]['chars'][victim]['finalDefense']
    before = phases['before-command'][frame]['chars'][victim]['life']
    chip = int(operands['fvar7'])
    assert_equal(chip, source['hitDef']['guardDamage'], f'Tackle native raw guard damage at F{frame}')
    dealt = committed_damage(chip if guarded else raw, source['attackMul'], defense, before)
    assert_equal(dealt, before - phases['end'][frame + 1]['chars'][victim]['life'],
                 f'Tackle native reaction-phase HP change at F{frame + 1}')
    return {'amount': dealt, 'raw': raw, 'computed': computed, 'latched': is_latched,
            'guardBase': chip, 'defense': defense}


def verify_contacts(profile, phases, move, events, moves, reentry, damage):
    """Contact oracle for 1210: HP delta is authoritative; a latched payload must stay latched."""
    mirror = phases['before-command'][0]['chars'][0]['facing'] < 0
    samples = []
    seen = {}
    for event in events:
        if event['move'] != TACKLE or event['kind'] not in ('Hit', 'Blocked'):
            continue
        logic, seat, target = (event[key] for key in ('frame', 'source', 'target'))
        guarded = event['kind'] == 'Blocked'
        landed, victim = moves[seat, logic], moves[target, logic]
        acting = landed['move'] == TACKLE
        earlier = logic if acting else logic - 1
        started = int(reentry[seat, earlier]['started'])
        tick = int(moves[seat, earlier]['elapsed']) + (not acting)
        active_tick = tick - move['startupFrames']
        attack, = (item for item in move['attacks']
                   if item['firstActiveFrame'] <= active_tick <= item['lastActiveFrame'])
        key = seat, started, attack['contactGroup']
        if key in seen:
            resets = [reset for reset in move.get('contactResetTicks', ())
                      if seen[key] < reset <= tick]
            if not resets:
                raise ValueError(f'duplicate Tackle contact group {key} at L{logic} without MoveHitReset')
        seen[key] = tick
        stop = attack['hitstopByOutcome']['block' if guarded else 'hit']
        assert_equal(stop['defenderFrames'], int(victim['stop']), f'Tackle defender HitPause at L{logic}')
        if acting:
            assert_equal(stop['attackerFrames'], int(landed['stop']), f'Tackle attacker HitPause at L{logic}')
        oracle = strong_damage(profile, phases, attack, logic - 14, seat ^ mirror, guarded)
        # Same contract as Stage 31: guarded chip is variance-free and must equal the native value.
        # A normal hit is committed by the host's own seeded stream, so compare it with the
        # host-derived amount; a latched (late-contact) hit must reproduce the retained
        # generation payload, which the native trace proves differs from the current operands.
        expected = oracle['amount'] if guarded or oracle['latched'] else normal_damage(profile, damage, moves, event, attack)
        assert_equal(expected, event['amount'], f'Tackle committed HP at L{logic}')
        assert_equal(expected,
                     int(moves[target, logic - 1]['health']) - int(victim['health']),
                     f'Tackle atomic HP at L{logic}')
        samples.append({**event, 'instance': started, 'effectiveTick': tick,
                        'group': attack['contactGroup'], 'native': oracle})
    if any(sample['native']['latched'] for sample in samples):
        assert_equal(True, any(sample['native']['latched'] and sample['native']['raw'] != sample['native']['computed']
                               for sample in samples), 'latched Tackle payload differs from re-evaluated operands')
    return samples


base.verify_contacts = verify_contacts


def verify_body(profile, changes, name, scene, phases, events, moves, reentry, lines):
    report = base.verify_body(profile, changes, name, scene, phases, events, moves, reentry, lines)
    body = report.get('body')
    if body is None:
        return report
    frames = body[0]['frames']
    last_air = next(row for row in frames if row['state'] == PRIMARY and row['stateTime'] == PRIMARY_TICKS - 1)
    assert_equal((PRIMARY_TICKS - 1, 51), (last_air['elapsed'], 51), 'last strong air tick')
    assert_equal(0.0, last_air['pos'][1], 'last strong air tick touches the floor')
    assert_equal(True, last_air['airborne'], 'last strong air tick is still airborne')
    first_land = next(row for row in frames if row['state'] == LAND and row['stateTime'] == 0)
    assert_equal((PRIMARY_TICKS, 0.0, (0.0, 0.0)), (first_land['elapsed'], first_land['pos'][1], first_land['vel']),
                 '1215 first tick is grounded and still')
    move = next(item for item in profile['moves'] if item['moveId'] == TACKLE)
    assert_equal(CONTACT_RESETS, tuple(move['contactResetTicks']), 'seven MoveHitReset ticks')
    assert_equal(7, len(move['attacks']), 'seven strong HitDef windows')
    assert_equal(6, len({attack['contactGroup'] for attack in move['attacks']}), 'six strong contact groups')
    assert_equal(['strongGround', 'strongAir1', 'strongAir2', 'strongAir3', 'strongAir4', 'strongAir5', 'strongAir5'],
                 [attack['retainedHitDef']['identity'] for attack in move['attacks']],
                 'retained HitDef identities per window')
    report['boundary'] = last_air
    return report


def pose_windows(actions, scene, events, committed, timelines, modes, *, phases=None):
    return base.pose_windows(actions, scene, events, committed, timelines, modes, phases=phases)


def run_realtime(options, name, scene, alias, actions, timelines):
    output = options.output / name / 'sprite'
    output.mkdir(parents=True)
    args, wanted = runtime_capture(options, replace(scene, guard_action=None), output, True, alias=alias)
    from power_wave_duel import VISUAL_FRAME
    lines = run_godot(options.godot, args, output / 'duel.log', output / 'end.png').decode('utf-8').splitlines()
    events = battle_events(lines)
    starts = verify_move_instances(scene, events, {}, {}, fixed=False)
    compare = lambda row: (row['kind'], row['source'], row['target'])
    assert_equal([compare(row) for row in scene.contacts],
                 [compare(row) for row in events if row['kind'] in CONTACTS], 'realtime strong Tackle contacts')
    windows, images = validate_captures(replace(scene, guard_action=None), events, lines, output, wanted, timelines,
                                       ('default', 'default'), False, check_reactions=False,
                                       move_validator=partial(pose_windows, actions))
    if not any(fighter['action'] in ('1210', '1215') for image in images for fighter in image['fighters']):
        raise ValueError('sparse capture did not present the live strong Tackle actions')
    logic = -1
    backlog, before, after = [], [], []
    target = before
    for line in lines:
        if match := VISUAL_FRAME.match(line):
            logic = int(match[1])
        elif line.startswith('WARNING: [BattleScene] 帧积压'):
            backlog.append(logic)
        elif line.startswith('[FrameCapture] '):
            target = after
        elif line.startswith('Project FPS:'):
            target.append(int(line.split()[2]))
    if not before or len(after) < 2 or min(before[-1], after[-1]) < int(options.fps) - 5:
        raise ValueError(f'insufficient measured samples for {options.fps} FPS: {before}, {after}')
    if any(starts[0]['frame'] <= tick < images[-1]['state'] for tick in backlog):
        raise ValueError(f'backlog within the sampled strong Tackle instance: {backlog}')
    stats = [before[-1], after[0], after[-1]]
    report = {'events': events, 'windows': windows, 'captures': images, 'fpsRequested': int(options.fps),
              'fpsAroundCapture': stats, 'rendererFps': {'before': before, 'after': after},
              'backlogAfterLogic': backlog}
    (output / 'trace.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    print(f'{name}: realtime {options.fps} FPS, samples {stats}, capture {images[0]["state"]}', flush=True)


def main():
    parser, options = validation_options(__doc__, PROFILE)
    identity = base.candidate_identity(options)
    (options.output / 'candidate.json').write_text(json.dumps(identity, indent=2) + '\n', encoding='utf-8')
    print(f'Stage 32 candidate files: {identity}', flush=True)
    alias = options.visual_alias or f'terry98-stage32-{options.mode}'
    root = ROOT / options.profile_dir
    profile = json.loads((root / f'{options.mode}.fighter.json').read_bytes())
    manifest = json.loads((ROOT / 'data/imported-characters/terry98/manifest.json').read_bytes())
    actions = {**ACTIONS, **{move: state for state, move in NATIVE_MOVES.items()
                             if state in (240, 245, 250, 300, 310, 1200, PRIMARY)}}
    if options.mode == 'mode2':
        actions[NATIVE_MOVES[240]] = 241
    timelines = {key: visual_timeline(manifest, key) for key in {*actions.values(), 210, 211, 1000, 1020, LAND}}
    failures = []
    for name in options.scene:
        try:
            native = locate(options.reference, options.mode, name, FAMILY)
            scene, phases, changes = fixture(native, name, capture_profile='Stage31', native_moves=NATIVE_MOVES,
                                             reservations=RESERVATIONS)
            if options.fps != 'fixed':
                run_realtime(options, name, scene, alias, actions, timelines)
                continue
            entries = [row['frame'] for row in scene.moves if row['to'] == PRIMARY]
            first = min(entries, default=5)
            capture = options.fixed_window or (first + 23, first + 102)
            run_case(options, name, native, timelines, profile, mode=options.mode, alias=alias,
                     prepared_scene=(replace(scene, captures=tuple(capture)), phases, changes),
                     fixed_checks=partial(verify_body, profile, changes, name),
                     pose_check=partial(pose_windows, actions, phases=phases), partial_capture=True,
                     recovery_check=verify_grounded_wave_recovery, allow_interrupted_spawn=True,
                     minimum_render_frames=max(phases['after-collision']) + 24,
                     extra_arguments=('--command-audit', '--reversal-audit'),
                     extra_authority=AUTHORITY_PREFIXES)
            trace = json.loads((options.output / name / 'sprite/trace.json').read_bytes())
            present = {row['action'] for image in trace['captures'] for row in image['fighters']}
            if entries and '1210' not in present:
                raise ValueError('no Vulkan submission presents Action 1210')
            if options.repeat_from:
                rows = [[line for line in (folder / name / 'sprite/duel.log').read_bytes().splitlines()
                         if line.startswith(AUTHORITY_PREFIXES)] for folder in (options.repeat_from, options.output)]
                if not rows[0]:
                    raise ValueError('no prior same-seed authority rows')
                from standing_light_kick_duel import require_same
                require_same(*rows, f'{name} same-seed replay')
                print(f'{name}: {len(rows[0])} same-seed authority rows', flush=True)
        except (ValueError, KeyError, IndexError, OSError, StopIteration, TimeoutExpired) as error:
            failures.append(name)
            print(f'{name}: FAIL {error!r}', flush=True)
            traceback.print_exc()
    assert_equal(identity, base.candidate_identity(options), 'candidate files remained stable during replay')
    if failures:
        parser.exit(1, 'Failed: ' + ', '.join(failures) + '\n')


if __name__ == '__main__':
    main()
