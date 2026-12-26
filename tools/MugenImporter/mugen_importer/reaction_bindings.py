"""Opt-in visual reactions. No move, state transition or guard permission is inferred."""
from collections import defaultdict
from hashlib import sha256
import re

from .air import _ACTION, _CLSN
from .combat import archive_inputs
from .sff import read_sff
from .source_ir import build_ir
from .source_text import source_lines


def values(row, key):
    return [v.lower() for k, v in row['entries'] if k == key]


def state_inventory(states):
    inherited, assertions = [], []
    for row in states:
        number = row['number']
        if number >= 0 and not values(row, 'anim'):
            # This is entry inheritance only. A controller can replace the
            # animation on the very first tick, even with the same action.
            inherited.append(number)
        for c in row['controllers']:
            if c['type'] != 'assertspecial' or not any(
                    k in ('flag', 'flag2', 'flag3') and v.lower() == 'noairguard'
                    for k, v in c['entries']):
                continue
            triggers = [(k, v) for k, v in c['entries'] if k.startswith('trigger')]
            constant = (number == -2 and triggers == [('trigger1', '1')]
                        and not values(c, 'redirectid') and values(c, 'persistent') in ([], ['1']))
            assertions.append(dict(state=number, line=c['line'], unconditionalMinusTwo=constant))
    return sorted(inherited), assertions


def unsupported_rows(air):
    """The general AIR reader projects away extra fields like alpha blending."""
    current = None
    for raw in source_lines(air):
        line = raw.partition(';')[0].strip()
        if line.startswith('['):
            match = _ACTION.fullmatch(line)
            current = int(match[1]) if match else None
        elif current in (47, 151, 152) and line and not _CLSN.match(line) and line.lower() != 'loopstart':
            parts = [v.strip() for v in line.split(',')]
            while parts and not parts[-1]:
                parts.pop()
            if (len(parts) not in (5, 6) or any(not re.fullmatch(r'-?[0-9]+', v) for v in parts[:5])
                    or (len(parts) == 6 and parts[5].upper() not in ('H', 'V', 'HV', 'VH'))):
                yield current


