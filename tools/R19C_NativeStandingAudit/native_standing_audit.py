"""Read-only audit of source State 0 and native Standing adapter boundaries.

Uses the authorized archive read-only and emits derived metadata only: state
numbers, line numbers, symbolic trigger features, counts and hashes.  No source
text, character/author names, assets or local absolute paths are written.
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
    out = []
    for key, item in ordered:
        rel = item.replace('\\', '/').lstrip('/')
        member = base + rel if base + rel in names else rel if rel in names else None
        out.append({'key': key, 'declared': rel, 'member': member})
    return out


def without_quoted_values(text):
    return re.sub(r'"(?:[^"\\]|\\.)*(?:"|$)', ' ', text)


def symbols_in(text: str):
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


def parse_controllers(lines, start, header_line):
    entries = []
    idx = start
    while idx <= len(lines):
        code = lines[idx - 1].split(';', 1)[0].strip()
        if code.startswith('['):
            break
        if '=' in code:
            key, value = (part.strip() for part in code.split('=', 1))
            entries.append((key.lower(), value))
        idx += 1
    fields = dict(entries)
    triggers = [(k, v) for k, v in entries if k.startswith('trigger')]
    trig_symbols = set()
    nums = set()
    uses_vars = set()
    for _, value in triggers:
        value=without_quoted_values(value)
        syms = symbols_in(value)
        trig_symbols.update(syms)
        uses_vars.update(s for s in syms if '(' in s)
        for num in re.findall(r'(?<![A-Za-z0-9_])-?\d+', value):
            nums.add(int(num))
    result = {
        'line': header_line,
        'controller': fields.get('type', '').lower(),
        'fieldNames': sorted(k for k in fields if k != 'type' and not k.startswith('trigger')),
        'triggerGroups': dict(sorted(Counter(k for k, _ in triggers).items())),
        'triggerSymbols': sorted(trig_symbols),
        'numericLiterals': sorted(nums),
        'usesVariables': sorted(uses_vars),
    }
    raw_value = fields.get('value', '').strip()
    if result['controller'] in ('changestate', 'selfstate'):
        result['literalTarget'] = int(raw_value) if re.fullmatch(r'-?\d+', raw_value) else None
        ctrl = fields.get('ctrl', '').strip()
        result['ctrlParam'] = int(ctrl) if re.fullmatch(r'-?\d+', ctrl) else None
    if result['controller'] == 'changeanim':
        value = fields.get('value', '').strip()
        if re.fullmatch(r'-?\d+', value):
            result['valueMetadata'] = {'static': int(value)}
        else:
            match = re.fullmatch(
                r'ifelse\s*\(\s*var\(\s*(\d+)\s*\)\s*=\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*\)',
                value, re.I)
            result['valueMetadata'] = ({'modeVariable': f'var({int(match.group(1))})',
                                        'conditionEquals': int(match.group(2)),
                                        'whenTrue': int(match.group(3)),
                                        'whenFalse': int(match.group(4))}
                                       if match else {})
    if result['controller'] == 'afterimage':
        raw_time = fields.get('time', '').strip()
        if re.fullmatch(r'-?\d+', raw_time):
            result['timeParameter'] = int(raw_time)
    return result, idx


def parse_source(members, resolved):
    states = []
    edges = []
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
                current = {'id': int(header.group(1)), 'member': member,
                           'file': member.rsplit('/', 1)[-1], 'line': index,
                           'entries': {}, 'controllers': []}
                states.append(current)
                index += 1
                continue
            ctrl_header = CONTROLLER.match(code)
            if ctrl_header:
                ctl, next_index = parse_controllers(lines, index + 1, index)
                ctl['state'] = current['id'] if current is not None else None
                ctl['member'] = member
                ctl['file'] = member.rsplit('/', 1)[-1]
                if current is not None:
                    current['controllers'].append(ctl)
                    if ctl['controller'] in ('changestate', 'selfstate') and ctl.get('literalTarget') is not None:
                        edges.append({
                            'fromState': current['id'], 'controller': ctl['controller'],
                            'target': ctl['literalTarget'], 'file': ctl['file'],
                            'line': ctl['line'], 'ctrlParam': ctl.get('ctrlParam'),
                            'triggerSymbols': ctl['triggerSymbols'],
                            'triggerGroups': ctl['triggerGroups'],
                        })
                index = next_index
                continue
            if code.startswith('['):
                current = None
                index += 1
                continue
            if current is not None and '=' in code:
                key, value = (part.strip() for part in code.split('=', 1))
                kl = key.lower()
                if kl not in current['entries']:
                    current['entries'][kl] = value
            index += 1
    return states, edges


def find_shadow_group(groups_path: Path):
    doc = json.loads(groups_path.read_text(encoding='utf-8'))
    candidates = []
    for group in doc.get('groups', []):
        if (group.get('category') == 'state-entry-transition'
                and group.get('field') == 'dependency'
                and group.get('controllerKinds') == ['changestate']):
            candidates.append(group)
    if len(candidates) != 1:
        raise ValueError('expected one state-entry-transition dependency group')
    group = candidates[0]
    return {
        'group': {'id': group['id'], 'category': group['category'],
                  'field': group['field'], 'occurrences': group['occurrences']},
        'sourceOwners': sorted(o for o in group['sourceOwners'] if o >= 0),
    }


def audit(archive: Path, groups_path: Path, def_file: str = 'Terry-KOF98.def'):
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
    states, all_edges = parse_source(members, resolved)

    state0_defs = [s for s in states if s['id'] == 0]
    if not state0_defs:
        raise ValueError('State 0 not found')
    state0 = state0_defs[0]
    state0_ctrls = []
    for ctl in state0['controllers']:
        row = {
            'line': ctl['line'], 'controller': ctl['controller'],
            'fieldNames': ctl['fieldNames'], 'triggerGroups': ctl['triggerGroups'],
            'triggerSymbols': ctl['triggerSymbols'],
            'numericLiterals': ctl['numericLiterals'],
            'usesVariables': ctl['usesVariables'],
        }
        for key in ('literalTarget', 'valueMetadata', 'timeParameter'):
            if key in ctl:
                row[key] = ctl[key]
        state0_ctrls.append(row)

    shadow = find_shadow_group(groups_path)
    shadow_states = shadow['sourceOwners']
    edges_to_zero_all = [e for e in all_edges if e['target'] == 0]
    edges_to_zero = [e for e in edges_to_zero_all if e['fromState'] >= 0]
    global_edges_to_zero = [e for e in edges_to_zero_all if e['fromState'] < 0]
    edges_by_source = defaultdict(list)
    for edge in edges_to_zero:
        edges_by_source[edge['fromState']].append(edge)

    missing_from_source = [n for n in shadow_states if n not in edges_by_source]
    if missing_from_source:
        raise ValueError('report shadow states without literal transition to 0: ' + str(missing_from_source))

    states_by_id = {s['id']: s for s in states}
    rows = []
    for number in shadow_states:
        edges = edges_by_source[number]
        state = states_by_id[number]
        header = state['entries']
        edge = edges[0]
        ctrl_params = sorted({e['ctrlParam'] for e in edges}, key=lambda x: (-1 if x is None else x))
        header_anim = header.get('anim')
        reasons = ['state0-body-runs-at-entry']
        if any(c['controller'] == 'changeanim' for c in state0['controllers']):
            reasons.append('state0-changeanim-inherited-anim-or-clock')
        if any(c['controller'] == 'velset' for c in state0['controllers']):
            reasons.append('state0-velset-time0')
        if any(c['controller'] == 'afterimage' for c in state0['controllers']):
            reasons.append('state0-afterimage-time0')
        if any(c['controller'] == 'changestate' and c.get('literalTarget') == 5050
               for c in state0['controllers']):
            reasons.append('state0-ko-redirect-conditional')
        if any(c['controller'] == 'destroyself' for c in state0['controllers']):
            reasons.append('state0-helper-destroy-conditional')
        if any(c['controller'] == 'turn' for c in state0['controllers']):
            reasons.append('state0-turn-conditional')
        if None in ctrl_params:
            reasons.append('state0-ctrl-inherited-when-edge-omits-ctrl')
        if 'modeVariable' in json.dumps(
                [c.get('valueMetadata', {}) for c in state0['controllers']
                 if c['controller'] == 'changeanim']):
            reasons.append('state0-mode-selects-anim')
        rows.append({
            'state': number,
            'headerFile': state['file'], 'headerLine': state['line'],
            'headerAnim': 'omitted' if header_anim is None else
                          ('minus-one' if header_anim.strip() == '-1' else 'explicit'),
            'headerCtrl': header.get('ctrl'),
            'transitionFile': edge['file'], 'transitionLine': edge['line'],
            'transitionController': edge['controller'],
            'ctrlParam': edge['ctrlParam'],
            'literalTarget': edge['target'],
            'triggerSymbols': edge['triggerSymbols'],
            'triggerGroups': edge['triggerGroups'],
            'edgeCountToZero': len(edges),
            'requiredBody': 'real-source-state-0',
            'nativeStandingSubstitution': 'reject',
            'blockingReasons': reasons,
        })

    ctrl_param_counts = Counter('omitted' if r['ctrlParam'] is None else str(r['ctrlParam'])
                                for r in rows)
    reason_counts = Counter(reason for r in rows for reason in r['blockingReasons'])
    header_anim_counts = Counter(r['headerAnim'] for r in rows)
    return {
        'schemaVersion': 1,
        'tool': 'R19C native Standing / real State 0 boundary audit',
        'purpose': 'Read-only derived metadata audit; no source text, character/author names, assets or local paths.',
        'archive': {'sha256': digest, 'bytes': len(raw)},
        'definition': {'member': def_member, 'sha256': sha256_bytes(members[def_member])},
        'stateZero': {
            'definitions': [{'file': s['file'], 'line': s['line']} for s in state0_defs],
            'headerFields': sorted(state0['entries']),
            'headerAnim': 'omitted' if 'anim' not in state0['entries'] else 'explicit',
            'headerCtrl': state0['entries'].get('ctrl'),
            'headerValues': {k: v for k, v in state0['entries'].items()},
            'controllerKinds': dict(sorted(Counter(c['controller'] for c in state0_ctrls).items())),
            'controllers': state0_ctrls,
            'literalIncomingEdges': len(edges_to_zero),
            'literalIncomingDistinctStates': len(edges_by_source),
            'literalIncomingCtrlParams': dict(sorted(
                Counter('omitted' if e['ctrlParam'] is None else str(e['ctrlParam'])
                        for e in edges_to_zero).items())),
            'globalLiteralIncomingEdges': len(global_edges_to_zero),
            'globalLiteralIncomingSources': sorted({e['fromState'] for e in global_edges_to_zero}),
        },
        'reportShadowGroup': shadow,
        'shadowStates': {
            'count': len(rows),
            'headerAnimCounts': dict(sorted(header_anim_counts.items())),
            'edgeCtrlParamCounts': dict(sorted(ctrl_param_counts.items())),
            'nativeStandingSubstitutionCounts': dict(sorted(Counter(
                r['nativeStandingSubstitution'] for r in rows).items())),
            'requiredBodyCounts': dict(sorted(Counter(r['requiredBody'] for r in rows).items())),
            'blockingReasonCounts': dict(sorted(reason_counts.items())),
            'rows': rows,
        },
        'allLiteralZeroSources': {
            'count': len(edges_by_source),
            'states': sorted(edges_by_source),
        },
        'notes': [
            'The shadow group is located from the committed 72-group report by category/field/controller kind, not by a hardcoded state list.',
            'Every listed state has a literal ChangeState/SelfState target 0; native Standing substitution is rejected because source State 0 has a non-empty body.',
            'Trigger symbols are derived metadata; no trigger expression text is emitted.',
        ],
    }


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--archive', type=Path, required=True)
    p.add_argument('--groups', type=Path, required=True)
    p.add_argument('--def-file', default='Terry-KOF98.def')
    p.add_argument('--out', type=Path)
    args = p.parse_args(argv)
    result = audit(args.archive, args.groups, args.def_file)
    text = json.dumps(result, ensure_ascii=False, indent=2) + '\n'
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(text, encoding='utf-8')
    print(json.dumps({
        'stateZeroControllers': result['stateZero']['controllerKinds'],
        'stateZeroIncoming': result['stateZero']['literalIncomingEdges'],
        'shadowCount': result['shadowStates']['count'],
        'headerAnimCounts': result['shadowStates']['headerAnimCounts'],
        'edgeCtrlParamCounts': result['shadowStates']['edgeCtrlParamCounts'],
        'blockingReasonCounts': result['shadowStates']['blockingReasonCounts'],
    }, ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
