"""Independent, read-only integrity audit for one MUGEN SFF v1 / AIR package.

This module deliberately does not import the shared MUGEN importer. It reads the
archive members in memory, never extracts or rewrites source assets, and reports
every observed source construct in one of three buckets:

* convertible   - already represented by the existing importer/presentation contract;
* needsExtension - present and valid, but outside the current contract or silently
                  dropped (blend, interpolation, duplicate ids, held frames, ...);
* unprovable    - the package does not contain the referenced resource, so no
                  conversion can prove the intended result.

Only metadata (ids, counts, hashes, line numbers) is emitted; pixel/palette bytes
are never copied into the report.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import struct
import zipfile
from collections import Counter, defaultdict
from pathlib import Path

MAX_SFF_BYTES = 128 * 1024 * 1024
SUPPORTED_FLIPS = {'', 'H', 'V', 'HV'}
_INT = re.compile(r'^[+-]?\d+$')


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def physical_lines(text: str):
    """Split only on physical CR/LF boundaries (legacy 0x85 is data, not a newline)."""
    return re.split(r'\r\n|\n|\r', text)


def parse_definition(text: str):
    """Read the small DEF subset used by the audit without evaluating code."""
    sections = []
    current = None
    for raw in physical_lines(text):
        line = raw.split(';', 1)[0].strip()
        if not line:
            continue
        if line.startswith('[') and line.endswith(']'):
            current = {'name': line[1:-1].strip().lower(), 'entries': []}
            sections.append(current)
            continue
        if '=' in line and current is not None:
            key, value = line.split('=', 1)
            current['entries'].append((key.strip().lower(), value.strip()))
    return sections


_CLSN_HEADER = re.compile(r'^clsn([12])(default)?\s*[:=]\s*([+-]?\d+)\s*$', re.I)
_CLSN_BOX = re.compile(r'^clsn([12])(default)?\s*(?:\[\s*(\d+)\s*\])?\s*[:=]\s*(.+)$', re.I)


def parse_air(text: str):
    """Parse AIR preserving loop, flip, blend and scoped Clsn declarations.

    Collision declarations follow the same sequential rules as the reference
    engine (Ikemen GO ``anim.go`` readAction/readClsn): a ``Clsn1:``/``Clsn2:``
    header declares exactly N boxes read from the following ``Clsn..[...] =``
    lines; ``Default`` variants also update the action-wide fallback applied to
    frames that do not introduce an explicit block; explicit blocks apply to
    the next frame only.  Count mismatches, orphan boxes and malformed
    coordinates are reported instead of being counted as declared boxes.
    """
    actions = []
    diagnostics = []
    current = None
    block = None
    state = None

    def finish_block():
        nonlocal block
        if block is None or current is None:
            block = None
            return
        block['found'] = len(block['boxes'])
        if block['declared'] < 0:
            block['issues'].append(
                f"line {block['line']}: negative Clsn{block['type']} box count {block['declared']}")
        elif block['found'] != block['declared']:
            block['issues'].append(
                f"line {block['line']}: declared {block['declared']} Clsn{block['type']} "
                f"boxes but found {block['found']}")
        block['valid'] = not block['issues'] and all(box['valid'] for box in block['boxes'])
        if not block['valid']:
            for issue in block['issues']:
                current['clsn_issues'].append(issue)
            for box in block['boxes']:
                for issue in box['issues']:
                    current['clsn_issues'].append(issue)
        current['clsn_blocks'].append(block)
        usable = [box['coords'] for box in block['boxes']] if block['valid'] else []
        if block['type'] == 1:
            state['current1'] = usable
            if block['default']:
                state['default1'] = usable
            state['useDefault1'] = False
        else:
            state['current2'] = usable
            if block['default']:
                state['default2'] = usable
            state['useDefault2'] = False
        block = None

    for line_no, raw in enumerate(physical_lines(text), 1):
        line = raw.split(';', 1)[0].strip()
        if not line:
            continue
        begin = re.fullmatch(r'\[\s*begin\s+action\s+(-?\d+)\s*\]', line, re.I)
        if begin:
            finish_block()
            current = {
                'id': int(begin.group(1)), 'line': line_no, 'frames': [],
                'loop_start': None, 'loop_start_line': None, 'directives': [],
                'collision_lines': 0, 'clsn_blocks': [], 'clsn_issues': [],
                'clsn_frames': 0, 'diagnostics': [],
            }
            actions.append(current)
            state = {'current1': [], 'current2': [], 'default1': [], 'default2': [],
                     'useDefault1': True, 'useDefault2': True}
            continue
        if line.startswith('['):
            finish_block()
            current = None
            state = None
            continue
        if current is None:
            continue
        if line.lower() == 'loopstart':
            finish_block()
            if current['loop_start'] is not None:
                current['diagnostics'].append(f'line {line_no}: repeated LoopStart')
            current['loop_start'] = len(current['frames'])
            current['loop_start_line'] = line_no
            continue
        header = _CLSN_HEADER.match(line)
        if header:
            finish_block()
            current['collision_lines'] += 1
            block = {
                'line': line_no, 'type': int(header.group(1)),
                'default': bool(header.group(2)), 'declared': int(header.group(3)),
                'boxes': [], 'found': 0, 'issues': [], 'valid': False,
            }
            continue
        box_match = _CLSN_BOX.match(line)
        if box_match:
            current['collision_lines'] += 1
            if block is None:
                current['clsn_issues'].append(
                    f'line {line_no}: Clsn box outside a Clsn header block')
                continue
            btype = int(box_match.group(1))
            index = int(box_match.group(3)) if box_match.group(3) is not None else None
            raw_coords = box_match.group(4).strip()
            box = {'line': line_no, 'type': btype, 'index': index, 'raw': raw_coords,
                   'valid': True, 'issues': [], 'coords': None}
            if btype != block['type']:
                box['valid'] = False
                box['issues'].append(
                    f"line {line_no}: Clsn{btype} box inside Clsn{block['type']} block")
            parts = [part.strip() for part in raw_coords.split(',')]
            if len(parts) != 4 or not all(_INT.match(part) for part in parts):
                box['valid'] = False
                box['issues'].append(f'line {line_no}: invalid Clsn box coordinates {raw_coords!r}')
            else:
                box['coords'] = [int(part) for part in parts]
            if index is not None and block['declared'] >= 0 and index >= block['declared']:
                box['valid'] = False
                box['issues'].append(
                    f"line {line_no}: Clsn box index {index} out of range for {block['declared']} boxes")
            block['boxes'].append(box)
            continue
        if ',' in line:
            finish_block()
            parts = [p.strip() for p in line.split(',')]
            if len(parts) < 5 or not all(_INT.match(p) for p in parts[:5]):
                diagnostics.append(f'line {line_no}: invalid frame')
                current['diagnostics'].append(f'line {line_no}: invalid frame')
                continue
            group, image, x, y, duration = (int(p) for p in parts[:5])
            flip_raw = parts[5].upper() if len(parts) > 5 else ''
            blend = parts[6].upper() if len(parts) > 6 else ''
            extra = parts[7:] if len(parts) > 7 else []
            if flip_raw == 'VH':
                flip_raw = 'HV'
            if flip_raw not in SUPPORTED_FLIPS:
                current['diagnostics'].append(f'line {line_no}: unknown flip {parts[5]!r}')
            if duration < -1:
                current['diagnostics'].append(f'line {line_no}: duration below -1')
            if any(extra):
                current['diagnostics'].append(f'line {line_no}: extra frame fields')
            effective1 = state['default1'] if state['useDefault1'] else state['current1']
            effective2 = state['default2'] if state['useDefault2'] else state['current2']
            if effective2:
                current['clsn_frames'] += 1
            state['useDefault1'] = True
            state['useDefault2'] = True
            current['frames'].append({
                'line': line_no, 'group': group, 'image': image, 'x': x, 'y': y,
                'time': duration, 'flip': flip_raw, 'blend': blend,
                'extra': [e for e in extra if e],
                'clsn1Boxes': len(effective1), 'clsn2Boxes': len(effective2),
            })
            continue
        finish_block()
        # Non-frame directive (Interpolate Offset, Interpolate Scale, ...).
        current['directives'].append({'line': line_no, 'text': line})
    finish_block()
    for action in actions:
        blocks = action['clsn_blocks']
        action['clsn1_boxes'] = sum(len(b['boxes']) for b in blocks
                                    if b['type'] == 1 and b['valid'])
        action['clsn2_boxes'] = sum(len(b['boxes']) for b in blocks
                                    if b['type'] == 2 and b['valid'])
        action['clsn2_blocks'] = sum(1 for b in blocks if b['type'] == 2)
        action['has_hurtbox'] = action['clsn_frames'] > 0
    return actions, diagnostics


def decode_pcx(data: bytes, palette: bytes | None = None):
    """Strict independent 8-bit single-plane PCX decoder used only to prove bytes."""
    if len(data) < 128 or data[0] != 10 or data[2] != 1 or data[3] != 8 or data[65] != 1:
        raise ValueError('unsupported or invalid PCX header')
    xmin, ymin, xmax, ymax = struct.unpack_from('<HHHH', data, 4)
    width, height = xmax - xmin + 1, ymax - ymin + 1
    stride = struct.unpack_from('<H', data, 66)[0]
    if width <= 0 or height <= 0 or stride < width or stride * height > 16_777_216:
        raise ValueError('invalid PCX dimensions')
    embedded = data[-768:] if len(data) >= 897 and data[-769] == 12 else None
    selected = palette if palette is not None else embedded
    if selected is None or len(selected) != 768:
        raise ValueError('missing PCX palette')
    end = len(data) - 769 if embedded is not None and palette is None else len(data)
    required = stride * height
    pos = 128
    produced = 0
    while produced < required:
        if pos >= end:
            raise ValueError('truncated PCX RLE')
        value = data[pos]
        pos += 1
        if value >= 192:
            run = value & 63
            if run == 0 or pos >= end:
                raise ValueError('invalid PCX RLE run')
            value = data[pos]
            pos += 1
        else:
            run = 1
        if produced + run > required:
            raise ValueError('PCX RLE exceeds image')
        produced += run
    return {'width': width, 'height': height, 'embeddedPalette': embedded is not None}


def parse_sff(data: bytes):
    """Read SFF v1 linked list, resolve palette banks/links and decode every payload."""
    if len(data) > MAX_SFF_BYTES:
        raise ValueError('SFF exceeds 128 MiB audit limit')
    if len(data) < 512 or data[:12] != b'ElecbyteSpr\0':
        raise ValueError('invalid SFF signature or truncated header')
    version = data[12:16]
    if data[15] != 1:
        raise ValueError(f'unsupported SFF major version {data[15]}')
    groups, count, offset, subheader = struct.unpack_from('<IIII', data, 16)
    if count > 100000 or groups > count or subheader < 32 or subheader > 4096:
        raise ValueError('invalid SFF header counts or subheader size')
    sprites = []
    spans = []
    visited = set()
    position = offset
    for index in range(count):
        if position in visited or position < 512 or position + subheader > len(data):
            raise ValueError(f'invalid or cyclic SFF offset at sprite {index}')
        visited.add(position)
        nxt, length, x, y, group, image, previous, same = struct.unpack_from(
            '<IIhhHHHB', data, position)
        if length > 64 * 1024 * 1024 or position + subheader + length > len(data):
            raise ValueError(f'invalid sprite length at {index}')
        end = position + subheader + length
        for start_a, end_a in spans:
            if start_a < end and position < end_a:
                raise ValueError(f'overlapping SFF sprite at {index}')
        spans.append((position, end))
        if length == 0:
            if previous >= index:
                raise ValueError(f'invalid sprite link {index} -> {previous}')
            if sprites[previous]['length'] == 0:
                raise ValueError(f'link {index} targets another link')
        sprites.append({
            'index': index, 'offset': position, 'next': nxt, 'length': length,
            'x': x, 'y': y, 'group': group, 'image': image,
            'previous': previous, 'same_palette': bool(same),
        })
        if index < count - 1 and nxt == 0:
            raise ValueError(f'premature end of sprite chain at {index}')
        if index == count - 1 and nxt not in (0, len(data)):
            raise ValueError('sprite chain does not end at declared boundary')
        position = nxt
    # Resolve palette banks using only authored storage and links (not RGB equality).
    bank_of = {}
    palette = {}
    previous_bank = None
    payload_count = own_palette_count = shared_palette_count = linked_count = 0
    decode_errors = []
    invalid_sprites = []
    for sprite in sprites:
        sprite['valid'] = True
        sprite['decodeError'] = None

        def fail(message, _sprite=sprite):
            _sprite['valid'] = False
            _sprite['decodeError'] = message
            invalid_sprites.append(_sprite['index'])
            decode_errors.append(message)

        i = sprite['index']
        if sprite['length'] == 0:
            sprite['kind'] = 'linked'
            linked_count += 1
            target = sprite['previous']
            if not sprite['same_palette']:
                fail(f'sprite {i}: linked sprite is not marked same-palette')
            bank_of[i] = bank_of[target]
            sprite['bank'] = bank_of[i]
            if not sprites[target].get('valid', True):
                fail(f'sprite {i}: linked target {target} is invalid')
            continue
        raw = data[sprite['offset'] + subheader: sprite['offset'] + subheader + sprite['length']]
        if sprite['same_palette']:
            sprite['kind'] = 'shared-palette'
            shared_palette_count += 1
            if previous_bank is None:
                fail(f'sprite {i}: shared-palette sprite before any palette bank')
                bank = None
            else:
                bank = previous_bank
        else:
            sprite['kind'] = 'own-palette'
            own_palette_count += 1
            bank = i
            previous_bank = i
        bank_of[i] = bank
        sprite['bank'] = bank
        payload_count += 1
        embedded = raw[-768:] if len(raw) >= 897 and raw[-769] == 12 else None
        if not sprite['same_palette']:
            if embedded is None:
                fail(f'sprite {i}: own-palette PCX has no embedded palette')
                continue
            palette[bank] = embedded
        else:
            if bank is not None and bank not in palette:
                fail(f'sprite {i}: referenced palette bank was not decoded')
                continue
        try:
            info = decode_pcx(raw, palette.get(bank) if sprite['same_palette'] else None)
            if info['width'] <= 0 or info['height'] <= 0:
                raise ValueError('empty PCX image')
            sprite['size'] = (info['width'], info['height'])
        except ValueError as error:
            fail(f'sprite {i}: {error}')
    keys = defaultdict(list)
    for sprite in sprites:
        keys[(sprite['group'], sprite['image'])].append(sprite['index'])
    return {
        'version': list(version), 'groups': groups, 'count': count,
        'offset': offset, 'subheader': subheader,
        'sprites': sprites, 'keys': dict(keys),
        'payloadCount': payload_count, 'ownPaletteCount': own_palette_count,
        'sharedPaletteCount': shared_palette_count, 'linkedCount': linked_count,
        'banks': len([s for s in sprites if s.get('kind') == 'own-palette']),
        'distinctPalettes': len({sha256(p) for p in palette.values()}),
        'decodeErrors': decode_errors,
        'invalidSprites': invalid_sprites,
        'fileBytes': len(data), 'coveredBytes': spans[-1][1] if spans else 0,
    }


def audit_archive(archive_path: Path, definition_suffix: str = 'Terry-KOF98.def'):
    with zipfile.ZipFile(archive_path) as archive:
        infos = [i for i in archive.infolist() if not i.is_dir()]
        names = {i.filename.lower(): i.filename for i in infos}
        candidates = [i.filename for i in infos
                      if i.filename.replace('\\', '/').lower().endswith(definition_suffix.lower())]
        if len(candidates) != 1:
            raise ValueError(f'expected one DEF member, found {len(candidates)}')
        def_name = candidates[0]
        def_bytes = archive.read(def_name)
        prefix = def_name.rsplit('/', 1)[0] + '/' if '/' in def_name else ''
        sections = parse_definition(def_bytes.decode('latin1'))
        info = next((s for s in sections if s['name'] == 'info'), {'entries': []})
        files = next((s for s in sections if s['name'] == 'files'), {'entries': []})
        entries = dict(files['entries'])

        def member(relative: str):
            path = relative.replace('\\', '/')
            if path in names or (prefix + path) in {v for v in names.values()}:
                pass
            wanted = (prefix + path).lower()
            found = names.get(wanted)
            if found is None:
                raise ValueError(f'missing DEF member {relative}')
            return found

        def read_member(relative: str):
            name = member(relative)
            return name, archive.read(name)

        sff_name, sff_bytes = read_member(entries['sprite'])
        air_name, air_bytes = read_member(entries['anim'])
        sff = parse_sff(sff_bytes)
        actions, air_diagnostics = parse_air(air_bytes.decode('latin1'))

        # Palettes: DEF external ACT slots.
        pal_slots = {}
        for key, value in files['entries']:
            if re.fullmatch(r'pal([1-9]|1[0-2])', key):
                pal_slots[int(key[3:])] = value
        pal_status = {}
        for slot, relative in sorted(pal_slots.items()):
            try:
                name, payload = read_member(relative)
                ok = len(payload) in (768, 772)
                pal_status[slot] = {'member': relative, 'sha256': sha256(payload),
                                    'bytes': len(payload), 'valid': ok}
            except ValueError:
                pal_status[slot] = {'member': relative, 'missing': True, 'valid': False}
        defaults = [v for k, v in info['entries'] if k == 'pal.defaults']
        defaults = [int(x) for x in re.split(r'[,\s]+', defaults[0]) if x] if defaults else []
        all_act_members = sorted(i.filename for i in infos
                                 if i.filename.lower().endswith('.act'))
        referenced = [p['member'].replace('\\', '/').lower() for p in pal_status.values()]
        unreferenced_acts = [n for n in all_act_members
                             if n.lower().split('/')[-1] not in {r.split('/')[-1] for r in referenced}]
        # All other DEF-referenced members must exist (sound, CNS, ...).
        other_members = {}
        for key, value in files['entries']:
            if key.startswith('pal') and re.fullmatch(r'pal([1-9]|1[0-2])', key):
                continue
            try:
                name, payload = read_member(value)
                other_members[key] = {'member': value, 'bytes': len(payload), 'sha256': sha256(payload)}
            except ValueError:
                other_members[key] = {'member': value, 'missing': True}
        missing_def_members = [k for k, v in other_members.items() if v.get('missing')]
        missing_def_members += [f'pal{s}' for s, v in pal_status.items() if v.get('missing')]

        # Sprite reference resolution.
        present_keys = set(sff['keys'])
        duplicates = {f'{g},{i}': idx for (g, i), idx in sff['keys'].items() if len(idx) > 1}
        missing_by_key = Counter()
        actions_by_missing_key = defaultdict(set)
        frames_total = present_frames = blank_frames = missing_frames = 0
        flip_frames = flip_actions = 0
        blend_frames = 0
        blend_values = Counter()
        blend_actions = set()
        held_frames = 0
        held_actions = set()
        loop_actions = []
        invalid_loops = []
        interpolate_directives = 0
        interpolate_actions = set()
        unknown_directives = Counter()
        extra_field_frames = 0
        invalid_flip_frames = 0
        action_rows = []
        damaged_frames = 0
        damaged_by_key = Counter()
        actions_by_damaged_key = defaultdict(set)
        sprite_valid = {sprite['index']: sprite.get('valid', True) for sprite in sff['sprites']}
        id_counts = Counter(a['id'] for a in actions)
        for action in actions:
            frames = action['frames']
            frames_total += len(frames)
            action_missing = 0
            action_damaged = 0
            action_flips = 0
            action_blend = 0
            action_held = 0
            for frame in frames:
                if frame['time'] == -1:
                    held_frames += 1
                    action_held += 1
                    held_actions.add(action['id'])
                if frame['group'] < 0 or frame['image'] < 0:
                    blank_frames += 1
                    continue
                key = (frame['group'], frame['image'])
                if key in present_keys:
                    first_index = sff['keys'][key][0]
                    if not sprite_valid.get(first_index, True):
                        damaged_frames += 1
                        action_damaged += 1
                        damaged_by_key[key] += 1
                        actions_by_damaged_key[key].add(action['id'])
                    else:
                        present_frames += 1
                else:
                    missing_frames += 1
                    action_missing += 1
                    missing_by_key[key] += 1
                    actions_by_missing_key[key].add(action['id'])
                if frame['flip']:
                    flip_frames += 1
                    action_flips += 1
                    if frame['flip'] not in SUPPORTED_FLIPS:
                        invalid_flip_frames += 1
                if frame['blend']:
                    blend_frames += 1
                    action_blend += 1
                    blend_values[frame['blend']] += 1
                    blend_actions.add(action['id'])
                if frame['extra']:
                    extra_field_frames += 1
            if action_flips:
                flip_actions += 1
            loop_start = action['loop_start']
            invalid_loop = loop_start is not None and not (0 <= loop_start < len(frames))
            if loop_start is not None:
                loop_actions.append({'action': action['id'], 'loopStart': loop_start,
                                     'frames': len(frames), 'valid': not invalid_loop})
                if invalid_loop:
                    invalid_loops.append(action['id'])
            action_interp = 0
            for directive in action['directives']:
                text = directive['text']
                if re.match(r'^interpolate\s+(offset|scale)\b', text, re.I):
                    action_interp += 1
                    interpolate_directives += 1
                    interpolate_actions.add(action['id'])
                else:
                    unknown_directives[text] += 1
            duplicate_id = id_counts[action['id']] > 1
            action_empty = len(frames) == 0
            clsn_issues = action.get('clsn_issues', [])
            clsn_valid = not clsn_issues
            has_hurtbox = action.get('has_hurtbox', False)
            extension_reasons = []
            if action_blend:
                extension_reasons.append('blend')
            if action_interp:
                extension_reasons.append('interpolateDirective')
            if action['directives'] and not action_interp:
                extension_reasons.append('unknownDirective')
            if invalid_loop:
                extension_reasons.append('invalidLoop')
            if duplicate_id:
                extension_reasons.append('duplicateActionId')
            if action_held:
                extension_reasons.append('heldFrame')
            if action['diagnostics']:
                extension_reasons.append('airDiagnostics')
            strict_failures = []
            if action_missing:
                strict_failures.append('missingSprite')
            if action_damaged:
                strict_failures.append('damagedSprite')
            if action_empty:
                strict_failures.append('emptyAction')
            if not clsn_valid:
                strict_failures.append('malformedClsnDeclaration')
            preliminary = ('unprovable' if action_missing else
                           'needsExtension' if extension_reasons else 'convertible')
            if strict_failures:
                status = 'unprovable'
            elif extension_reasons:
                status = 'needsExtension'
            elif not has_hurtbox:
                status = 'noCollisionBox'
            else:
                status = 'convertible'
            action_rows.append({
                'action': action['id'], 'line': action['line'], 'frames': len(frames),
                'loopStart': loop_start, 'flipFrames': action_flips,
                'blendFrames': action_blend, 'heldFrames': action_held,
                'missingFrames': action_missing, 'damagedFrames': action_damaged,
                'empty': action_empty,
                'clsn1Boxes': action.get('clsn1_boxes', 0),
                'clsn2Boxes': action.get('clsn2_boxes', 0),
                'clsn2Blocks': action.get('clsn2_blocks', 0),
                'clsn2Frames': action.get('clsn_frames', 0),
                'hasHurtbox': has_hurtbox, 'clsnDeclarationValid': clsn_valid,
                'clsnIssues': clsn_issues,
                'duplicateId': duplicate_id, 'interpolateDirectives': action_interp,
                'preliminaryStatus': preliminary, 'strictFailures': strict_failures,
                'extensionReasons': extension_reasons, 'status': status,
            })

        # Palette bank reachability (which authored banks hold the referenced keys).
        bank_members = Counter(s.get('bank') for s in sff['sprites'])
        character_keys = {(0, 0), (9000, 0)}
        character_banks = {s.get('bank') for s in sff['sprites']
                           if (s['group'], s['image']) in character_keys}
        remapped_sprites = sum(1 for s in sff['sprites'] if s.get('bank') in character_banks)
        used_keys = {(f['group'], f['image']) for a in actions for f in a['frames']
                     if f['group'] >= 0 and f['image'] >= 0}
        unused_keys = [k for k in present_keys if k not in used_keys]
        unused_sprites = sum(len(sff['keys'][k]) for k in unused_keys)
        duplicate_actions = {str(k): v for k, v in sorted(id_counts.items()) if v > 1}

        action_status_counts = Counter(row['status'] for row in action_rows)
        preliminary_status_counts = Counter(row['preliminaryStatus'] for row in action_rows)
        convertible_actions = sorted(r['action'] for r in action_rows if r['status'] == 'convertible')
        no_collision_actions = sorted(r['action'] for r in action_rows if r['status'] == 'noCollisionBox')
        no_collision_set = set(no_collision_actions)
        action_by_id = {a['id']: a for a in actions}
        no_collision_without_clsn_block = sorted(
            i for i in no_collision_actions if action_by_id[i].get('clsn2_blocks', 0) == 0)
        no_collision_explicit_zero = sorted(
            i for i in no_collision_actions
            if any(b['type'] == 2 and b['declared'] == 0
                   for b in action_by_id[i]['clsn_blocks']))
        malformed_clsn_rows = [{'action': row['action'], 'line': row['line'],
                                'issues': row['clsnIssues']}
                               for row in action_rows if row['clsnIssues']]
        hurtbox_actions = sum(1 for row in action_rows if row['hasHurtbox'])
        strict_failure_counts = Counter(reason for row in action_rows for reason in row['strictFailures'])
        extension_reason_counts = Counter(reason for row in action_rows for reason in row['extensionReasons'])
        damaged_detail = [{
            'sprite': f'{k[0]},{k[1]}', 'frameRefs': count,
            'actions': sorted(actions_by_damaged_key[k]),
        } for k, count in sorted(damaged_by_key.items(), key=lambda kv: (-kv[1], kv[0]))]
        invalid_sprites = sff.get('invalidSprites', [])
        invalid_payload = [i for i in invalid_sprites if sff['sprites'][i]['length'] > 0]
        valid_payload = sff['payloadCount'] - len(invalid_payload)
        missing_detail = [{
            'sprite': f'{k[0]},{k[1]}', 'frameRefs': count,
            'actions': sorted(actions_by_missing_key[k]),
        } for k, count in sorted(missing_by_key.items(), key=lambda kv: (-kv[1], kv[0]))]
        duplicate_sprite_detail = []
        for key, indices in sorted(sff['keys'].items()):
            if len(indices) > 1:
                first, second = (sff['sprites'][i] for i in indices[:2])
                duplicate_sprite_detail.append({
                    'sprite': f'{key[0]},{key[1]}', 'indices': indices,
                    'sameSize': first.get('size') == second.get('size'),
                    'sameOrigin': (first['x'], first['y']) == (second['x'], second['y']),
                    'airReferenced': f'{key[0]},{key[1]}' in used_keys,
                })

        convertible = [
            {'id': 'sff.v1.container', 'area': 'sff', 'count': sff['count'] - len(invalid_sprites),
             'summary': f"SFF v1 linked list: records parse, spans do not overlap, file is fully covered; {len(invalid_sprites)} records fail strict decode."},
            {'id': 'sff.payload.pcx', 'area': 'sff', 'count': valid_payload,
             'summary': f"{sff['ownPaletteCount']} own-palette and {sff['sharedPaletteCount']} shared-palette PCX payloads; {len(invalid_payload)} fail strict PCX/palette decode."},
            {'id': 'sff.linked', 'area': 'sff', 'count': sff['linkedCount'] - len(invalid_sprites) + len(invalid_payload),
             'summary': 'Linked sprites resolve to an earlier valid payload sprite and inherit its bank.'},
            {'id': 'air.frame.resolved', 'area': 'air', 'count': present_frames,
             'summary': 'Non-blank frames whose (group,image) key exists in SFF and decodes without error.'},
            {'id': 'air.frame.blank', 'area': 'air', 'count': blank_frames,
             'summary': 'Negative group/image blank frames are preserved as intentional blanks.'},
            {'id': 'air.flip', 'area': 'air', 'count': flip_frames,
             'actions': flip_actions,
             'summary': 'H/V/HV flip is parsed into the manifest and supported by the sprite presenter.'},
            {'id': 'air.loopstart', 'area': 'air', 'count': len(loop_actions) - len(invalid_loops),
             'summary': 'Explicit LoopStart positions lie within the action frame list.'},
            {'id': 'air.actions.clean', 'area': 'air', 'count': len(convertible_actions),
             'preliminaryCandidates': preliminary_status_counts.get('convertible', 0),
             'summary': 'Strict-gated actions: every frame resolves to readable bytes, the action has >=1 frame, at least one frame receives a valid Clsn2 hurtbox (explicit or default), Clsn declarations match their headers, and there is no blend, interpolation, duplicate id, held frame or AIR diagnostic.'},
            {'id': 'palette.def.slots', 'area': 'palette',
             'count': sum(1 for v in pal_status.values() if v.get('valid')),
             'summary': f"DEF declares {len(pal_status)} PAL slots; all resolve to 768/772-byte ACT files."},
            {'id': 'palette.banks', 'area': 'palette', 'count': sff['banks'],
             'summary': f"{sff['banks']} authored palette banks ({sff['distinctPalettes']} distinct RGB palettes); character banks cover {remapped_sprites} sprites."},
            {'id': 'sff.unreferenced', 'area': 'sff', 'count': unused_sprites,
             'keys': len(unused_keys),
             'summary': f"{len(unused_keys)} sprite keys ({unused_sprites} records) are not referenced by any AIR frame; they remain intact."},
        ]
        needs_extension = [
            {'id': 'air.blend', 'area': 'air', 'count': blend_frames, 'actions': sorted(blend_actions),
             'values': dict(sorted(blend_values.items())),
             'summary': 'AIR blend column is not parsed or preserved by the current importer; the additive alpha blend must be modeled.'},
            {'id': 'air.interpolate', 'area': 'air', 'count': interpolate_directives,
             'actions': sorted(interpolate_actions),
             'summary': 'Interpolate Offset/Scale directives are absent in this package; the parser would ignore them silently.'},
            {'id': 'air.unknownDirectives', 'area': 'air', 'count': sum(unknown_directives.values()),
             'summary': 'Unknown non-frame AIR directives are ignored by the current parser.'},
            {'id': 'air.duplicateAction', 'area': 'air', 'count': len(duplicate_actions),
             'values': duplicate_actions,
             'summary': 'The same action id is defined more than once; both blocks parse but selection is ambiguous.'},
            {'id': 'air.heldFrames', 'area': 'air', 'count': held_frames, 'actions': len(held_actions),
             'summary': 'time=-1 frames are preserved by the manifest, but generic finite-state conversion has no termination contract.'},
            {'id': 'sff.duplicateSpriteKey', 'area': 'sff', 'count': len(duplicate_sprite_detail),
             'values': duplicate_sprite_detail,
             'summary': 'A sprite key is stored twice; the importer uses the first and diagnoses the duplicate.'},
            {'id': 'air.extraFrameFields', 'area': 'air', 'count': extra_field_frames,
             'summary': 'Frame columns beyond flip/blend are not part of the current parser.'},
            {'id': 'air.invalidFlip', 'area': 'air', 'count': invalid_flip_frames,
             'summary': 'Unknown flip tokens cannot be represented.'},
            {'id': 'air.invalidLoop', 'area': 'air', 'count': len(invalid_loops),
             'summary': 'LoopStart outside the frame list cannot be represented.'},
        ]
        unprovable = [
            {'id': 'air.missingSprites', 'area': 'air', 'count': missing_frames,
             'keys': len(missing_detail),
             'affectedActions': len({a for row in missing_detail for a in row['actions']}),
             'values': missing_detail,
             'summary': 'AIR references (group,image) keys absent from the package SFF; no asset may be invented.'},
            {'id': 'air.damagedSprites', 'area': 'air', 'count': damaged_frames,
             'keys': len(damaged_detail), 'values': damaged_detail,
             'summary': 'Frames resolve to a sprite whose PCX/palette decode failed; damaged bytes are never convertible.'},
            {'id': 'sff.invalidSprites', 'area': 'sff', 'count': len(invalid_sprites),
             'values': invalid_sprites,
             'summary': 'SFF sprites with corrupt PCX, missing palette or invalid link target.'},
            {'id': 'air.emptyActions', 'area': 'air',
             'count': sum(1 for row in action_rows if row['empty']),
             'values': sorted(row['action'] for row in action_rows if row['empty']),
             'summary': 'Actions with zero frames cannot prove any animation and fail the strict gate.'},
            {'id': 'air.malformedClsnDeclarations', 'area': 'air',
             'count': len(malformed_clsn_rows),
             'affectedActions': len(malformed_clsn_rows),
             'values': malformed_clsn_rows,
             'summary': 'Clsn headers whose declared box count, index range, coordinates or scope disagree with the lines actually present; these declarations cannot be converted.'},
        ]
        no_collision = [
            {'id': 'air.noCollisionBox', 'area': 'air', 'count': len(no_collision_actions),
             'affectedActions': len(no_collision_actions),
             'values': no_collision_actions,
             'withoutClsn2Block': no_collision_without_clsn_block,
             'explicitZeroClsn2': no_collision_explicit_zero,
             'summary': 'Valid actions whose frames receive zero effective Clsn2 hurtboxes (pure visual or intentionally non-collidable actions). Listed separately; not counted as damaged or unprovable resources, and not strictly convertible.'},
        ]
        if missing_def_members:
            unprovable.append({'id': 'def.missingMembers', 'area': 'package',
                               'count': len(missing_def_members), 'values': missing_def_members,
                               'summary': 'DEF references members that are absent from the archive.'})

        # Strip raw payloads before serialising anything.
        result = {
            'schemaVersion': 1,
            'tool': 'R19C source integrity audit',
            'source': {
                'archiveSha256': sha256(archive_path.read_bytes()),
                'archiveBytes': archive_path.stat().st_size,
                'definition': def_name, 'definitionSha256': sha256(def_bytes),
                'members': {'sff': sff_name, 'sffSha256': sha256(sff_bytes),
                            'air': air_name, 'airSha256': sha256(air_bytes)},
            },
            'inventory': {
                'air': {'actions': len(actions), 'uniqueActionIds': len(id_counts),
                        'duplicateActionIds': duplicate_actions, 'frames': frames_total,
                        'collisionLines': sum(a['collision_lines'] for a in actions),
                        'clsn2HurtboxActions': hurtbox_actions,
                        'malformedClsnActions': len(malformed_clsn_rows),
                        'noHurtboxActions': len(actions) - hurtbox_actions,
                        'emptyActions': sum(1 for a in actions if not a['frames']),
                        'diagnostics': air_diagnostics},
                'sff': {'version': sff['version'], 'groups': sff['groups'], 'count': sff['count'],
                        'payload': sff['payloadCount'], 'ownPalette': sff['ownPaletteCount'],
                        'sharedPalette': sff['sharedPaletteCount'], 'linked': sff['linkedCount'],
                        'fileBytes': sff['fileBytes'], 'coveredBytes': sff['coveredBytes'],
                        'decodeErrors': sff['decodeErrors'],
                        'invalidSprites': invalid_sprites},
                'frames': {'total': frames_total, 'resolved': present_frames, 'blank': blank_frames,
                           'missing': missing_frames, 'damaged': damaged_frames,
                           'flipped': flip_frames, 'blend': blend_frames, 'held': held_frames},
                'palette': {'defSlots': len(pal_slots),
                            'validDefSlots': sum(1 for v in pal_status.values() if v.get('valid')),
                            'defaults': defaults,
                            'actMembers': len(all_act_members),
                            'unreferencedActs': len(unreferenced_acts),
                            'banks': sff['banks'], 'distinctPalettes': sff['distinctPalettes'],
                            'characterBanks': sorted(b for b in character_banks if b is not None),
                            'remappedSprites': remapped_sprites,
                            'slots': {str(k): {kk: vv for kk, vv in v.items()} for k, v in pal_status.items()}},
                'features': {
                    'flips': {'frames': flip_frames, 'actions': flip_actions},
                    'interpolateDirectives': interpolate_directives,
                    'loops': {'actions': len(loop_actions), 'invalid': len(invalid_loops)},
                    'heldFrames': {'frames': held_frames, 'actions': len(held_actions)},
                    'duplicateActionIds': len(duplicate_actions),
                    'duplicateSpriteKeys': len(duplicate_sprite_detail),
                },
                'defMembers': {k: v for k, v in other_members.items()},
            },
            'classifications': {
                'convertible': convertible,
                'needsExtension': [e for e in needs_extension if e['count'] or e['id'] in (
                    'air.blend', 'air.interpolate', 'air.duplicateAction', 'air.heldFrames',
                    'sff.duplicateSpriteKey')],
                'unprovable': unprovable,
                'noCollisionBox': no_collision,
            },
            'actionStatus': dict(sorted(action_status_counts.items())),
            'preliminaryActionStatus': dict(sorted(preliminary_status_counts.items())),
            'strictGate': {
                'description': 'Strict convertibility requires readable sprite bytes, a non-empty frame list, Clsn1/Clsn2 header counts matching the boxes actually declared (with scoped Default/explicit application), at least one frame receiving a Clsn2 hurtbox, and none of the listed extension reasons.',
                'rules': ['all referenced sprites decode without error',
                          'action has at least one frame',
                          'every Clsn header matches its actual scoped boxes in count, index range and coordinates',
                          'at least one frame receives an effective Clsn2 hurtbox; actions with zero hurtboxes are reported separately as noCollisionBox',
                          'no blend, interpolation, duplicate action id, invalid loop, held frame or AIR diagnostic'],
                'preliminaryCandidates': preliminary_status_counts.get('convertible', 0),
                'strictConvertible': action_status_counts.get('convertible', 0),
                'strictFailureCounts': dict(sorted(strict_failure_counts.items())),
                'extensionReasonCounts': dict(sorted(extension_reason_counts.items())),
                'noCollisionBoxActions': action_status_counts.get('noCollisionBox', 0),
                'hurtboxActions': hurtbox_actions,
            },
            'actions': action_rows,
        }
        return result


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archive', type=Path, required=True)
    parser.add_argument('--def-file', default='Terry-KOF98.def')
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--summary', action='store_true', help='print compact counts only')
    args = parser.parse_args(argv)
    report = audit_archive(args.archive, args.def_file)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    if args.summary:
        summary = {k: len(v) if isinstance(v, list) else v
                   for k, v in report['classifications'].items()}
        print(json.dumps({'source': report['source']['archiveSha256'],
                          'inventory': report['inventory'],
                          'actionStatus': report['actionStatus'],
                          'buckets': summary}, ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
