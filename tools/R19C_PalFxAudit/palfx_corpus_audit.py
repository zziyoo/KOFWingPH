"""Read-only PalFX corpus metadata audit for one authorized MUGEN ZIP.

This tool never extracts assets or emits source expressions.  It records only
locations, controller/parameter metadata and the static opening state graph.
Reference engine semantics live in palfx_reference_probe.py.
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
_IMPORTER = ROOT / 'tools' / 'MugenImporter'
if str(_IMPORTER) not in sys.path:
    sys.path.insert(0, str(_IMPORTER))
from mugen_importer.expressions import parse_expression  # noqa: E402

VAR39_TOKEN = re.compile(r'(?<![A-Za-z0-9_])var\(39\)', re.I)

PALFX_PARAMS = ('time', 'color', 'add', 'mul', 'sinadd', 'sinmul', 'sincolor',
                'sinhue', 'invertall', 'invertblend', 'hue')
LITERAL_NUMBERS = re.compile(r'^[+-]?\d+(?:\.\d+)?(?:\s*,\s*[+-]?\d+(?:\.\d+)?){0,3}$')
IDENT = re.compile(r'[A-Za-z_][A-Za-z_0-9]*(?:\([^)]*\))?')


def physical_lines(text: str):
    return re.split(r'\r\n|\n|\r', text)


def parse_def(text: str):
    sections = {}
    current = None
    for raw in physical_lines(text):
        line = raw.split(';', 1)[0].strip()
        if not line:
            continue
        if line.startswith('[') and line.endswith(']'):
            current = line[1:-1].strip().lower()
            sections.setdefault(current, {})
            continue
        if '=' in line and current is not None:
            k, v = line.split('=', 1)
            sections[current][k.strip().lower()] = v.strip()
    return sections


def state_file_order(files_section: dict[str, str]):
    """Reference compiler order: st, st<num> natural, cmd, stcommon."""
    st = [(k, v) for k, v in files_section.items() if re.fullmatch(r'st\d*', k)]
    st.sort(key=lambda kv: (0 if kv[0] == 'st' else 1, int(kv[0][2:] or 0)))
    order = [v for _, v in st]
    for key in ('cmd', 'stcommon'):
        if files_section.get(key):
            order.append(files_section[key])
    return order


def parse_controllers(text: str, member: str):
    """Return statedefs and controller blocks with physical line numbers."""
    lines = physical_lines(text)
    states = []
    controllers = []
    current_state = None
    current_ctl = None
    in_header = False

    def close_ctl():
        nonlocal current_ctl
        if current_ctl is not None and current_state is not None:
            current_ctl['state'] = current_state['number']
            controllers.append(current_ctl)
        current_ctl = None

    for line_no, raw in enumerate(lines, 1):
        code = raw.split(';', 1)[0].strip()
        if not code:
            continue
        if code.startswith('[') and code.endswith(']'):
            tag = code[1:-1].strip()
            if re.fullmatch(r'statedef\s+-?\d+', tag, re.I):
                close_ctl()
                number = int(tag.split()[-1])
                current_state = {'number': number, 'line': line_no, 'member': member}
                states.append(current_state)
                in_header = True
                continue
            if re.match(r'state\b', tag, re.I) or re.fullmatch(r'state\s*', tag, re.I):
                close_ctl()
                in_header = False
                current_ctl = {'line': line_no, 'member': member, 'entries': []}
                continue
            close_ctl()
            in_header = False
            current_state = None
            continue
        if current_ctl is not None and '=' in code:
            k, v = code.split('=', 1)
            current_ctl['entries'].append((k.strip().lower(), v.strip()))
    close_ctl()
    return states, controllers


def controller_map(controllers):
    for ctl in controllers:
        entries = ctl['entries']
        d = dict(entries)
        ctl['type'] = d.get('type', '').lower()
        ctl['params'] = [(k, v) for k, v in entries if not k.startswith('trigger')]
        ctl['triggers'] = defaultdict(list)
        for k, v in entries:
            if k.startswith('trigger'):
                ctl['triggers'][k].append(v)


def summarize_triggers(ctl):
    groups = {}
    symbols = set()
    for key, values in ctl['triggers'].items():
        for value in values:
            # Ignore quoted strings, then keep only identifier-like names.
            stripped = re.sub(r'"(?:[^"\\]|\\.)*"', ' "" ', value)
            for name in IDENT.findall(stripped):
                base = name.split('(', 1)[0].lower()
                if base not in ('true', 'false'):
                    symbols.add(base)
        groups[key] = len(values)
    return {
        'groupCounts': dict(sorted(groups.items())),
        'symbols': sorted(symbols),
        'stringLiterals': sum(len(re.findall(r'"(?:[^"\\]|\\.)*"', v))
                              for values in ctl['triggers'].values() for v in values),
        'literalOnly': not symbols,
    }


def metadata_value(value):
    # Keep numerical parameters and specifically identified engine symbols only.
    # Never emit source string literals or unproved dynamic expressions.
    known = {'left','right','p1','p2','front','back','screen','life','lifemax','gametime'}
    return value if LITERAL_NUMBERS.fullmatch(value) or value.lower() in known else 'dynamic'


def sanitized_info(info):
    numeric_fields = {'versiondate','mugenversion','pal.defaults','localcoord'}
    return {key:value for key,value in info.items() if key in numeric_fields and
            re.fullmatch(r'[+\-\d.,/\s]+',value)}


def summarize_params(ctl):
    params = {}
    for key, value in ctl['params']:
        if key in PALFX_PARAMS:
            params[key] = value if LITERAL_NUMBERS.fullmatch(value) else 'dynamic'
    return params


def controller_entries_as_dict(ctl):
    return {k: v for k, v in ctl['entries']}


def canonical_target(node):
    kind = node.get('kind')
    if kind == 'symbol':
        return str(node.get('value')).lower()
    if kind == 'number':
        return str(node.get('value'))
    if kind == 'call':
        return (str(node.get('value')).lower() + '(' +
                ','.join(canonical_target(a) for a in node.get('args', [])) + ')')
    return '<unknown>'


def var39_read_scopes(document):
    """Return one scope per var(39) read: None=local, str=redirect target."""
    scopes = []

    def walk(node, scope):
        kind = node.get('kind')
        args = node.get('args') or []
        if kind == 'redirect' and len(args) >= 2:
            target = canonical_target(args[0])
            walk(args[0], scope)
            walk(args[1], target)
            return
        if (kind == 'call' and str(node.get('value')).lower() == 'var'
                and len(args) == 1 and args[0].get('kind') == 'number'
                and str(args[0].get('value')) == '39'):
            scopes.append(scope)
        for child in args:
            if isinstance(child, dict):
                walk(child, scope)

    walk(document, None)
    return scopes


def audit_files(members: dict[str, bytes], def_name: str):
    """Core analysis over archive member bytes (synthetic or real)."""
    def_raw = members[def_name]
    sections = parse_def(def_raw.decode('gbk', errors='replace'))
    files_section = sections.get('files', {})
    base = def_name.rsplit('/', 1)[0] + '/' if '/' in def_name else ''
    order = []
    for item in state_file_order(files_section):
        member = item.replace('\\', '/')
        if base + member in members:
            member = base + member
        if member not in members:
            raise ValueError('DEF references missing member: ' + item)
        order.append(member)

    states = []
    controllers = []
    for member in order:
        text = members[member].decode('latin1')
        s, c = parse_controllers(text, member)
        states.extend(s)
        controllers.extend(c)
    controller_map(controllers)

    # Literal ChangeState graph.
    edges = defaultdict(set)
    state_owner = defaultdict(list)
    for st in states:
        state_owner[st['number']].append(st)
    for ctl in controllers:
        d = controller_entries_as_dict(ctl)
        if ctl['type'] in ('changestate', 'selfstate'):
            val = d.get('value', '').strip()
            if re.fullmatch(r'[+-]?\d+', val):
                edges[ctl['state']].add(int(val))

    def reachable(start):
        seen = {start}
        queue = [start]
        while queue:
            node = queue.pop()
            for target in edges.get(node, ()):
                if target not in seen:
                    seen.add(target)
                    queue.append(target)
        return sorted(seen)

    from_opening = reachable(5900)

    pal_sites = []
    for ctl in controllers:
        if ctl['type'] not in ('palfx', 'allpalfx', 'bgpalfx'):
            continue
        d = controller_entries_as_dict(ctl)
        trig = summarize_triggers(ctl)
        params = summarize_params(ctl)
        site = {
            'member': ctl['member'],
            'headerLine': ctl['line'],
            'typeLine': next((ln for ln in [ctl['line']] if ln), ctl['line']),
            'state': ctl['state'],
            'kind': ctl['type'],
            'titlePresent': True,
            'parameters': params,
            'parameterValuesStatic': all(v != 'dynamic' for v in params.values()),
            'triggers': trig,
            'ownerReachableFromOpening': ctl['state'] in from_opening,
        }
        # Physical line of the `type = palfx` entry is headerLine+1 in these files;
        # derive exact value by scanning the member for the entry if needed.
        pal_sites.append(site)

    # Add exact type-entry line numbers (metadata only) by re-scanning blocks.
    for site in pal_sites:
        lines = physical_lines(members[site['member']].decode('latin1'))
        probe = site['headerLine']
        for idx in range(probe - 1, min(len(lines), probe + 4)):
            if re.match(r'\s*type\s*=\s*(?:pal|allpal|bgpal)fx', lines[idx], re.I):
                site['typeLine'] = idx + 1
                break

    # Opening state 5900 details and line 4019 condition structure.
    opening = {'state': 5900, 'definitions': [st for st in states if st['number'] == 5900],
               'controllers': []}
    for ctl in controllers:
        if ctl['state'] != 5900 or not opening['definitions'] or ctl['member'] != opening['definitions'][0]['member']:
            continue
        d = controller_entries_as_dict(ctl)
        entry = {'headerLine': ctl['line'], 'type': ctl['type']}
        if ctl['type'] == 'varset':
            writes = {k: metadata_value(v) for k, v in ctl['params'] if k != 'type'}
            entry['writes'] = writes
            entry['triggers'] = summarize_triggers(ctl)
        elif ctl['type'] == 'changestate':
            entry['literalTarget'] = int(d['value']) if re.fullmatch(r'-?\d+', d.get('value', '')) else None
        elif ctl['type'] == 'explod':
            entry['parameters'] = {k: metadata_value(v) for k, v in ctl['params'] if k != 'type'}
        elif ctl['type'] in ('changeanim', 'lifeset', 'varrangeset'):
            entry['parameters'] = {k: metadata_value(v) for k, v in ctl['params'] if k != 'type'}
        else:
            entry['parameters'] = {k: metadata_value(v) for k, v in ctl['params'] if k != 'type'}
        opening['controllers'].append(entry)

    # var(39) dataflow from the real expression AST: a redirect wraps only its
    # second argument, so `enemy,life > 0 && var(39) = 1` reads the local slot.
    var39 = {'writes': [], 'localReads': [], 'redirectedReads': [], 'unknownReads': []}
    for ctl in controllers:
        d = controller_entries_as_dict(ctl)
        write_scope = ('redirectid:' + metadata_value(d['redirectid'])) if 'redirectid' in d else 'local'
        for key, value in ctl['params']:
            if key == 'var(39)' and ctl['type'] == 'varset':
                var39['writes'].append({'member': ctl['member'], 'line': ctl['line'],
                                        'state': ctl['state'], 'value': metadata_value(value),
                                        'scope': write_scope})
        for key, value in ctl['entries']:
            if not isinstance(value, str) or not VAR39_TOKEN.search(value):
                continue
            try:
                document = parse_expression(value).document()
            except Exception:
                var39['unknownReads'].append({
                    'member': ctl['member'], 'line': ctl['line'], 'state': ctl['state'],
                    'controller': ctl['type'], 'field': key,
                    'reason': 'expression-parse-error',
                })
                continue
            for scope in var39_read_scopes(document):
                row = {'member': ctl['member'], 'line': ctl['line'], 'state': ctl['state'],
                       'controller': ctl['type'], 'field': key}
                if scope is None:
                    var39['localReads'].append(row)
                else:
                    row['redirectScope'] = scope
                    var39['redirectedReads'].append(row)

    padfx_reachable = [s for s in pal_sites if s['ownerReachableFromOpening']]
    summary = {
        'stateDefinitionHeads': len(states),
        'distinctStateIds': len({s['number'] for s in states}),
        'duplicateStateIds': {str(k): len(v) for k, v in sorted(state_owner.items()) if len(v) > 1},
        'controllerCount': len(controllers),
        'palFxSiteCount': len(pal_sites),
        'palFxOwnerStates': sorted({s['state'] for s in pal_sites}),
        'palFxOwnersReachableFromOpening': sorted({s['state'] for s in padfx_reachable}),
        'literalReachableFrom5900': from_opening,
        'predecessorsOf189': sorted(n for n, targets in edges.items() if 189 in targets),
        'state189ReachableFromOpening': 189 in from_opening,
        'openingControllerCount': len([c for c in opening['controllers']]),
        'var39': {'writes': len(var39['writes']), 'localReads': len(var39['localReads']),
                  'redirectedReads': len(var39['redirectedReads']),
                  'unknownReads': len(var39['unknownReads'])},
    }
    return {
        'definition': def_name,
        'files': sanitized_info(sections.get('info', {})),
        'fileOrder': order,
        'summary': summary,
        'palFxSites': pal_sites,
        'opening': opening,
        'var39': var39,
    }


def audit_archive(archive: Path, def_name: str):
    raw = archive.read_bytes()
    with zipfile.ZipFile(archive) as zf:
        members = {name: zf.read(name) for name in zf.namelist() if not name.endswith('/')}
    def_member = def_name if def_name in members else next(
        (name for name in sorted(members) if name.rsplit('/', 1)[-1].lower() == def_name.lower()), None)
    if def_member is None:
        raise ValueError('missing DEF member')
    result = audit_files(members, def_member)
    result['archiveSha256'] = hashlib.sha256(raw).hexdigest()
    result['archiveBytes'] = len(raw)
    result['definitionSha256'] = hashlib.sha256(members[def_member]).hexdigest()
    return result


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
    print(json.dumps({'summary': result['summary'], 'archiveSha256': result['archiveSha256']},
                     ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
