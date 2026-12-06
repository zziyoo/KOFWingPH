"""Build the Stage 33 Mode 2 Power Wave (States 1050/1070) candidate profile.

The default profile is copied byte-for-byte from the Stage 32 r2 parent. Only mode 2 gains
the real 1050 root move and the standard Projectile that the native 1070 helper creates.
"""

import argparse
from copy import deepcopy
from fractions import Fraction
import hashlib
import json
from pathlib import Path
import shutil
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools' / 'MugenImporter'))

from mugen_importer.air import parse_air  # noqa: E402
from mugen_importer import state200, state210  # noqa: E402

PARENT = ROOT / 'data' / 'imported-characters' / 'terry98-stage32-tackle-r2'
OUTPUT = ROOT / 'data' / 'imported-characters' / 'terry98-stage33-wave-r1'
AIR = (ROOT / 'local-mugen' / 'stage31-native-audit' / 'engine' / 'chars' / 'terry' / 'Terry.air')

MOVE_ID = 'TerryPowerWave1050'
COMMAND_ID = 'TerryPowerWave1050'
ENTITY_ID = 'TerryPowerWave1070'
OLD_RESERVED = 'ReservedMode2Wave'
PARENT_MOVE = 'TerryPowerWave1000'

STARTUP = 14
ACTIVE = 2
RECOVERY = 36
TOTAL = STARTUP + ACTIVE + RECOVERY
SPAWN_OFFSET = 64
SPEED_X = 4
LIFETIME = 301
LAST_HIT_FRAME = 300
EDGE_BOUND = 40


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


def action(actions, number):
    matches = [item for item in actions if item['action'] == number]
    require(len(matches) == 1, f'AIR Action {number} must be unique')
    return matches[0]


def hitboxes(action_record, clsn):
    return state200.collision_boxes(action_record, clsn, normalize_edges=True)


def build_projectile(air_actions, parent_span):
    attack = action(air_actions, 1071)
    clash = hitboxes(attack, 1)
    hurt = hitboxes(attack, 2)
    require(len(clash) == 1 and len(clash[0]) == 1 and len(hurt[0]) == 1,
            'Action 1071 must keep one Clsn1 and one Clsn2 box')
    local = clash[0][0]
    body = hurt[0][0]

    hit = deepcopy(parent_span['hit'])
    # State 1070's projectile is a single Low HitDef with air.fall: ground hits slide,
    # airborne targets launch and fall. Native guardflag MA makes Low behave as Mid here.
    hit.update({
        'height': 'Mid',
        'damage': 0,
        'hitstunFrames': 19,
        'blockstunFrames': 18,
        'groundKnockback': fraction(Fraction(21, 2)),
        'blockKnockback': fraction(Fraction(21, 2)),
        'groundKnockbackFriction': fraction(Fraction(63, 40)),
        'launchVelocityX': fraction(Fraction(9, 2)),
        'launchVelocityY': fraction(Fraction(13, 2)),
        'launchOnAirborneOnly': True,
        'knockdownFrames': 20,
        'wakeupFrames': 25,
        'hitstopFrames': 13,
        'hitstopByOutcome': {'hit': {'attackerFrames': 0, 'defenderFrames': 13},
                             'block': {'attackerFrames': 0, 'defenderFrames': 11}},
        'rejectsLyingTargets': True,
        'firstActiveFrame': 0,
        'lastActiveFrame': 0,
        **box_fields(body),
    })
    # offsets are the spawn anchor, not the hitbox centre
    hit.update({'offsetForward': fraction(SPAWN_OFFSET), 'offsetUp': fraction(0)})
    span_hit = deepcopy(hit)
    # ProjectileDefinition forbids per-outcome hitstop on its base hit payload.
    hit.pop('hitstopByOutcome', None)

    return {
        'projectileTypeId': ENTITY_ID,
        'hit': hit,
        'speedX': fraction(SPEED_X),
        'speedY': fraction(0),
        'lifetimeFrames': LIFETIME,
        'maxAlive': 1,
        'spawnAtActiveFrame': 0,
        'edgeBound': fraction(EDGE_BOUND),
        'timeline': {
            'movementFrames': LAST_HIT_FRAME,
            'requestPauseOnHit': True,
            'guardThreatFrames': LAST_HIT_FRAME,
            'respectsAirFollowupRestriction': True,
            'contactOnSpawnFrame': True,
            'removeAfterFirstContact': True,
            'projectileClash': True,
            'latchesDynamicDamageAtSpawn': True,
            'hitSpans': [
                {'firstFrame': 1, 'lastFrame': LAST_HIT_FRAME, 'contactOnEdge': True,
                 'guardDamage': 9,
                 'dynamicDamage': {'normalBase': 11, 'counterBase': 13, 'useContactDivisor': False},
                 'localHitbox': {
                     'minX': fraction(local[0]), 'maxX': fraction(local[2]),
                     'minY': fraction(-local[3]), 'maxY': fraction(-local[1])},
                 'hit': span_hit,
                 'launchGravity': fraction(Fraction(1, 2)),
                 'launchReaction': deepcopy(parent_span['launchReaction'])},
            ],
        },
    }


