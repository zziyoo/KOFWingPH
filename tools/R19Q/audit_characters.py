"""Audit source archives, generated atlases and preview bindings for four R17 characters.

The audit is read-only.  It verifies the generated assets against the authorized source
archives pixel-by-pixel (character palette policy), checks AIR/manifest/binding frame
integrity, and classifies every normal move and command route against the strict subset
that can be represented by the current plain fighter schema.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
sys.path.insert(0, str(ROOT / 'tools/R17'))
sys.path.insert(0, str(ROOT / 'tools/R19Q'))

from mugen_importer.air import parse_air  # noqa: E402
from mugen_importer.pcx import decode_pcx, read_act  # noqa: E402
from mugen_importer.sff import read_sff  # noqa: E402
from PIL import Image  # noqa: E402
from import_characters import CHARACTERS  # noqa: E402
from build_profiles import fields, number  # noqa: E402
from apply_basic_bindings import source_states  # noqa: E402

ENGINE_REQUIRED_CLIPS = ('idle', 'walk', 'walk_back', 'crouch', 'pre_jump', 'jump',
                         'jump_forward', 'jump_back', 'guard', 'guard_crouch', 'air_guard',
                         'landing', 'hurt', 'air_hurt', 'knockdown', 'wakeup')
REQUIRED_STATES = ('Standing', 'Walking', 'Crouching', 'PreJump', 'Airborne',
                   'Hitstun', 'AirHitstun', 'Blockstun', 'AirBlockstun',
                   'Knockdown', 'Wakeup', 'Landing')
NORMAL_STATE_WHITELIST = {'hitdef', 'playsnd', 'changestate'}


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def split_values(text: str) -> list[str]:
    return [part.strip() for part in text.split(',')]


def literal_int(text: str):
    try:
        return int(text.strip())
    except ValueError:
        return None


def decode_source_sprites(sprites, act):
    """Mirror mugen_importer palette-policy=character decoding."""
    first = next(s for s in sprites if (s.group, s.image) == (0, 0))
    character_palette = decode_pcx(first.pcx).palette
    shared = [None]
    decoded = {}
    for index, sprite in enumerate(sprites):
        if sprite.linked_to is not None:
            decoded[index] = decoded[sprite.linked_to]
            continue
        native = decode_pcx(sprite.pcx, shared[0] if sprite.same_palette else None)
        shared[0] = native.palette
        if character_palette is not None and native.palette == character_palette:
            image = decode_pcx(sprite.pcx, act)
        else:
            image = native
        decoded[index] = image.rgba
    return decoded


def black_stats(rgba: bytes) -> tuple[int, int]:
    opaque = black = 0
    for offset in range(0, len(rgba), 4):
        if rgba[offset + 3]:
            opaque += 1
            if max(rgba[offset], rgba[offset + 1], rgba[offset + 2]) <= 32:
                black += 1
    return opaque, black


def audit_visual(visual: str, root: Path) -> dict:
    directory = root / 'data/characters' / visual
    raw_root = root / 'local-mugen/r17/raw' / visual
    manifest = json.loads((directory / 'manifest.json').read_text(encoding='utf-8'))
    record = json.loads((root / 'docs/r17/sources' / f'{visual}.json').read_text(encoding='utf-8'))
    raw_files = record['files']
    missing_raw = [item['path'] for item in raw_files
                   if not (raw_root / item['path']).is_file()
                   or sha256(raw_root / item['path']) != item['sha256']]
    sff_path = next(raw_root.rglob('*.sff'))
    air_path = next(raw_root.rglob('*.air'))
    def_path = next(raw_root.rglob('*.def'))
    act_name = next(c[4] for c in CHARACTERS if c[0] == visual)
    act_path = next(p for p in raw_root.rglob('*') if p.name.lower() == act_name.split('/')[-1].lower())
    sprites = read_sff(sff_path.read_bytes())
    act = read_act(act_path.read_bytes())
    decoded = decode_source_sprites(sprites, act)
    pages: dict[int, Image.Image] = {}

    def atlas_crop(region: dict) -> bytes:
        page_number = region['page']
        if page_number not in pages:
            pages[page_number] = Image.open(directory / f'atlas-{page_number:03d}.png').convert('RGBA')
        x, y, w, h = region['x'], region['y'], region['w'], region['h']
        return pages[page_number].crop((x, y, x + w, y + h)).tobytes()

    pixel_mismatch = dimension_mismatch = 0
    mismatch_groups: Counter = Counter()
    mismatch_samples: list[dict] = []
    source_black = []
    atlas_black = []
    for entry in manifest['sprites']:
        index = entry['index']
        region = entry['region']
        current = atlas_crop(region)
        expected = decoded.get(index)
        if expected is None or len(expected) != len(current):
            dimension_mismatch += 1
            continue
        if current != expected:
            visible = sum(1 for k in range(0, len(current), 4)
                          if current[k + 3] != expected[k + 3]
                          or (current[k + 3] and current[k:k + 3] != expected[k:k + 3]))
            pixel_mismatch += 1
            mismatch_groups[entry['group']] += 1
            if len(mismatch_samples) < 10:
                mismatch_samples.append({'group': entry['group'], 'image': entry['image'],
                                         'index': index, 'visibleDiffPixels': visible})
        op, blk = black_stats(current)
        if op and blk == op:
            atlas_black.append([entry['group'], entry['image']])
    for index, rgba in decoded.items():
        op, blk = black_stats(rgba)
        if op and blk == op:
            source_black.append([sprites[index].group, sprites[index].image])
    # Manifest sources must match the actual raw inputs.
    sources_match = {
        'sff': manifest['sources'].get('sff_sha256') == sha256(sff_path),
        'air': manifest['sources'].get('air_sha256') == sha256(air_path),
        'def': manifest['sources'].get('def_sha256') == sha256(def_path),
        'act': manifest['sources'].get('act_sha256') == sha256(act_path),
        'zip': manifest['sources'].get('zip_sha256') == record['archiveSha256'],
    }
    return {
        'archive': record['archive'],
        'archiveSha256': record['archiveSha256'],
        'rawFiles': len(raw_files),
        'rawFileMismatches': missing_raw,
        'sourcesMatch': sources_match,
        'spriteCount': len(sprites),
        'manifestSpriteCount': len(manifest['sprites']),
        'pixelMismatch': pixel_mismatch,
        'dimensionMismatch': dimension_mismatch,
        'mismatchGroups': dict(sorted(mismatch_groups.items())),
        'mismatchSamples': mismatch_samples,
        'sourceBlackKeys': sorted(source_black),
        'atlasBlackKeys': sorted(atlas_black),
        'sourceBlackEqualsAtlas': sorted(source_black) == sorted(atlas_black),
        'airDiagnostics': manifest.get('diagnostics', []),
        'airDiagnosticCount': len(manifest.get('diagnostics', [])),
        'missingSpriteDiagnosticCount': sum(1 for line in manifest.get('diagnostics', [])
                                            if 'missing sprite' in line),
    }


def audit_binding(visual: str, root: Path) -> dict:
    directory = root / 'data/characters' / visual
    manifest = json.loads((directory / 'manifest.json').read_text(encoding='utf-8'))
    binding = json.loads((directory / 'binding.json').read_text(encoding='utf-8'))
    actions = {a['action']: a for a in manifest['actions']}
    sprites = {s['index']: s for s in manifest['sprites']}
    first_index = {}
    for sprite in manifest['sprites']:
        first_index.setdefault((sprite['group'], sprite['image']), sprite['index'])
    # Source AIR frame equality (independent of manifest generation).
    raw_air = next((root / 'local-mugen/r17/raw' / visual).rglob('*.air'))
    source_actions, _ = parse_air(raw_air.read_text(encoding='latin1'))
    source_by_action = {}
    for action in source_actions:
        source_by_action.setdefault(action['action'], action)
    clip_issues = []
    clips = binding['clips']
    for name, clip in sorted(clips.items()):
        action_number = clip['action'] if isinstance(clip, dict) else clip
        action = actions.get(action_number)
        if action is None:
            clip_issues.append({'clip': name, 'issue': 'action_missing', 'action': action_number})
            continue
        schedule = clip.get('frameSchedule') if isinstance(clip, dict) else None
        if schedule is not None:
            # build_profiles appends the frame index per rendered tick
            expected_schedule = []
            for index, frame in enumerate(action['frames']):
                time = frame['time']
                duration = time if time > 0 else (1 if time == -1 else 0)
                expected_schedule.extend([index] * duration)
            if schedule != expected_schedule:
                clip_issues.append({'clip': name, 'issue': 'schedule_mismatch',
                                    'length': len(schedule), 'expected': len(expected_schedule)})
        source_action = source_by_action.get(action_number)
        if source_action is None:
            clip_issues.append({'clip': name, 'issue': 'source_action_missing', 'action': action_number})
        else:
            manifest_frames = [(f['group'], f['image'], f['x'], f['y'], f['time'], f.get('flip', ''))
                               for f in action['frames']]
            source_frames = [(f['group'], f['image'], f['x'], f['y'], f['time'], f.get('flip', ''))
                             for f in source_action['frames']]
            if manifest_frames != source_frames:
                clip_issues.append({'clip': name, 'issue': 'air_frames_differ'})
        for number, frame in enumerate(action['frames']):
            if frame['group'] < 0 or frame['image'] < 0:
                continue
            index = frame.get('sprite_index')
            if index is None or index not in sprites:
                clip_issues.append({'clip': name, 'action': action_number, 'frame': number,
                                    'issue': 'missing_sprite_index', 'key': [frame['group'], frame['image']]})
                continue
            sprite = sprites[index]
            declared = (frame['group'], frame['image'])
            if (sprite['group'], sprite['image']) != declared:
                clip_issues.append({'clip': name, 'action': action_number, 'frame': number,
                                    'issue': 'sprite_key_mismatch',
                                    'declared': list(declared),
                                    'actual': [sprite['group'], sprite['image']]})
            elif first_index.get(declared) != index:
                clip_issues.append({'clip': name, 'action': action_number, 'frame': number,
                                    'issue': 'sprite_not_first_index',
                                    'index': index, 'firstIndex': first_index.get(declared)})
    required = {clip: clip in clips for clip in ENGINE_REQUIRED_CLIPS}
    return {
        'clipCount': len(clips),
        'moveClipCount': len(binding.get('moves', {})),
        'requiredClips': required,
        'legacyCrouchGuardNamePresent': 'crouch_guard' in clips,
        'clipIssues': clip_issues,
        'issueCount': len(clip_issues),
    }


def audit_presentation(visual: str, fighter: str, root: Path) -> dict:
    binding = json.loads((root / 'data/characters' / visual / 'binding.json').read_text(encoding='utf-8'))
    presentation = json.loads((root / 'data/presentation' / f'{fighter}.json').read_text(encoding='utf-8'))
    animations = {a['name'] for a in presentation['animations']}
    clips = set(binding['clips'])
    states = presentation['states']
    missing_animation = sorted(animations - clips)
    missing_clips = sorted(clips - animations)
    bad_states = {state: clip for state, clip in states.items() if clip not in animations}
    required_missing = [state for state in REQUIRED_STATES if state not in states]
    return {
        'animationCount': len(animations),
        'stateCount': len(states),
        'animationsWithoutClip': missing_animation,
        'clipsWithoutAnimation': missing_clips,
        'statesReferencingMissingAnimation': bad_states,
        'missingRequiredStates': required_missing,
    }


def state_block(parsed: list[dict], number: int):
    for file in parsed:
        owner = None
        header = None
        controllers = []
        for section in file['sections']:
            match = re.fullmatch(r'statedef\s+(-?\d+)', section['section'], re.I)
            if match:
                if owner == number and header is not None:
                    return file['path'], header, controllers
                owner = int(match[1])
                header = section if owner == number else None
                controllers = []
            elif owner == number and section['section'].lower().startswith('state'):
                controllers.append(section)
        if owner == number and header is not None:
            return file['path'], header, controllers
    return None


def normal_move_reasons(state) -> tuple[list[str], dict]:
    if state is None:
        return ['source_state_missing'], {}
    _, header, controllers = state
    reasons: list[str] = []
    hitdefs = []
    for controller in controllers:
        values = fields(controller)
        kind = values.get('type', '').strip().lower()
        triggers = [f['value'] for f in controller['fields'] if f['key'].startswith('trigger')]
        if kind == 'hitdef':
            hitdefs.append((controller, values, triggers))
        elif kind == 'playsnd':
            continue
        elif kind == 'changestate':
            if not any(re.fullmatch(r'AnimTime\s*=\s*0', t.strip(), re.I) for t in triggers) \
                    or values.get('value', '').strip() not in ('0', '11'):
                reasons.append('controller:changestate-unsupported-exit')
        elif kind in ('', 'null'):
            continue
        else:
            reasons.append('controller:' + kind)
    if len(hitdefs) != 1:
        reasons.append(f'hitdef_count:{len(hitdefs)}')
    for controller, values, triggers in hitdefs:
        for trigger in triggers:
            if not re.fullmatch(r'(time|AnimElem)\s*=\s*\d+(\s*,\s*=?\s*1)?', trigger.strip(), re.I):
                reasons.append('hitdef_trigger:' + trigger.strip())
        damage = split_values(values.get('damage', '0'))
        if not all(literal_int(v) is not None and int(v) >= 0 for v in damage):
            reasons.append('dynamic_damage:' + values.get('damage', ''))
        if 'priority' in values and values['priority'].replace(' ', '').lower() != '4,hit':
            reasons.append('priority:' + values['priority'])
        animtype = values.get('animtype', 'Light').strip().lower()
        if animtype not in ('light', 'hard'):
            reasons.append('ground_reaction:' + values.get('animtype', ''))
        if 'guard.velocity' in values:
            try:
                guard_velocity = number(values['guard.velocity'])
            except (ValueError, SyntaxError, ZeroDivisionError):
                reasons.append('guard_velocity:' + values['guard.velocity'])
            else:
                if guard_velocity > 0:
                    reasons.append('guard_pull:' + values['guard.velocity'])
        for key in ('ground.velocity',):
            if key in values:
                parts = split_values(values[key])
                try:
                    velocity = number(parts[0])
                except (ValueError, SyntaxError, ZeroDivisionError):
                    reasons.append(f'{key}:' + values[key])
                    continue
                if len(parts) != 1:
                    reasons.append(f'{key}_multi_value:' + values[key])
                elif velocity > 0:
                    reasons.append(f'{key}_positive:' + values[key])
        hittime = literal_int(values.get('ground.hittime', '0'))
        slidetime = literal_int(values.get('ground.slidetime', values.get('ground.hittime', '0')))
        if hittime is None or slidetime is None or hittime < 1:
            reasons.append('hittime:' + values.get('ground.hittime', ''))
        elif slidetime != hittime:
            reasons.append(f'slide_duration:{slidetime}!={hittime}')
        guardflag = values.get('guardflag', 'MA').strip().upper()
        if guardflag not in ('MA', 'HA', 'LA', 'M', 'H', 'L'):
            reasons.append('guardflag:' + guardflag)
        hitflag = values.get('hitflag', 'MAF').strip().upper()
        if set(hitflag) - set('MAF') or not hitflag:
            reasons.append('hitflag:' + hitflag)
        if 'sparkno' in values or 'guard.sparkno' in values or 'sparkxy' in values \
                or 'hitsound' in values or 'guardsound' in values:
            # These need the public NewKOF feedback adapter; recorded as adaptation, not a blocker.
            pass
        if 'getpower' not in values or 'givepower' not in values:
            reasons.append('missing_power_rule')
    summary = {
        'source': None if state is None else state[0],
        'line': None if state is None else state[1]['line'],
        'controllers': [fields(c).get('type', '').lower() for c in controllers],
    }
    return reasons, summary


def audit_blockers(visual: str, fighter: str, root: Path) -> dict:
    parsed = json.loads((root / 'local-mugen/r17/parsed' / f'{visual}.json').read_text(encoding='utf-8'))
    fighter_doc = json.loads((root / 'data/fighters/r17' / f'{fighter}.json').read_text(encoding='utf-8'))
    movers = []
    for move in fighter_doc['moves']:
        match = re.search(r'Normal(\d+)$', move['moveId'])
        state_number = int(match.group(1)) if match else None
        state = state_block(parsed, state_number) if state_number is not None else None
        reasons, summary = normal_move_reasons(state)
        movers.append({'moveId': move['moveId'], 'state': state_number,
                       'commandId': move['commandId'], 'action': move.get('action'),
                       'hasAttacks': bool(move.get('attacks')), 'convertible': not reasons,
                       'reasons': reasons, 'source': summary.get('source'),
                       'sourceLine': summary.get('line'), 'controllerTypes': summary.get('controllers')})
    # Command routes from CMD Statedef -1.
    routes = []
    cmd_controller_types: Counter = Counter()
    for file in parsed:
        if not file['path'].lower().endswith('.cmd'):
            continue
        owner = None
        for section in file['sections']:
            match = re.fullmatch(r'statedef\s+(-?\d+)', section['section'], re.I)
            if match:
                owner = int(match[1])
                continue
            if owner != -1:
                continue
            values = fields(section)
            kind = values.get('type', '').strip().lower()
            cmd_controller_types[kind] += 1
            if kind != 'changestate':
                continue
            triggers = [f['value'] for f in section['fields'] if f['key'].startswith('trigger')]
            commands = sorted({m.group(1) for t in triggers for m in re.finditer(r'[Cc]ommand\s*=\s*"([^"]+)"', t)})
            route_commands = [c for c in commands]
            if not route_commands:
                continue
            mp = re.fullmatch(r'[Ii]f[Ee]lse\(.*?,(.*?),(.*?)\)', values.get('value', '').strip())
            targets = []
            raw_value = values.get('value', '').strip()
            if raw_value.isdigit():
                targets = [int(raw_value)]
            elif mp:
                targets = [int(x.strip()) for x in mp.groups() if x.strip().isdigit()]
            for command in route_commands:
                if command in ('recovery', 'jump', 'FF', 'BB'):
                    continue
                routes.append({'command': command, 'rawState': raw_value, 'targets': targets,
                               'sourceLine': section['line'],
                               'time': values.get('time')})
    grouped = {}
    for route in routes:
        key = route['command']
        entry = grouped.setdefault(key, {'command': key, 'targets': [], 'rawStates': [], 'blocked': True,
                                         'reasons': []})
        for target in route['targets']:
            if target not in entry['targets']:
                entry['targets'].append(target)
        if route['rawState'] not in entry['rawStates']:
            entry['rawStates'].append(route['rawState'])
        if not route['targets'] and 'non_numeric_target_state' not in entry['reasons']:
            entry['reasons'].append('non_numeric_target_state')
    # Summarise controller types used by each special/super destination state.
    states = source_states(parsed)
    for entry in grouped.values():
        unsupported = Counter()
        for target in entry['targets']:
            state = states.get(target)
            if state is None:
                if 'target_state_missing' not in entry['reasons']:
                    entry['reasons'].append('target_state_missing')
                continue
            for controller in state['controllers']:
                kind = fields(controller).get('type', '').strip().lower()
                if kind not in NORMAL_STATE_WHITELIST:
                    unsupported[kind or 'empty'] += 1
        if unsupported:
            entry['reasons'].append('unsupported_controllers:' +
                                    ','.join(f'{k}x{v}' for k, v in sorted(unsupported.items())))
        if not entry['reasons']:
            entry['reasons'].append('requires_source_state_program')
        entry['specialRoutes'] = sorted(entry['rawStates'])
    normal_convertible = sum(1 for row in movers if row['convertible'])
    return {
        'normalMoves': movers,
        'normalConvertible': normal_convertible,
        'normalBlocked': len(movers) - normal_convertible,
        'commandRoutes': sorted(grouped.values(), key=lambda item: item['command']),
        'commandRouteCount': len(grouped),
        'cmdControllerTypes': dict(sorted(cmd_controller_types.items())),
    }


def dependencies_for(visual: str, root: Path) -> list[dict]:
    record = json.loads((root / 'docs/r17/sources' / f'{visual}.json').read_text(encoding='utf-8'))
    parsed = json.loads((root / 'local-mugen/r17/parsed' / f'{visual}.json').read_text(encoding='utf-8'))
    def_file = next(f for f in parsed if f['path'].lower().endswith('.def'))
    files_section = next(s for s in def_file['sections'] if s['section'].lower() == 'files')
    raw_root = root / 'local-mugen/r17/raw' / visual
    base = raw_root / Path(def_file['path']).parent
    result = []
    for field in files_section['fields']:
        value = field['value'].strip().strip('"')
        if field['key'] == 'stcommon':
            present = any(p.name.lower() == value.lower() for p in base.rglob('*'))
            result.append({'key': field['key'], 'path': value, 'present': present})
    return result


def audit_character(visual: str, fighter: str, display: str, root: Path) -> dict:
    return {
        'visualId': visual,
        'fighterId': fighter,
        'displayName': display,
        'dependencies': dependencies_for(visual, root),
        'visual': audit_visual(visual, root),
        'binding': audit_binding(visual, root),
        'presentation': audit_presentation(visual, fighter, root),
        'blockers': audit_blockers(visual, fighter, root),
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--root', type=Path, default=ROOT)
    args = parser.parse_args()
    characters = [audit_character(visual, fighter, display, args.root)
                  for visual, fighter, display, _, _ in CHARACTERS]
    report = {
        'schema': 1,
        'scope': 'Read-only source/asset/binding audit for four hidden R17 preview characters.',
        'characters': characters,
        'summary': {
            'characters': len(characters),
            'pixelMismatch': sum(c['visual']['pixelMismatch'] for c in characters),
            'clipIssues': sum(c['binding']['issueCount'] for c in characters),
            'requiredClipsMissing': {c['visualId']: [k for k, v in c['binding']['requiredClips'].items() if not v]
                                     for c in characters if not all(c['binding']['requiredClips'].values())},
            'presentationRequiredStatesMissing': {c['visualId']: c['presentation']['missingRequiredStates']
                                                   for c in characters
                                                   if c['presentation']['missingRequiredStates']},
            'normalConvertible': sum(c['blockers']['normalConvertible'] for c in characters),
            'normalBlocked': sum(c['blockers']['normalBlocked'] for c in characters),
            'releaseAccepted': False,
        },
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n',
                           encoding='utf-8', newline='\n')
    print(json.dumps(report['summary'], ensure_ascii=False, indent=2))


if __name__ == '__main__':
    main()