def inspect(manifest, ir, missing, unsupported):
    """Account for every AIR frame, independently of the StateDef inventory."""
    first = {}
    for i, sprite in enumerate(manifest['sprites']):
        first.setdefault((sprite['group'], sprite['image']), i)
    blocks = defaultdict(list)
    problems = defaultdict(set)
    blanks, absent = [], []
    if len(manifest['actions']) != len(ir['actions']):
        raise ValueError('AIR block count differs from source')
    for block, (action, original) in enumerate(zip(manifest['actions'], ir['actions'])):
        number = action['action']
        frames = action['frames']
        if (number != original['action'] or action['loop_start'] != original['loop_start']
                or [{k: v for k, v in frame.items() if k != 'sprite_index'} for frame in frames]
                != original['frames']):
            raise ValueError(f'AIR {number} differs from source')
        blocks[number].append(action)
        for index, frame in enumerate(frames):
            key = frame['group'], frame['image']
            blank = min(key) < 0
            expected = None if blank else first.get(key)
            if frame['sprite_index'] != expected or (expected is not None and type(frame['sprite_index']) is not int):
                raise ValueError(f'AIR {number} frame {index}: invalid first sprite index')
            if expected is None:
                (blanks if blank else absent).append([number, block, index, *key])
                problems[number].add('explicitBlank' if blank else 'missingSprite')

    states = defaultdict(list)
    for s in ir['states']:
        states[s['number']].append(s)
    inherited, assertions = state_inventory(ir['states'])
    clips, rejected = {}, {}
    for name, number in [('guard_crouch', 151), ('air_guard', 152), ('landing', 47)]:
        reasons = set(problems[number])
        if not blocks[number]:
            reasons.add('missingAction')
        elif len(blocks[number]) != 1:
            reasons.add('ambiguousAction')
        else:
            action = blocks[number][0]
            frames = action['frames']
            if not frames or any(f['time'] <= 0 for f in frames[:-1]) or frames[-1]['time'] == 0:
                reasons.add('unsupportedTimeline')
            if action['loop_start'] is not None:
                reasons.add('unprovedLoop')
        if number in unsupported:
            reasons.add('unsupportedAirRow')
        if any(g['field'] != 'stcommon' for g in missing):
            reasons.add('incompleteSource')
        if name == 'landing':
            if len(states[52]) != 1 or values(states[52][0], 'anim') != ['47']:
                reasons.add('unprovedState52')
        else:
            # The AIR guard-hit triplet is a visual convention. State 152
            # itself is ordinarily crouching. Never use its number or a
            # ChangeAnim 151 as proof of airborne guard.
            if any(len(blocks[n]) != 1 or not blocks[n][0]['frames'] for n in (150, 151)):
                reasons.add('unprovedGuardSeries')
            if name == 'air_guard':
                if len(blocks[151]) == len(blocks[152]) == 1 and blocks[151][0]['frames'] == blocks[152][0]['frames']:
                    reasons.add('indistinguishableCrouchPose')
                if any(a['unconditionalMinusTwo'] for a in assertions):
                    reasons.add('NoAirGuard')
                if states[154] and not guard_action(states[154], 'a', '152'):
                    reasons.add('unprovedAirGuardState')
            elif states[152] and not guard_action(states[152], 'c', '151'):
                reasons.add('unprovedCrouchGuardState')
        if reasons:
            rejected[name] = sorted(reasons)
        else:
            clips[name] = dict(action=number, loop=False)
    mapping = {state: name for state, name in [('AirBlockstun', 'air_guard'), ('Landing', 'landing')]
               if name in clips}
    return dict(visualId=manifest['character'], sourceSha256=manifest['sources']['zip_sha256'],
                clips=clips, states=mapping, rejected=rejected, noAirGuard=assertions,
                missingDependencies=sorted(g['field'] for g in missing),
                inheritedEntryStates=inherited, explicitBlanks=blanks, missingSprites=absent,
                duplicateActions=sorted(n for n, rows in blocks.items() if len(rows) > 1))


def guard_action(rows, posture, action):
    if len(rows) != 1 or values(rows[0], 'type') != [posture]:
        return False
    row = rows[0]
    changes = [c for c in row['controllers'] if c['type'] in ('changeanim', 'changeanim2')]
    header = values(row, 'anim')
    if not changes:
        return header == [action]
    if len(changes) != 1 or changes[0] is not row['controllers'][0] or header not in ([], [action]):
        return False
    entries = changes[0]['entries']
    return sorted((k, v.lower()) for k, v in entries) == [
        ('trigger1', '1'), ('type', 'changeanim'), ('value', action)]


def from_archive(path, manifest, definition='.def'):
    sources, air, missing, origin = archive_inputs(path, definition)
    refs = origin['dependencies']
    if 'coordinateScopeError' in sources.source_info or not sources.sprite_source or not sources.sprite_source[0]:
        raise ValueError('ambiguous DEF source for reaction bindings')
    sff = sources.sprite_source[1]
    expected = dict(zip_sha256=origin['zipSha256'], def_sha256=origin['definitionSha256'],
                    air_sha256=origin['memberSha256'][refs['anim']], sff_sha256=sha256(sff).hexdigest())
    if any(manifest['sources'][k] != v for k, v in expected.items()):
        raise ValueError('reaction sources differ from DEF archive')
    sprites = read_sff(sff)
    if len(sprites) != len(manifest['sprites']) or any(
            (s.group, s.image, s.x, s.y, s.linked_to) !=
            (m['group'], m['image'], m['origin_x'], m['origin_y'], m['link'])
            for s, m in zip(sprites, manifest['sprites'])):
        raise ValueError('sprite keys, axes or links differ from SFF')
    members = {file for key, file in refs.items() if re.fullmatch(r'cmd|stcommon|st[0-9]*', key)}
    ir = build_ir({k: v for k, v in sources.items() if k in members}, air)
    return inspect(manifest, ir, missing, set(unsupported_rows(air)))