def build_mode2(parent_fighter, parent_binding, default_fighter, default_binding, air):
    fighter = deepcopy(parent_fighter)
    binding = deepcopy(parent_binding)
    binding['visualId'] = 'terry98-stage33-mode2'
    actions, diagnostics = parse_air(AIR.read_bytes().decode('latin-1'))
    require(not any('duplicate action 1050' in item or 'duplicate action 1071' in item
                    for item in diagnostics), 'duplicate Stage 33 AIR actions')
    root = action(actions, 1050)
    durations = [frame['time'] for frame in root['frames']]
    require(sum(durations) == TOTAL, 'Action 1050 must cover 52 ticks')

    command = next((item for item in fighter['commands'] if item['commandId'] == OLD_RESERVED), None)
    require(command is not None, 'parent mode 2 profile lost the reserved wave command')
    command['commandId'] = COMMAND_ID

    for move in fighter['moves']:
        for rule in move.get('reservedCancels', []):
            if rule['commandId'] == OLD_RESERVED:
                rule['commandId'] = COMMAND_ID

    default_by_id = {move['moveId']: move for move in default_fighter['moves']}
    default_wave = next(move for move in default_fighter['moves'] if move['moveId'] == PARENT_MOVE)
    parent_span = default_wave['projectiles'][0]['timeline']['hitSpans'][0]
    projectile = build_projectile(actions, parent_span)

    root_durations = [frame['time'] for frame in root['frames']]
    root_clsn2 = state200.collision_boxes(root, 2, normalize_edges=True)
    hurtbox_timeline = [
        {'frames': duration, 'boxes': [
            {'minX': fraction(x1), 'maxX': fraction(x2),
             'minY': fraction(-y2), 'maxY': fraction(-y1)} for x1, y1, x2, y2 in boxes]}
        for duration, boxes in zip(root_durations, root_clsn2, strict=True)]
    move = {
        'moveId': MOVE_ID,
        'commandId': COMMAND_ID,
        'allowedFrom': 'GroundIdle',
        'startupFrames': STARTUP,
        'activeFrames': ACTIVE,
        'recoveryFrames': RECOVERY,
        'guardThreatFrames': 17,
        'requiresNoActiveProjectiles': True,
        'hurtboxTimeline': hurtbox_timeline,
        'attacks': [],
        'cancels': [],
        'reservedCancels': [],
        'throws': [],
        'projectiles': [projectile],
    }
    require(sum(span['frames'] for span in move['hurtboxTimeline']) == TOTAL,
            'Action 1050 hurtbox timeline must cover the move')
    fighter['moves'].append(move)

    # State -2 var(1)=1/2 grants the same cancellation windows as the default wave.
    # Existing mode 2 reserved routes (235/245/250/310) stay authoritative for those sources.
    added = []
    for other in fighter['moves']:
        if other['moveId'] == MOVE_ID:
            continue
        reserved = any(rule.get('commandId') == COMMAND_ID for rule in other.get('reservedCancels', []))
        if reserved:
            continue
        source = default_by_id.get(other['moveId'])
        if source is None:
            continue
        for rule in source.get('cancels', []):
            if rule.get('targetMoveId') != PARENT_MOVE:
                continue
            cloned = deepcopy(rule)
            cloned['targetMoveId'] = MOVE_ID
            other.setdefault('cancels', []).insert(0, cloned)
            added.append((other['moveId'], cloned['windowFirstFrame'], cloned['windowLastFrame']))
    require({row[0] for row in added} == {
        'TerryStandLightPunch205', 'TerryStandLightPunch200', 'TerryStandHeavyPunch215',
        'TerryCrouchLightPunch400', 'TerryCrouchHeavyPunch410', 'TerryCrouchHeavyKick440',
        'TerryBackKnuckle300'}, 'Stage 33 must add every audited ordinary cancel source')

    binding['clips']['state1050'] = {'action': 1050, 'clock': 'move', 'loop': False}
    # The native Projectile itself is the invisible sprite -1,0; action 1070 is the
    # visible looping spawner animation and shares the same authoritative position.
    binding['clips'][f'projectile_{ENTITY_ID}'] = {'action': 1070, 'clock': 'phase', 'loop': True}
    binding['moves'][MOVE_ID] = {phase: 'state1050' for phase in ('Startup', 'Active', 'Recovery')}
    for clip in ('stage23_waveLow_initial', 'stage23_waveLow_slide'):
        binding['clips'][clip] = deepcopy(default_binding['clips'][clip])
    binding['hitReactions'][ENTITY_ID] = deepcopy(binding['hitReactions'].get(PARENT_MOVE.replace('1000', '1020'))
                                                  or default_binding['hitReactions']['TerryPowerWave1020'])
    return fighter, binding, {
        'durations': durations, 'addedCancels': added,
        'commandId': COMMAND_ID, 'moveId': MOVE_ID, 'entityId': ENTITY_ID,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--parent', type=Path, default=PARENT)
    parser.add_argument('--output', type=Path, default=OUTPUT)
    args = parser.parse_args()
    try:
        parent = {kind: json.loads((args.parent / f'{kind}.json').read_text(encoding='utf-8'))
                  for kind in ('default.fighter', 'default.binding', 'mode2.fighter', 'mode2.binding')}
        parent_hashes = {f'{kind}.json': digest(args.parent / f'{kind}.json') for kind in
                         ('default.fighter', 'default.binding', 'default.source',
                          'mode2.fighter', 'mode2.binding', 'mode2.source')}
        fighter, binding, audit = build_mode2(parent['mode2.fighter'], parent['mode2.binding'],
                                              parent['default.fighter'], parent['default.binding'], AIR)
        args.output.mkdir(parents=True, exist_ok=True)
        # Default mode is inherited verbatim: never re-serialise it.
        for name in ('default.fighter.json', 'default.binding.json', 'default.source.json'):
            (args.output / name).write_bytes((args.parent / name).read_bytes())
        docs = {
            'mode2.fighter.json': fighter,
            'mode2.binding.json': binding,
            'mode2.source.json': {
                'parentDirectory': args.parent.name, 'parentSha256': parent_hashes,
                'airSha256': digest(AIR), 'mode': 'mode2', **audit,
                'contract': {
                    'startupFrames': STARTUP, 'activeFrames': ACTIVE, 'recoveryFrames': RECOVERY,
                    'spawnOffsetForward': SPAWN_OFFSET, 'speedX': SPEED_X,
                    'lifetimeFrames': LIFETIME, 'edgeBound': EDGE_BOUND,
                    'contactOnSpawnFrame': True, 'removeAfterFirstContact': True,
                    'latchesDynamicDamageAtSpawn': True,
                    'damage': {'weakNormal': 11, 'weakCounter': 13, 'guard': 9},
                    'entityKind': 'standard-projectile-created-by-helper-1070',
                },
            },
        }
        for name, document in docs.items():
            (args.output / name).write_text(
                json.dumps(document, indent=2, sort_keys=True, ensure_ascii=False) + '\n', encoding='utf-8')
        print(json.dumps({name: digest(args.output / name) for name in docs}, indent=2, sort_keys=True))
    except (AssertionError, OSError, ValueError, KeyError, IndexError) as error:
        parser.exit(2, f'Stage 33 mode 2 wave: {error}\n')


if __name__ == '__main__':
    main()
