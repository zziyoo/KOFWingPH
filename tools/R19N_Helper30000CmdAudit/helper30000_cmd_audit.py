#!/usr/bin/env python3
"""Read-only, desensitized CMD structure audit tied to helper 30000 var(59).

The tool reads the authorized original archive locally, extracts only metadata
needed for the R19N audit, and writes an opaque-reference JSON report:
  * var(59) write conditions in State 30000,
  * every command definition named by those conditions (opaque cmd_NN IDs),
  * parsed step/key structure, flags, timing, buffer parameters,
  * same-name multi-definition groups and Mugen-compatibility transforms.

Raw command names, raw command strings, source text, archive paths and assets
are never emitted.  Run from the repository root:
  python -B tools/R19N_Helper30000CmdAudit/helper30000_cmd_audit.py \
      --archive <authorized.zip> --out docs/r19n/helper30000-cmd-corpus-evidence.json
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
import zipfile
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
for rel in ('tools/MugenImporter', 'tools/R19C_NativeStandingAudit', 'tools/R19C_IdentityAudit'):
    path = str(ROOT / rel)
    if path not in sys.path:
        sys.path.insert(0, path)

from mugen_importer.expressions import parse_expression  # noqa: E402
import native_standing_audit as sa  # noqa: E402
import identity_audit as ia  # noqa: E402

EXPECTED_ARCHIVE_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
TARGET_STATE = 30000
TARGET_VAR = 59

# CommandKey order mirrors the pinned engine's input.go enum.
COMMAND_KEYS = [
    'CK_U', 'CK_D', 'CK_B', 'CK_F', 'CK_L', 'CK_R',
    'CK_UB', 'CK_UF', 'CK_DB', 'CK_DF', 'CK_UL', 'CK_UR', 'CK_DL', 'CK_DR',
    'CK_N',
    'CK_a', 'CK_b', 'CK_c', 'CK_x', 'CK_y', 'CK_z', 'CK_s', 'CK_d', 'CK_w', 'CK_m',
]
DIRECTION_KEYS = set(COMMAND_KEYS[:15])
BUTTON_KEYS = set(COMMAND_KEYS[15:])
DIRECTION_LETTERS = set('UDBFLRN')
BUTTON_LETTERS = set('abcxyzsdwm')
BUTTON_ORDER = 'xyzabcsdwm'
DIAGONALS = {'UB', 'UF', 'DB', 'DF', 'UL', 'UR', 'DL', 'DR'}

# Engine input layout after InputUpdate converts the 14 local-input booleans.
KEY_MAPPING = {}
for name, slot, field, component in [
    ('CK_U', 0, 'Ub', 'U'), ('CK_D', 1, 'Db', 'D'),
    ('CK_L', 2, 'Lb', 'L'), ('CK_R', 3, 'Rb', 'R'),
    ('CK_a', 4, 'ab', 'a'), ('CK_b', 5, 'bb', 'b'), ('CK_c', 6, 'cb', 'c'),
    ('CK_x', 7, 'xb', 'x'), ('CK_y', 8, 'yb', 'y'), ('CK_z', 9, 'zb', 'z'),
    ('CK_s', 10, 'sb', 's'), ('CK_d', 11, 'db', 'd'), ('CK_w', 12, 'wb', 'w'),
    ('CK_m', 13, 'mb', 'm'),
]:
    KEY_MAPPING[name] = {
        'inputSlot': f'buttons[{slot}]', 'bufferField': field,
        'components': [component], 'physicalAlias': component,
    }
for name, comp in [
    ('CK_B', ['CK_L']), ('CK_F', ['CK_R']),
    ('CK_UB', ['CK_U', 'CK_L']), ('CK_UF', ['CK_U', 'CK_R']),
    ('CK_DB', ['CK_D', 'CK_L']), ('CK_DF', ['CK_D', 'CK_R']),
    ('CK_UL', ['CK_U', 'CK_L']), ('CK_UR', ['CK_U', 'CK_R']),
    ('CK_DL', ['CK_D', 'CK_L']), ('CK_DR', ['CK_D', 'CK_R']),
    ('CK_N', []),
]:
    base = name[3:]
    if base in ('B', 'F'):
        KEY_MAPPING[name] = {
            'inputSlot': 'buttons[2]' if base == 'B' else 'buttons[3]',
            'bufferField': 'Bb' if base == 'B' else 'Fb',
            'components': comp, 'physicalAlias': 'L' if base == 'B' else 'R',
        }
    else:
        KEY_MAPPING[name] = {
            'inputSlot': None, 'bufferField': None,
            'components': comp, 'physicalAlias': base.lower(),
            'derivedFrom': comp,
        }


def sha256_bytes(raw: bytes) -> str:
    return hashlib.sha256(raw).hexdigest()


def int_or_default(text, default=0):
    if text is None:
        return default
    s = str(text).strip()
    if re.fullmatch(r'[+\-]?\d+', s):
        return int(s)
    return default


# ---- Engine-compatible INI/CMD parsing (metadata only) ----

def section_header_name(raw_line):
    """Mirror SectionName(SplitAndTrim line). Returns (name, subname) or None."""
    line = raw_line.strip()
    if not line.startswith('['):
        return None
    line = line.split(';', 1)[0].strip()
    if not line.endswith(']'):
        return None
    inner = line[1:line.find(']')]
    if ' ' in inner:
        pos = inner.index(' ')
        name = inner[:pos + 1].lower()
        sub = inner[pos + 1:]
    else:
        name = inner.lower()
        sub = ''
    return name, sub


def parse_ini_sections(text):
    lines = [line.strip() for line in text.split('\n')]
    sections = []
    current = None
    for line_no, line in enumerate(lines, 1):
        header = section_header_name(line)
        if header is not None:
            current = {'name': header[0], 'sub': header[1], 'line': line_no,
                       'entries': [], 'duplicateKeys': 0}
            sections.append(current)
            continue
        if current is None:
            continue
        code = line.split(';', 1)[0].strip()
        if not code:
            continue
        idx = min([p for p in (code.find('='), code.find(' '), code.find('\t')) if p > 0] or [-1])
        if idx <= 0:
            continue
        key = code[:idx].lower()
        eq = code.find('=')
        value = code[eq + 1:].strip() if eq >= 0 else ''
        if any(k == key for k, _v in current['entries']):
            current['duplicateKeys'] += 1
        else:
            current['entries'].append((key, value))
    return sections


def unquote_text(value):
    if value is None:
        raise ValueError('missing quoted text field')
    if len(value) >= 2 and value[0] == '"' and value[-1] == '"':
        return value[1:-1]
    raise ValueError('string not enclosed in quotes')


def first_value(entries):
    out = {}
    for key, value in entries:
        out.setdefault(key, value)
    return out


def parse_remap(entries):
    raw = first_value(entries)
    mapping = {ch: f'CK_{ch}' for ch in BUTTON_ORDER}
    declared = {}
    for ch in BUTTON_ORDER:
        if ch in raw and raw[ch].strip().lower() in BUTTON_LETTERS:
            mapping[ch] = 'CK_' + raw[ch].strip().lower()
            declared[ch] = raw[ch].strip().lower()
    return mapping, declared


def parse_defaults(entries):
    raw = first_value(entries)
    defaults = {
        'time': 15, 'stepTimeRaw': -1, 'stepTimeEffective': None,
        'autoGreater': True, 'bufferTime': 1,
        'bufferHitpause': True, 'bufferPauseend': True, 'bufferShared': True,
    }
    explicit = []
    if 'command.time' in raw and raw['command.time'] != '':
        defaults['time'] = int_or_default(raw['command.time'], 0)
        explicit.append('command.time')
    if 'command.steptime' in raw and raw['command.steptime'] != '':
        defaults['stepTimeRaw'] = int_or_default(raw['command.steptime'], 0)
        explicit.append('command.steptime')
    if 'command.autogreater' in raw and raw['command.autogreater'] != '':
        defaults['autoGreater'] = int_or_default(raw['command.autogreater'], 0) != 0
        explicit.append('command.autogreater')
    if 'command.buffer.time' in raw and raw['command.buffer.time'] != '':
        defaults['bufferTime'] = max(1, int_or_default(raw['command.buffer.time'], 0))
        explicit.append('command.buffer.time')
    for field, key in [('bufferHitpause', 'command.buffer.hitpause'),
                       ('bufferPauseend', 'command.buffer.pauseend'),
                       ('bufferShared', 'command.buffer.shared')]:
        if key in raw and raw[key] != '':
            defaults[field] = int_or_default(raw[key], 0) != 0
            explicit.append(key)
    defaults['stepTimeEffective'] = (defaults['time'] if defaults['stepTimeRaw'] <= 0
                                     else defaults['stepTimeRaw'])
    defaults['explicitFields'] = explicit
    return defaults


# ---- Engine-compatible command symbol parser (mirrors input.go) ----

def parse_step_key_piece(piece, remap):
    s = piece.strip()
    slash = tilde = dollar = star = False
    chargetime = 0
    greater_marks = []
    while s:
        ch = s[0]
        if ch == '>':
            if greater_marks:
                raise ValueError("Duplicate '>' symbol found")
            greater_marks.append(True)
            s = s[1:].lstrip()
        elif ch == '~':
            if tilde:
                raise ValueError("Duplicate '~' symbol found")
            tilde = True
            s = s[1:].lstrip()
            m = re.match(r'(\d+)', s)
            if m:
                n = int(m.group(1))
                if n > 0:
                    chargetime = n
                s = s[len(m.group(1)):].lstrip()
        elif ch == '/':
            if slash:
                raise ValueError("Duplicate '/' symbol found")
            slash = True
            s = s[1:].lstrip()
            m = re.match(r'(\d+)', s)
            if m:
                n = int(m.group(1))
                if n > 0:
                    chargetime = n
                s = s[len(m.group(1)):].lstrip()
        elif ch == '$':
            if dollar:
                raise ValueError("Duplicate '$' symbol found")
            if star:
                raise ValueError("'$' and '*' symbols cannot be used together")
            dollar = True
            s = s[1:].lstrip()
        elif ch == '*':
            if star:
                raise ValueError("Duplicate '*' symbol found")
            if dollar:
                raise ValueError("'$' and '*' symbols cannot be used together")
            star = True
            s = s[1:].lstrip()
        else:
            break
    if not s:
        raise ValueError('No keys found in command step')
    ch = s[0]
    raw_token = None
    if ch in DIRECTION_LETTERS:
        key = 'CK_' + ch
        if ch in 'UD' and len(s) > 1 and s[1] in 'BFLR':
            key = 'CK_' + ch + s[1]
            raw_token = ch + s[1]
            s = s[2:]
        else:
            raw_token = ch
            s = s[1:]
        mapped = key
        remapped = False
    elif ch in BUTTON_LETTERS:
        raw_token = ch
        mapped = remap.get(ch, 'CK_' + ch)
        s = s[1:]
        remapped = mapped != 'CK_' + ch
        key = mapped
    else:
        raise ValueError(f"Invalid symbol '{ch}' found")
    s = s.lstrip()
    if s:
        # The engine parses a part per '+' chunk; a second key without '+' is invalid.
        if any(c in DIRECTION_LETTERS or c in BUTTON_LETTERS for c in s.lstrip('>~/$*0123456789 ')):
            raise ValueError('Multiple keys found without + separator')
        raise ValueError('Trailing command symbols')
    return {
        'key': key, 'tokenKind': 'button' if raw_token in BUTTON_LETTERS else 'direction',
        'remapped': remapped,
        'slash': slash, 'tilde': tilde, 'dollar': dollar, 'star': star,
        'chargeTime': chargetime,
    }


def is_direction_press(k):
    return (not k['tilde']) and k['key'] in DIRECTION_KEYS


def is_direction_release(k):
    return k['tilde'] and k['key'] in DIRECTION_KEYS


def is_button_press(k):
    return (not k['tilde']) and k['key'] in BUTTON_KEYS


def is_button_release(k):
    return k['tilde'] and k['key'] in BUTTON_KEYS


def is_single_direction(step):
    return len(step['keys']) == 1 and (is_direction_press(step['keys'][0]) or is_direction_release(step['keys'][0]))


def equal_steps(a, b):
    if a['greater'] != b['greater'] or len(a['keys']) != len(b['keys']):
        return False
    for ka, kb in zip(a['keys'], b['keys']):
        if any(ka[f] != kb[f] for f in ('key', 'slash', 'tilde', 'dollar', 'star', 'chargeTime')):
            return False
    return True


def is_dir_to_button(first, second):
    if any(k['slash'] for k in second['keys']):
        return False
    if any(is_button_press(k) or is_button_release(k) for k in first['keys']):
        return False
    for k in first['keys']:
        for n in second['keys']:
            if k['key'] == n['key']:
                return False
    if any(is_button_press(k) for k in second['keys']):
        return True
    for k in first['keys']:
        if is_direction_release(k):
            if any(not is_direction_release(n) for n in second['keys']):
                return True
    return False


def auto_greater_expand(steps):
    if len(steps) < 2:
        return steps
    need = any(is_single_direction(steps[i - 1]) and is_single_direction(steps[i])
               and equal_steps(steps[i - 1], steps[i]) for i in range(1, len(steps)))
    if not need:
        return steps
    new_steps = [steps[0]]
    for i in range(1, len(steps)):
        prev, curr = steps[i - 1], steps[i]
        if is_single_direction(prev) and is_single_direction(curr) and equal_steps(prev, curr):
            first_key = dict(curr['keys'][0])
            first_key['tilde'] = not first_key['tilde']
            first_key['slash'] = False
            first_key['chargeTime'] = 0
            new_steps.append({'greater': True, 'orLogic': False, 'keys': [first_key]})
            new_steps.append({'greater': True, 'orLogic': False, 'keys': [dict(k) for k in curr['keys']]})
        else:
            new_steps.append(curr)
    return new_steps


def parse_command_string(cmdstr, remap, autogreater):
    if cmdstr.strip() == '':
        return [], []
    steps = []
    errors = []
    for idx, raw_step in enumerate(cmdstr.split(',')):
        stepkeys = raw_step.strip()
        if idx > 0 and len(stepkeys) == 0:
            errors.append('Empty command step found')
            continue
        if '+' in stepkeys and '|' in stepkeys:
            errors.append("Cannot use both '+' and '|' in the same command step")
            continue
        if '|' in stepkeys:
            or_logic = True
            parts = stepkeys.split('|')
        else:
            or_logic = False
            parts = stepkeys.split('+')
        keys = []
        greater = False
        for part in parts:
            part = part.strip()
            if not part:
                errors.append("Unexpected '+' with no key")
                continue
            try:
                key = parse_step_key_piece(part, remap)
            except ValueError as exc:
                errors.append(str(exc))
                continue
            keys.append(key)
        # 'greater' prefix is stored on the step by the engine; a per-part marker is equivalent.
        if part_has_greater(parts):
            greater = True
        steps.append({'greater': greater, 'orLogic': or_logic, 'keys': keys})
    if autogreater:
        steps = auto_greater_expand(steps)
    loop_order = []
    i = len(steps) - 1
    while i >= 0:
        if i > 0 and is_dir_to_button(steps[i - 1], steps[i]):
            start = i - 1
            end = i
            while start > 0 and is_dir_to_button(steps[start - 1], steps[start]):
                start -= 1
            loop_order.extend(range(start, end + 1))
            i = start - 1
        else:
            loop_order.append(i)
            i -= 1
    return steps, {'loopOrder': loop_order, 'errors': errors}


def part_has_greater(parts):
    # In the engine the '>' flag belongs to CommandStep; any chunk with '>' sets it.
    return any(p.strip().startswith('>') for p in parts)


def apply_backward_compat(steps, maxbuftime):
    slash_changed = 0
    propagated_keys = 0
    for step in steps:
        if step['orLogic']:
            continue
        has_slash = any(k['slash'] for k in step['keys'])
        if has_slash:
            for key in step['keys']:
                if not key['slash']:
                    key['slash'] = True
                    slash_changed += 1
                    propagated_keys += 1
    hold_only = bool(steps) and all(k['slash'] for step in steps for k in step['keys'])
    forced = False
    if hold_only and maxbuftime != 1:
        maxbuftime = 1
        forced = True
    return maxbuftime, {
        'slashPropagatedKeys': slash_changed,
        'slashChanged': slash_changed > 0,
        'holdOnlyAfterPropagation': hold_only,
        'bufferForcedToOne': forced,
    }


def key_semantics(key, step):
    if key['slash']:
        behavior = 'hold'
    elif key['tilde']:
        behavior = 'release'
    else:
        behavior = 'press'
    modifiers = []
    if key['dollar']:
        modifiers.append('dollar_conflict_override')
    if key['star']:
        modifiers.append('star_conflict_relaxed')
    if key['chargeTime'] > 1:
        modifiers.append('charge_min_%d' % key['chargeTime'])
    out = {
        'behavior': behavior,
        'modifiers': modifiers,
        'chargeRequired': key['chargeTime'] > 1,
        'chargeTime': key['chargeTime'],
        'mappedKey': key['key'],
        'remapped': key['remapped'],
        'mapping': KEY_MAPPING.get(key['key']),
        'flags': {f: key[f] for f in ('slash', 'tilde', 'dollar', 'star')},
    }
    return out


def step_logic(step):
    if len(step['keys']) <= 1:
        return 'single-key'
    return 'OR' if step['orLogic'] else 'AND'


# ---- Trigger AST handling (sanitized) ----

def collect_command_refs(node, out):
    if not isinstance(node, dict):
        return
    kind = node.get('kind')
    args = node.get('args') or []
    if kind == 'binary' and node.get('value') == '=' and len(args) == 2:
        left, right = args
        if left.get('kind') == 'symbol' and str(left.get('value')).lower() == 'command':
            if right.get('kind') == 'string':
                out.append(str(right.get('value')))
        elif right.get('kind') == 'symbol' and str(right.get('value')).lower() == 'command':
            if left.get('kind') == 'string':
                out.append(str(left.get('value')))
    if kind == 'call' and str(node.get('value')).lower() == 'command' and args:
        if args[0].get('kind') == 'string':
            out.append(str(args[0]['value']))
    for arg in args:
        collect_command_refs(arg, out)


def round_state_gate(node, out):
    if not isinstance(node, dict):
        return
    args = node.get('args') or []
    if (node.get('kind') == 'binary' and node.get('value') == '='
            and len(args) == 2 and args[0].get('kind') == 'symbol'
            and str(args[0].get('value')).lower() == 'roundstate'):
        vals = []
        for side in args:
            if side.get('kind') == 'number':
                vals.append(int(float(side.get('value'))))
        if vals:
            out.append(vals[0])
    for arg in args:
        round_state_gate(arg, out)


def boolean_operator_set(node, out=None):
    if out is None:
        out = set()
    if not isinstance(node, dict):
        return out
    if node.get('kind') == 'binary' and str(node.get('value')) in ('&&', '||'):
        out.add(str(node.get('value')))
    for arg in node.get('args') or []:
        boolean_operator_set(arg, out)
    return out


def branch_logic(refs, doc):
    if not refs:
        return 'none'
    if len(refs) == 1:
        return 'single'
    ops = boolean_operator_set(doc)
    if '&&' in ops and '||' in ops:
        return 'MIXED'
    if ops == {'||'}:
        return 'OR'
    if ops == {'&&'}:
        return 'AND'
    return 'single'


def render_redacted(node, cmd_ref_by_name=None):
    if not isinstance(node, dict):
        return '?'
    kind = node.get('kind')
    args = node.get('args') or []
    if kind == 'number':
        return str(node.get('value'))
    if kind == 'string':
        if cmd_ref_by_name is not None:
            return cmd_ref_by_name.get(str(node.get('value')), '<str>')
        return '<str>'
    if kind == 'symbol':
        return str(node.get('value')).lower()
    if kind == 'call':
        fn = str(node.get('value')).lower()
        return fn + '(' + ','.join(render_redacted(a) for a in args) + ')'
    if kind == 'redirect':
        return render_redacted(args[0]) + ' -> ' + render_redacted(args[1]) if len(args) >= 2 else 'redirect()'
    if kind == 'unary':
        return '(' + str(node.get('value')) + ' ' + ' '.join(render_redacted(a) for a in args) + ')'
    if kind == 'binary':
        if (node.get('value') == '=' and len(args) == 2
                and args[0].get('kind') == 'symbol'
                and str(args[0].get('value')).lower() == 'command'
                and args[1].get('kind') == 'string' and cmd_ref_by_name is not None):
            return 'command = ' + cmd_ref_by_name.get(str(args[1].get('value')), '<str>')
        return '(' + (' ' + str(node.get('value')) + ' ').join(render_redacted(a) for a in args) + ')'
    if kind == 'legacy-animelem':
        return 'animelem(' + ','.join(render_redacted(a) for a in args) + ')'
    if 'value' in node:
        return str(kind) + '(' + str(node.get('value')) + ':' + ','.join(render_redacted(a) for a in args) + ')'
    return str(kind) + '(' + ','.join(render_redacted(a) for a in args) + ')'


def summarize_write(ctl, cmd_order, cmd_ref_by_name):
    entries = ctl['entries']
    branches = []
    parsed_by_field = []
    for key, value in entries:
        lk = key.lower()
        if lk == 'triggerall' or re.fullmatch(r'trigger\d+', lk):
            doc = parse_expression(value).document()
            refs = []
            collect_command_refs(doc, refs)
            parsed_by_field.append((lk, doc, refs))
    trigger_all = [x for x in parsed_by_field if x[0] == 'triggerall']
    branch_rows = []
    for field, doc, refs in parsed_by_field:
        if field == 'triggerall':
            continue
        gates = []
        round_state_gate(doc, gates)
        ref_ids = [cmd_ref_by_name[name] for name in refs]
        branch_rows.append({
            'field': field,
            'commandRefs': ref_ids,
            'commandRefCount': len(ref_ids),
            'logic': branch_logic(ref_ids, doc),
            'roundStateGate': sorted(set(gates)) if gates else None,
            'redactedCondition': render_redacted(doc, cmd_ref_by_name),
        })
    guard = None
    if trigger_all:
        guard = ' && '.join(render_redacted(doc, cmd_ref_by_name) for _, doc, _ in trigger_all)
    all_refs = []
    for _, _, refs in parsed_by_field:
        all_refs.extend(refs)
    return {
        'varWrite': int(dict(entries).get('var(%d)' % TARGET_VAR)),
        'file': ctl['file'],
        'state': ctl['state'],
        'line': ctl['line'],
        'controller': dict(entries).get('type', '').lower(),
        'ignoreHitpause': dict(entries).get('ignorehitpause'),
        'triggerAllGuard': guard,
        'branches': branch_rows,
        'branchCount': len(branch_rows),
        'commandOccurrences': len(all_refs),
        'commandRefsInOrder': [cmd_ref_by_name[name] for name in all_refs],
    }, all_refs


def parse_cmd_file(text):
    sections = parse_ini_sections(text)
    remap_section = next((s for s in sections if s['name'] == 'remap'), None)
    defaults_section = next((s for s in sections if s['name'] == 'defaults'), None)
    remap, declared_remap = (parse_remap(remap_section['entries']) if remap_section
                             else ({ch: f'CK_{ch}' for ch in BUTTON_LETTERS}, {}))
    defaults = (parse_defaults(defaults_section['entries']) if defaults_section
                else parse_defaults([]))
    command_sections = [s for s in sections if s['name'].startswith('command')]
    return sections, remap, declared_remap, remap_section, defaults, defaults_section, command_sections


def build_definition(section, remap, defaults, dest, compat_mode):
    raw = first_value(section['entries'])
    name = unquote_text(raw.get('name'))
    cmdstr = raw.get('command', '')
    explicit = []
    maxtime = defaults['time']
    if 'time' in raw and raw['time'] != '':
        maxtime = int_or_default(raw['time'], 0)
        explicit.append('time')
    steptime = defaults['stepTimeRaw']
    if 'steptime' in raw and raw['steptime'] != '':
        steptime = int_or_default(raw['steptime'], 0)
        explicit.append('steptime')
    if steptime <= 0:
        steptime = maxtime
    autogreater = defaults['autoGreater']
    if 'autogreater' in raw and raw['autogreater'] != '':
        autogreater = int_or_default(raw['autogreater'], 0) != 0
        explicit.append('autogreater')
    buftime = defaults['bufferTime']
    if 'buffer.time' in raw and raw['buffer.time'] != '':
        buftime = max(1, int_or_default(raw['buffer.time'], 0))
        explicit.append('buffer.time')
    flags = {}
    for field, key in [('bufferHitpause', 'buffer.hitpause'),
                       ('bufferPauseend', 'buffer.pauseend'),
                       ('bufferShared', 'buffer.shared')]:
        value = defaults[field]
        if key in raw and raw[key] != '':
            value = int_or_default(raw[key], 0) != 0
            explicit.append(key)
        flags[field] = value

    steps, parse_info = parse_command_string(cmdstr, remap, autogreater)
    compat_info = {'modeApplied': compat_mode, 'slashPropagatedKeys': 0,
                   'slashChanged': False, 'holdOnlyAfterPropagation': False,
                   'bufferForcedToOne': False}
    if compat_mode:
        buftime, compat_info = apply_backward_compat(steps, buftime)
        compat_info['modeApplied'] = True

    out_steps = []
    for idx, step in enumerate(steps):
        out_keys = []
        for key in step['keys']:
            out_keys.append(key_semantics(key, step))
        out_steps.append({
            'index': idx, 'keyCount': len(step['keys']),
            'logic': step_logic(step), 'greater': step['greater'],
            'keys': out_keys,
        })
    behaviors = Counter()
    for st in out_steps:
        for k in st['keys']:
            behaviors[k['behavior']] += 1
    timing_class = ('press_single_step' if len(out_steps) == 1 and set(behaviors) == {'press'}
                    else 'hold_single_step' if len(out_steps) == 1 and set(behaviors) == {'hold'}
                    else 'release_single_step' if len(out_steps) == 1 and set(behaviors) == {'release'}
                    else 'multi_step')
    dest.append({
        'defRef': dest.def_prefix + '.def%02d' % (len(dest) + 1),
        'file': dest.file_label,
        'sectionLine': section['line'],
        'parameters': {
            'time': maxtime, 'stepTime': steptime, 'bufferTime': buftime,
            'autoGreater': autogreater,
            'bufferHitpause': flags['bufferHitpause'],
            'bufferPauseend': flags['bufferPauseend'],
            'bufferShared': flags['bufferShared'],
            'explicitFields': explicit,
        },
        'compatibility': compat_info,
        'stepCount': len(out_steps),
        'steps': out_steps,
        'loopOrder': parse_info['loopOrder'],
        'parseErrors': parse_info['errors'],
        'timingClass': timing_class,
        'behaviorCounts': dict(behaviors),
    })


class DefList(list):
    def __init__(self, prefix, file_label):
        super().__init__()
        self.def_prefix = prefix
        self.file_label = file_label


def audit(archive: Path):
    raw = archive.read_bytes()
    digest = sha256_bytes(raw)
    if digest != EXPECTED_ARCHIVE_SHA256:
        raise ValueError('unexpected archive SHA-256')
    with zipfile.ZipFile(archive) as zf:
        members = {n: zf.read(n) for n in zf.namelist() if not n.endswith('/')}
    names = set(members)
    def_member = next((n for n in sorted(names)
                       if n.rsplit('/', 1)[-1].lower() == 'terry-kof98.def'), None)
    if def_member is None:
        raise ValueError('missing DEF member')
    def_text = members[def_member].decode('cp932', errors='replace')
    def_sections = parse_ini_sections(def_text)
    def_map = {s['name'].strip(): first_value(s['entries']) for s in def_sections}
    info = def_map.get('info', {})
    files = def_map.get('files', {})
    cmd_ref = files.get('cmd', '')
    cmd_member = next((n for n in sorted(names)
                       if n.rsplit('/', 1)[-1].lower() == cmd_ref.replace('\\', '/').rsplit('/', 1)[-1].lower()), None)
    if cmd_member is None:
        raise ValueError('missing CMD member')
    cmd_text = members[cmd_member].decode('cp932', errors='replace')
    sections, remap, declared_remap, remap_section, defaults, defaults_section, command_sections = parse_cmd_file(cmd_text)

    # Resolve State 30000 var(59) write controllers via existing read-only parsers.
    def_sections_sa = sa.parse_def(sa.decode_names(members[def_member]))
    resolved = sa.ordered_state_files(def_sections_sa, def_member, members.keys() & names)
    ctls = ia.parse_def_files(members, resolved)
    writes = [c for c in ctls if c['state'] == TARGET_STATE
              and first_value(c['entries']).get('var(%d)' % TARGET_VAR) in ('-1', '1')]
    writes.sort(key=lambda c: c['line'])

    mugen_raw = info.get('mugenversion', '1.0')
    try:
        mugenver = float(mugen_raw)
    except ValueError:
        mugenver = 1.0
    ikemen_declared = 'ikemenversion' in {k.lower() for k in info}
    ikemenver = info.get('ikemenversion', '') if ikemen_declared else ''
    # Compatibility transform is keyed on ikemenver == 0.0; MugenVersion 1.0 is metadata only.
    compat_mode = (not ikemen_declared) or ikemenver.strip() in ('', '0', '0.0', '0.00')

    # Build opaque refs in order of first appearance in write conditions.
    cmd_ref_by_name = {}
    write_docs = []
    all_occurrences = Counter()
    all_ref_occurrences = []
    raw_writes = []
    for ctl in writes:
        raw_writes.append(ctl)
    # First pass to create deterministic opaque refs.
    tmp_placeholder = {name: '?' for name in []}
    temp_refs_per_write = []
    for ctl in raw_writes:
        refs_by_branch = []
        for key, value in ctl['entries']:
            lk = key.lower()
            if lk == 'triggerall' or re.fullmatch(r'trigger\d+', lk):
                doc = parse_expression(value).document()
                refs = []
                collect_command_refs(doc, refs)
                refs_by_branch.extend(refs)
        temp_refs_per_write.append(refs_by_branch)
        for name in refs_by_branch:
            if name not in cmd_ref_by_name:
                cmd_ref_by_name[name] = 'cmd_%02d' % (len(cmd_ref_by_name) + 1)
    for ctl in raw_writes:
        write_doc, refs = summarize_write(ctl, cmd_ref_by_name, cmd_ref_by_name)
        write_docs.append(write_doc)
        all_occurrences[str(write_doc['varWrite'])] += len(refs)
        all_ref_occurrences.extend(refs)

    # Parse every command section; retain only referenced ones in output.
    by_name = defaultdict(list)
    all_names = []
    for section in command_sections:
        raw_entries = first_value(section['entries'])
        try:
            def_name = unquote_text(raw_entries.get('name'))
        except ValueError:
            continue
        all_names.append(def_name)
        if def_name not in cmd_ref_by_name:
            continue
        temp = DefList(cmd_ref_by_name[def_name], cmd_member.rsplit('/', 1)[-1])
        build_definition(section, remap, defaults, temp, compat_mode)
        by_name[def_name].append(temp[0])

    referenced = []
    for name, ref_id in sorted(cmd_ref_by_name.items(), key=lambda kv: int(kv[1].split('_')[1])):
        defs = by_name.get(name, [])
        for idx, d in enumerate(defs, 1):
            d['defRef'] = f'{ref_id}.def{idx:02d}'
        occurrences = []
        branches_refs = defaultdict(list)
        for wd in write_docs:
            # Re-derive per-write refs with IDs from stored branches.
            for br in wd['branches']:
                if ref_id in br['commandRefs']:
                    branches_refs[str(wd['varWrite'])].append({
                        'branch': br['field'],
                        'occurrences': br['commandRefs'].count(ref_id),
                    })
                    occurrences.append((str(wd['varWrite']), br['field']))
        group_defs = len(defs)
        referenced.append({
            'id': ref_id,
            'definitionCount': group_defs,
            'sameNameMultiDefinition': group_defs > 1,
            'writeOccurrenceCounts': {
                '-1': sum(1 for w, _ in occurrences if w == '-1'),
                '1': sum(1 for w, _ in occurrences if w == '1'),
                'total': len(occurrences),
            },
            'referencedInBranches': dict(branches_refs),
            'definitions': defs,
            'variantBehaviorSummary': summarize_variants(defs),
        })

    step_count_hist = Counter()
    multi_step = 0
    and_steps = or_steps = greater_steps = 0
    flag_counts = Counter({'slash': 0, 'tilde': 0, 'dollar': 0, 'star': 0, 'chargeRequired': 0})
    behavior_counts = Counter()
    time_hist = Counter()
    buftime_hist = Counter()
    steptime_hist = Counter()
    param_flag_values = Counter()
    compat_changes = 0
    max_compat_keys = 0
    total_defs = 0
    for cmd in referenced:
        for d in cmd['definitions']:
            total_defs += 1
            step_count_hist[str(d['stepCount'])] += 1
            if d['stepCount'] > 1:
                multi_step += 1
            time_hist[str(d['parameters']['time'])] += 1
            buftime_hist[str(d['parameters']['bufferTime'])] += 1
            steptime_hist[str(d['parameters']['stepTime'])] += 1
            for field in ('bufferHitpause', 'bufferPauseend', 'bufferShared'):
                param_flag_values[f'{field}={str(d["parameters"][field]).lower()}'] += 1
            compat = d['compatibility']
            if compat['slashChanged']:
                compat_changes += 1
                max_compat_keys = max(max_compat_keys, compat['slashPropagatedKeys'])
            if compat['bufferForcedToOne']:
                compat_changes += 1
            for st in d['steps']:
                if len(st['keys']) > 1:
                    if st['logic'] == 'AND':
                        and_steps += 1
                    elif st['logic'] == 'OR':
                        or_steps += 1
                if st['greater']:
                    greater_steps += 1
                for k in st['keys']:
                    behavior_counts[k['behavior']] += 1
                    for f in ('slash', 'tilde', 'dollar', 'star'):
                        if k['flags'][f]:
                            flag_counts[f] += 1
                    if k['chargeRequired']:
                        flag_counts['chargeRequired'] += 1

    dup_counts = Counter(all_names)
    duplicate_def_counts = sorted((c for c in dup_counts.values() if c > 1), reverse=True)
    output = {
        'audit': 'R19N helper30000 CMD semantics',
        'archiveSha256': digest,
        'evidenceGrade': 'archive-metadata',
        'def': {
            'file': def_member.rsplit('/', 1)[-1],
            'mugenVersion': mugen_raw,
            'ikemenVersionDeclared': ikemen_declared,
            'compatModeApplied': compat_mode,
            'cmdRefBasename': cmd_ref,
            'stateFileCount': len(resolved),
        },
        'cmdFile': {
            'file': cmd_member.rsplit('/', 1)[-1],
            'encodingUsedForAudit': 'cp932',
            'sectionCount': len(sections),
            'commandSectionCount': len(command_sections),
            'commandSectionFilter': 'sectionName starts with "command" (lowercased)',
            'firstRemapOnly': True,
            'firstDefaultsOnly': True,
            'duplicateNameGroups': sum(1 for c in dup_counts.values() if c > 1),
            'duplicateDefinitionCounts': duplicate_def_counts,
            'uniqueNames': len(dup_counts),
            'allCommandDefinitions': len(command_sections),
            'referencedUniqueNames': len(cmd_ref_by_name),
            'referencedDefinitions': total_defs,
            'maxDefinitionsForOneName': max(dup_counts.values()) if dup_counts else 0,
            'commandSectionDuplicateKeyLines': sum(s['duplicateKeys'] for s in command_sections),
        },
        'remap': {
            'sectionLine': remap_section['line'] if remap_section else None,
            'declared': declared_remap,
            'effectiveButtonMap': remap,
            'identityLetters': [ch for ch in BUTTON_ORDER if remap.get(ch) == 'CK_' + ch],
            'note': 'unspecified Remap entries inherit NewCommandKeyRemap identity mapping',
        },
        'defaults': {
            'sectionLine': defaults_section['line'] if defaults_section else None,
            'explicitFields': defaults['explicitFields'],
            'time': defaults['time'],
            'stepTimeRaw': defaults['stepTimeRaw'],
            'stepTimeAfterFallback': defaults['stepTimeEffective'],
            'autoGreater': defaults['autoGreater'],
            'bufferTime': defaults['bufferTime'],
            'bufferHitpause': defaults['bufferHitpause'],
            'bufferPauseend': defaults['bufferPauseend'],
            'bufferShared': defaults['bufferShared'],
        },
        'writeConditions': write_docs,
        'referencedCommands': referenced,
        'keyMappingReference': {
            'source': 'pinned Ikemen-GO input.go InputUpdate/updateInputTime layout',
            'hardwareBinding': 'runtime keyboard/joystick configuration; not stored in archive',
            'keys': KEY_MAPPING,
        },
        'summary': {
            'writeControllers': len(write_docs),
            'commandOccurrences': {
                '-1': all_occurrences.get('-1', 0),
                '1': all_occurrences.get('1', 0),
                'total': sum(all_occurrences.values()),
            },
            'uniqueReferencedNames': len(referenced),
            'referencedDefinitions': total_defs,
            'sameNameMultiDefinitionReferencedNames': sum(1 for c in referenced if c['sameNameMultiDefinition']),
            'sameNameDefinitionCounts': sorted((c['definitionCount'] for c in referenced
                                                if c['sameNameMultiDefinition']), reverse=True),
            'stepCountHistogram': dict(step_count_hist),
            'multiStepDefinitions': multi_step,
            'andSteps': and_steps,
            'orSteps': or_steps,
            'greaterSteps': greater_steps,
            'flagCounts': dict(flag_counts),
            'behaviorCounts': dict(behavior_counts),
            'timeHistogram': dict(time_hist),
            'bufferTimeHistogram': dict(buftime_hist),
            'stepTimeHistogram': dict(steptime_hist),
            'bufferFlagValueCounts': dict(param_flag_values),
            'compatTransformsChangedDefinitions': compat_changes,
            'compatSlashPropagatedKeysMax': max_compat_keys,
            'parseErrors': sum(len(d['parseErrors']) for c in referenced for d in c['definitions']),
        },
    }
    return output


def summarize_variants(defs):
    if not defs:
        return {}
    steps = Counter(d['stepCount'] for d in defs)
    behaviors = Counter()
    flags = Counter()
    for d in defs:
        for st in d['steps']:
            for k in st['keys']:
                behaviors[k['behavior']] += 1
                for f in ('slash', 'tilde', 'dollar', 'star'):
                    if k['flags'][f]:
                        flags[f] += 1
    return {
        'variantCount': len(defs),
        'stepCountHistogram': {str(k): v for k, v in steps.items()},
        'behaviorCounts': dict(behaviors),
        'keyFlagCounts': dict(flags),
        'allSingleStep': all(d['stepCount'] == 1 for d in defs),
        'allSameDefinitionShape': len({json.dumps(
            [{k['mappedKey']: k['flags'] for k in st['keys']} for st in d['steps']],
            sort_keys=True) for d in defs}) == 1,
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--archive', required=True)
    parser.add_argument('--out', required=True)
    args = parser.parse_args()
    report = audit(Path(args.archive))
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    s = report['summary']
    print(f"wrote {out} writes={s['writeControllers']} occurrences={s['commandOccurrences']} "
          f"names={s['uniqueReferencedNames']} defs={s['referencedDefinitions']} "
          f"multiStep={s['multiStepDefinitions']} parseErrors={s['parseErrors']}")


if __name__ == '__main__':
    main()
