"""Read-only audit of Terry source state headers and omitted-animation dependencies.

Emits derived metadata only: numeric ids, line numbers, counts, hashes and
symbolic condition features.  It never writes source text, character/author
names, extracted assets or absolute local paths, and it does not modify the
archive or shared importer.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import zipfile
from collections import Counter, defaultdict
from pathlib import Path

EXPECTED_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
HEADER = re.compile(r'^\[\s*statedef\s+(-?\d+)\s*\]$', re.I)
CONTROLLER = re.compile(r'^\[\s*state\b([^\]]*)\]$', re.I)
IDENT = re.compile(r'[A-Za-z_][A-Za-z0-9_]*')
VAR = re.compile(r'\b(var|fvar|sysvar|sysfvar)\s*\(\s*(-?\d+)\s*\)', re.I)
ANIM_CLOCK_SYMBOLS = {'anim', 'animtime', 'animelem', 'animelemtime', 'animelemno',
                      'animlength', 'animloopcount', 'animelemvar'}


def physical_lines(text: str):
    return re.split(r'\r\n|\n|\r', text)


def decode_names(raw: bytes) -> str:
    try:
        return raw.decode('gbk')
    except UnicodeDecodeError:
        return raw.decode('latin1')


def sha256_bytes(raw: bytes) -> str:
    return hashlib.sha256(raw).hexdigest()


def parse_def(text: str):
    sections = defaultdict(list)
    section = None
    for raw in physical_lines(text):
        line = raw.split(';', 1)[0].strip()
        if not line:
            continue
        if line.startswith('[') and line.endswith(']'):
            section = line[1:-1].strip().lower()
            continue
        if section is not None and '=' in line:
            key, value = (part.strip() for part in line.split('=', 1))
            sections[section].append((key, value))
    return sections


def natural_key(text: str):
    return [int(part) if part.isdigit() else part for part in re.split(r'([0-9]+)', text)]


def ordered_state_files(sections, def_member, names):
    st_items = [(k.lower(), v) for k, v in sections.get('files', [])
                if re.fullmatch(r'st[0-9]*', k, re.I) and k.lower() != 'stcommon']
    cmd_items = [(k.lower(), v) for k, v in sections.get('files', []) if k.lower() == 'cmd']
    common_items = [(k.lower(), v) for k, v in sections.get('files', [])
                    if k.lower() == 'stcommon']
    ordered = sorted(st_items, key=lambda kv: natural_key(kv[0])) + cmd_items + common_items
    base = def_member.rsplit('/', 1)[0] + '/' if '/' in def_member else ''
    resolved = []
    for key, item in ordered:
        rel = item.replace('\\', '/').lstrip('/')
        member = base + rel if base + rel in names else rel if rel in names else None
        resolved.append({'key': key, 'declared': rel, 'member': member})
    return resolved


def without_quoted_values(text):
    return re.sub(r'"(?:[^"\\]|\\.)*(?:"|$)', ' ', text)


def static_symbols(text: str):
    text=without_quoted_values(text)
    symbols = set()
    for match in IDENT.finditer(text):
        word = match.group(0).lower()
        if word.startswith('trigger'):
            continue
        rest = text[match.end():].lstrip()
        if rest.startswith('(') and word in ('var', 'fvar', 'sysvar', 'sysfvar'):
            continue
        symbols.add(word)
    for match in VAR.finditer(text):
        symbols.add(f'{match.group(1).lower()}({int(match.group(2))})')
    return symbols


def classify_changeanim(value: str):
    value = value.strip()
    if re.fullmatch(r'-?\d+', value):
        return 'static-literal'
    if re.fullmatch(r'ifelse\s*\(.*\)', value, re.I | re.S):
        return 'conditional'
    return 'expression'


def parse_changeanim_value(value: str):
    value = value.strip()
    if re.fullmatch(r'-?\d+', value):
        return {'static': int(value)}
    match = re.fullmatch(
        r'ifelse\s*\(\s*var\(\s*(\d+)\s*\)\s*=\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*\)',
        value, re.I)
    if match:
        return {'modeVariable': f'var({int(match.group(1))})',
                'conditionEquals': int(match.group(2)),
                'whenTrue': int(match.group(3)), 'whenFalse': int(match.group(4))}
    return {}


def parse_controller(lines, start_index, header_line, title):
    entries = []
    index = start_index
    while index <= len(lines):
        code = lines[index - 1].split(';', 1)[0].strip()
        if code.startswith('['):
            break
        if '=' in code:
            key, value = (part.strip() for part in code.split('=', 1))
            entries.append((key.lower(), value))
        index += 1
    fields = dict(entries)
    triggers = [(k, v) for k, v in entries if k.startswith('trigger')]
    trigger_symbols = set()
    numeric_literals = set()
    uses_var = set()
    for _, value in triggers:
        value=without_quoted_values(value)
        syms = static_symbols(value)
        trigger_symbols.update(syms)
        uses_var.update(s for s in syms if '(' in s)
        for number in re.findall(r'(?<![A-Za-z0-9_])-?\d+', value):
            numeric_literals.add(int(number))
    result = {
        'line': header_line, 'titlePresent': bool(title.strip()),
        'controller': fields.get('type', '').lower(),
        'fields': sorted(k for k in fields if k != 'type' and not k.startswith('trigger')),
        'triggerGroups': dict(sorted(Counter(k for k, _ in triggers).items())),
        'triggerSymbols': sorted(trigger_symbols),
        'numericLiterals': sorted(numeric_literals),
        'usesVariables': sorted(uses_var),
    }
    if result['controller'] == 'changeanim':
        result['changeAnimValueKind'] = classify_changeanim(fields.get('value', ''))
        result['changeAnimValueMetadata'] = parse_changeanim_value(fields.get('value', ''))
    if result['controller'] in ('changestate', 'selfstate'):
        raw_value = fields.get('value', '').strip()
        result['literalTarget'] = int(raw_value) if re.fullmatch(r'-?\d+', raw_value) else None
        ctrl = fields.get('ctrl', '').strip()
        result['ctrlParam'] = int(ctrl) if re.fullmatch(r'-?\d+', ctrl) else None
    return result, index


def parse_state_files(members, resolved):
    states = []
    controllers = []
    for entry in resolved:
        member = entry['member']
        if member is None:
            continue
        lines = physical_lines(decode_names(members[member]))
        current = None
        index = 1
        while index <= len(lines):
            code = lines[index - 1].split(';', 1)[0].strip()
            if not code:
                index += 1
                continue
            header = HEADER.match(code)
            if header:
                current = {
                    'id': int(header.group(1)), 'member': member,
                    'file': member.rsplit('/', 1)[-1], 'line': index,
                    'entries': {}, 'headerFields': [], 'controllers': [],
                }
                states.append(current)
                index += 1
                continue
            ctrl_header = CONTROLLER.match(code)
            if ctrl_header:
                title = ctrl_header.group(1).lstrip(',').strip()
                ctl, next_index = parse_controller(lines, index + 1, index, title)
                ctl['state'] = current['id'] if current is not None else None
                ctl['member'] = member
                ctl['file'] = member.rsplit('/', 1)[-1]
                controllers.append(ctl)
                if current is not None:
                    current['controllers'].append(ctl)
                index = next_index
                continue
            if code.startswith('['):
                current = None
                index += 1
                continue
            if current is not None and '=' in code:
                key, value = (part.strip() for part in code.split('=', 1))
                key_low = key.lower()
                if key_low not in current['entries']:
                    current['entries'][key_low] = value
                    current['headerFields'].append(key_low)
            index += 1
    return states, controllers


def audit_archive(archive: Path, def_file: str = 'Terry-KOF98.def'):
    raw = archive.read_bytes()
    digest = sha256_bytes(raw)
    if digest != EXPECTED_SHA256:
        raise ValueError('unexpected archive SHA-256')
    with zipfile.ZipFile(archive) as zf:
        members = {name: zf.read(name) for name in zf.namelist() if not name.endswith('/')}
    names = set(members)
    def_member = next((n for n in sorted(names)
                       if n.rsplit('/', 1)[-1].lower() == def_file.lower()), None)
    if def_member is None:
        raise ValueError('missing DEF member')
    sections = parse_def(decode_names(members[def_member]))
    resolved = ordered_state_files(sections, def_member, names)
    states, controllers = parse_state_files(members, resolved)

    positive = [s for s in states if s['id'] >= 0]
    global_states = [s for s in states if s['id'] < 0]
    heads_by_id = defaultdict(list)
    for s in positive:
        heads_by_id[s['id']].append(s)
    explicit_heads = [s for s in positive if 'anim' in s['entries']]
    omitted_heads = [s for s in positive if 'anim' not in s['entries']]
    explicit_minus_one = [s for s in explicit_heads
                          if s['entries'].get('anim', '').strip() == '-1']
    duplicate_ids = {str(k): len(v) for k, v in sorted(heads_by_id.items()) if len(v) > 1}

    edges = []
    incoming = defaultdict(set)
    outgoing = defaultdict(set)
    for state in states:
        if state['id'] < 0:
            continue
        for ctl in state['controllers']:
            if ctl['controller'] in ('changestate', 'selfstate') and ctl.get('literalTarget') is not None:
                edge = {
                    'fromState': state['id'], 'controller': ctl['controller'],
                    'target': ctl['literalTarget'], 'file': ctl['file'], 'line': ctl['line'],
                    'ctrlParam': ctl.get('ctrlParam'),
                    'triggerSymbols': ctl['triggerSymbols'],
                }
                edges.append(edge)
                outgoing[state['id']].add(ctl['literalTarget'])
                incoming[ctl['literalTarget']].add(state['id'])

    omitted_rows = []
    for number in sorted(heads_by_id):
        defs = heads_by_id[number]
        if any('anim' in d['entries'] for d in defs):
            continue
        selected = defs[0]
        ctls = selected['controllers']
        changeanims = [c for c in ctls if c['controller'] == 'changeanim']
        changeanim2s = [c for c in ctls if c['controller'] == 'changeanim2']
        clock_controllers = [c for c in ctls
                             if set(c['triggerSymbols']) & ANIM_CLOCK_SYMBOLS]
        entry_changeanim = [c for c in changeanims
                            if 'time' in c['triggerSymbols'] and 0 in c['numericLiterals']]
        kind_counts = Counter(c.get('changeAnimValueKind', 'expression') for c in changeanims)
        row = {
            'state': number,
            'definitions': [{'file': d['file'], 'line': d['line']} for d in defs],
            'headerFields': selected['headerFields'],
            'controllerCount': len(ctls),
            'controllerKinds': dict(sorted(Counter(c['controller'] or '<empty>' for c in ctls).items())),
            'changeAnimCount': len(changeanims),
            'changeAnim2Count': len(changeanim2s),
            'changeAnimValueKinds': dict(sorted(kind_counts.items())),
            'changeAnimValues': [c.get('changeAnimValueMetadata', {}) for c in changeanims],
            'entryTimeZeroChangeAnimCount': len(entry_changeanim),
            'animationClockTriggerControllerCount': len(clock_controllers),
            'incomingLiteralStates': sorted(incoming.get(number, set())),
            'outgoingLiteralTargets': sorted(outgoing.get(number, set())),
            'incomingLiteralCount': len(incoming.get(number, set())),
            'outgoingLiteralCount': len(outgoing.get(number, set())),
            'objectBodyState': number in (9901, 9902),
        }
        if number == 0:
            category = 'special-state-zero'
        elif number in (9901, 9902):
            category = 'object-body-omitted-header'
        elif not changeanims:
            category = 'no-changeanim-controller'
        elif entry_changeanim:
            category = 'entry-changeanim-controller'
        elif any(k == 'conditional' for k in kind_counts):
            category = 'conditional-changeanim-controller'
        else:
            category = 'later-changeanim-controller'
        row['category'] = category
        omitted_rows.append(row)

    omitted_ids = {row['state'] for row in omitted_rows}
    omitted_head_ids = {s['id'] for s in omitted_heads}
    suppressed_omitted_ids = sorted(omitted_head_ids - omitted_ids)
    root_like_omitted = sorted(i for i in omitted_ids if i not in (9901, 9902))
    category_counts = Counter(row['category'] for row in omitted_rows)
    with_changeanim = [row['state'] for row in omitted_rows if row['changeAnimCount'] > 0]
    without_changeanim = [row['state'] for row in omitted_rows if row['changeAnimCount'] == 0]
    clock_dependent = [row['state'] for row in omitted_rows
                       if row['animationClockTriggerControllerCount'] > 0]
    referenced_targets = [row['state'] for row in omitted_rows if row['incomingLiteralCount'] > 0]
    never_targets = [row['state'] for row in omitted_rows if row['incomingLiteralCount'] == 0]

    state_zero = None
    for st in heads_by_id.get(0, []):
        state_zero = {
            'file': st['file'], 'line': st['line'], 'headerFields': st['headerFields'],
            'headerEntriesPresent': sorted(st['entries']),
            'headerValues': {k: v for k, v in st['entries'].items()},
            'controllerKinds': dict(sorted(Counter(c['controller'] or '<empty>' for c in st['controllers']).items())),
            'controllers': [
                {'line': c['line'], 'controller': c['controller'],
                 'triggerSymbols': c['triggerSymbols'], 'numericLiterals': c['numericLiterals'],
                 'usesVariables': c['usesVariables'], 'fields': c['fields'],
                 'triggerGroups': c['triggerGroups'],
                 'changeAnimValueMetadata': c.get('changeAnimValueMetadata', {}),
                 'literalTarget': c.get('literalTarget')}
                for c in st['controllers']
            ],
            'incomingLiteralStates': sorted(incoming.get(0, set())),
            'incomingTransitions': [e for e in edges if e['target'] == 0],
        }

    return {
        'schemaVersion': 1,
        'tool': 'R19C implicit animation corpus audit',
        'purpose': 'Read-only metadata audit of source state headers whose StateDef omits anim; no source text or assets are emitted.',
        'archive': {'sha256': digest, 'bytes': len(raw)},
        'definition': {
            'member': def_member,
            'sha256': sha256_bytes(members[def_member]),
            'stateFileOrder': resolved,
        },
        'counts': {
            'stateHeads': len(states),
            'positiveStateHeads': len(positive),
            'globalStateHeads': len(global_states),
            'distinctPositiveStateIds': len(heads_by_id),
            'duplicatePositiveStateIds': duplicate_ids,
            'explicitAnimHeads': len(explicit_heads),
            'explicitAnimMinusOneHeads': len(explicit_minus_one),
            'omittedAnimHeads': len(omitted_heads),
            'omittedHeadDistinctIds': len(omitted_head_ids),
            'omittedSelectedDistinctIds': len(omitted_ids),
            'omittedSuppressedDefinitionIds': suppressed_omitted_ids,
            'omittedAnimRootLikeIds': len(root_like_omitted),
            'omittedObjectBodyIds': sorted(i for i in omitted_ids if i in (9901, 9902)),
            'omittedWithChangeAnim': len(with_changeanim),
            'omittedWithoutChangeAnim': len(without_changeanim),
            'omittedWithAnimationClockTrigger': len(clock_dependent),
            'omittedReferencedAsLiteralTarget': len(referenced_targets),
            'omittedNeverLiteralTarget': len(never_targets),
            'literalTransitionEdgeCount': len(edges),
        },
        'omittedCategories': dict(sorted(category_counts.items())),
        'omittedStateRows': omitted_rows,
        'stateZero': state_zero,
        'notes': [
            'Positive state heads are counted over DEF-selected state files in pinned compiler order (st* natural, StCommon last).',
            'Omitted-anim is a header property; a state may still have ChangeAnim controllers or depend on inherited clock.',
            'Object-body headers 9901/9902 are listed separately from the root adapter namespace.',
            'No claim is made that omitted-anim states are runnable; see reference semantics and dependencies per row.',
        ],
    }


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--archive', type=Path, required=True)
    p.add_argument('--def-file', default='Terry-KOF98.def')
    p.add_argument('--out', type=Path)
    args = p.parse_args(argv)
    result = audit_archive(args.archive, args.def_file)
    text = json.dumps(result, ensure_ascii=False, indent=2) + '\n'
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(text, encoding='utf-8')
    print(json.dumps({'counts': result['counts'], 'categories': result['omittedCategories']},
                     ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
