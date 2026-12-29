"""Read-only identity predicate corpus audit and reusable identity contract.

Scans DEF-selected source state files read-only, parses trigger/field
expressions with the existing shared expression parser (read-only import), and
emits only derived metadata: symbol names/scopes, counts, line/state numbers
and string-literal counts.  It never emits character/author name literals,
source expression text, assets or local absolute paths.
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

EXPECTED_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
HEADER = re.compile(r'^\[\s*statedef\s+(-?\d+)\s*\]$', re.I)
CONTROLLER = re.compile(r'^\[\s*state\b([^\]]*)\]$', re.I)
IDENTITY_SYMBOLS = {'p2name', 'p1name', 'p3name', 'p4name', 'p5name', 'p6name', 'p7name', 'p8name',
                    'authorname', 'name', 'displayname'}
VAR_WRITE_FIELD = re.compile(r'^var\(\s*(\d+)\s*\)$', re.I)
VAR_TOKEN = re.compile(r'\bvar\s*\(', re.I)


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


def walk_expression(node, scope=None, identity_out=None, var_reads_out=None, strings_out=None):
    """Walk a parsed expression AST once; record identity symbols and var reads."""
    identity_out = identity_out if identity_out is not None else []
    var_reads_out = var_reads_out if var_reads_out is not None else []
    strings_out = strings_out if strings_out is not None else []
    kind = node.get('kind')
    args = node.get('args') or []
    if kind == 'redirect' and len(args) >= 2:
        target = canonical_target(args[0])
        walk_expression(args[0], scope, identity_out, var_reads_out, strings_out)
        walk_expression(args[1], target, identity_out, var_reads_out, strings_out)
        return {'identity': identity_out, 'varReads': var_reads_out, 'stringLiterals': strings_out}
    if kind == 'symbol':
        name = str(node.get('value')).lower()
        if name in IDENTITY_SYMBOLS:
            identity_out.append({'symbol': name, 'scope': scope})
    if kind == 'string':
        strings_out.append(True)
    if kind == 'call' and str(node.get('value')).lower() == 'var' and len(args) == 1:
        arg = args[0]
        if arg.get('kind')=='number' and re.fullmatch(r'[+\-]?\d+',str(arg.get('value'))):
            var_reads_out.append({'slot':int(arg['value']),'scope':scope})
    for child in args:
        if isinstance(child, dict):
            walk_expression(child, scope, identity_out, var_reads_out, strings_out)
    return {'identity': identity_out, 'varReads': var_reads_out, 'stringLiterals': strings_out}


def parse_def_files(members, resolved):
    controllers = []
    for entry in resolved:
        member = entry['member']
        if member is None:
            continue
        lines = physical_lines(decode_names(members[member]))
        current_state = None
        index = 1
        while index <= len(lines):
            code = lines[index - 1].split(';', 1)[0].strip()
            if not code:
                index += 1
                continue
            header = HEADER.match(code)
            if header:
                current_state = int(header.group(1))
                index += 1
                continue
            ctrl = CONTROLLER.match(code)
            if ctrl:
                start_line = index
                entries = []
                index += 1
                while index <= len(lines):
                    body = lines[index - 1].split(';', 1)[0].strip()
                    if body.startswith('['):
                        break
                    if '=' in body:
                        key, value = (part.strip() for part in body.split('=', 1))
                        entries.append((key.lower(), value))
                    index += 1
                controllers.append({
                    'member': member, 'file': member.rsplit('/', 1)[-1],
                    'line': start_line, 'state': current_state,
                    'entries': entries,
                })
                continue
            if code.startswith('['):
                current_state = None
            index += 1
    return controllers


def analyze_controller(ctl):
    fields = dict(ctl['entries'])
    controller_type = fields.get('type', '').lower()
    identity_groups = []
    parse_errors = []
    all_reads = []
    total_string_literals = 0
    for key, value in ctl['entries']:
        if not isinstance(value, str):
            continue
        looks_trigger = key.startswith('trigger')
        needs_parse = looks_trigger or 'var(' in value.lower() or any(
            symbol in value.lower() for symbol in IDENTITY_SYMBOLS)
        if not needs_parse:
            continue
        try:
            doc = parse_expression(value).document()
        except Exception:
            if looks_trigger:
                parse_errors.append({'field': key, 'identityRelevant': False})
            continue
        identity_hits, var_reads, strings = [], [], []
        walk_expression(doc, None, identity_hits, var_reads, strings)
        if looks_trigger and identity_hits:
            identity_groups.append({
                'field': key,
                'identitySymbols': sorted({(h['symbol'], h['scope']) for h in identity_hits},
                                           key=lambda x: (x[0], x[1] or '')),
                'stringLiteralCount': len(strings),
                'varReadsInGroup': sorted({(r['slot'], r['scope']) for r in var_reads},
                                          key=lambda x: (x[0], x[1] or '')),
            })
            total_string_literals += len(strings)
        for read in var_reads:
            all_reads.append({'field': key, 'slot': read['slot'], 'scope': read['scope']})
    writes = []
    for key, value in ctl['entries']:
        if key.startswith('trigger'):
            continue
        match = VAR_WRITE_FIELD.match(key)
        if match and controller_type in ('varset', 'varadd'):
            redirect_id = fields.get('redirectid')
            writes.append({'slot': int(match.group(1)),
                           'scope': ('redirectid:' + (redirect_id if re.fullmatch(r'[+\-]?\d+',redirect_id) else 'dynamic')) if redirect_id else None,
                           'operation': controller_type,
                           'valueIsLiteralInteger': bool(re.fullmatch(r'-?\d+', value.strip()))})
    return {
        'file': ctl['file'], 'member': ctl['member'], 'line': ctl['line'],
        'state': ctl['state'], 'controller': controller_type,
        'identityGroups': identity_groups,
        'stringLiteralCount': total_string_literals,
        'varWrites': writes,
        'varReads': all_reads,
        'parseErrorCount': len(parse_errors),
    }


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
    controllers = [analyze_controller(c) for c in parse_def_files(members, resolved)]

    identity_rows = [c for c in controllers if c['identityGroups']]
    symbol_counts = Counter()
    scope_counts = Counter()
    identity_sites = []
    for c in identity_rows:
        for group in c['identityGroups']:
            for symbol, scope in group['identitySymbols']:
                symbol_counts[symbol] += 1
                scope_counts['local' if scope is None else 'redirected'] += 1
                identity_sites.append({
                    'file': c['file'], 'line': c['line'], 'state': c['state'],
                    'controller': c['controller'], 'field': group['field'],
                    'symbol': symbol, 'scope': scope,
                    'stringLiteralCount': group['stringLiteralCount'],
                })

    # Candidate controllers: identity predicates plus local/any var writes.
    candidates = []
    for c in identity_rows:
        if not c['varWrites']:
            continue
        candidates.append({
            'file': c['file'], 'line': c['line'], 'state': c['state'],
            'controller': c['controller'],
            'writtenSlots': sorted({w['slot'] for w in c['varWrites']}),
            'writeScopes': sorted({str(w['scope']) for w in c['varWrites']}),
            'identityGroups': [{
                'field': g['field'],
                'identitySymbols': [f'{s}:{sc or "local"}' for s, sc in g['identitySymbols']],
                'stringLiteralCount': g['stringLiteralCount'],
            } for g in c['identityGroups']],
            'totalStringLiteralsInIdentityGroups': c['stringLiteralCount'],
        })

    candidate_slots = sorted({slot for c in candidates for slot in c['writtenSlots']})
    slot_flows = []
    for slot in candidate_slots:
        local_reads = []
        redirected_reads = []
        for c in controllers:
            for read in c['varReads']:
                if read['slot'] != slot:
                    continue
                row = {'file': c['file'], 'line': c['line'], 'state': c['state'],
                       'controller': c['controller'], 'field': read['field'],
                       'scope': read['scope'],
                       'context': 'trigger' if read['field'].startswith('trigger') else 'value'}
                if read['scope'] is None:
                    local_reads.append(row)
                else:
                    redirected_reads.append(row)
        global_consumers = [
            row for row in local_reads
            if row['state'] is not None and row['state'] < 0
        ]
        candidate_writers = [
            {'file': c['file'], 'line': c['line'], 'state': c['state'],
             'controller': c['controller']}
            for c in candidates if slot in c['writtenSlots']
        ]
        slot_flows.append({
            'slot': slot,
            'candidateWriters': candidate_writers,
            'localReadCount': len(local_reads),
            'redirectedReadCount': len(redirected_reads),
            'globalConsumerCount': len(global_consumers),
            'globalConsumers': global_consumers,
            'localReadStates': sorted({r['state'] for r in local_reads if r['state'] is not None}),
            'redirectScopes': dict(sorted(Counter(
                r['scope'] for r in redirected_reads).items())),
            'redirectedReadStates': sorted({r['state'] for r in redirected_reads
                                            if r['state'] is not None}),
        })

    return {
        'schemaVersion': 1,
        'tool': 'R19C identity predicate corpus audit',
        'purpose': 'Derived metadata only: identity predicate sites, scopes, trigger groups and slot-flow counts; no source text or name/author literals.',
        'archive': {'sha256': digest, 'bytes': len(raw)},
        'definition': {'member': def_member, 'sha256': sha256_bytes(members[def_member])},
        'counts': {
            'sourceFilesResolved': len([r for r in resolved if r['member']]),
            'controllersScanned': len(controllers),
            'controllersWithIdentityTriggers': len(identity_rows),
            'identitySiteCount': len(identity_sites),
            'identitySymbolCounts': dict(sorted(symbol_counts.items())),
            'identityScopeCounts': dict(sorted(scope_counts.items())),
            'identityTriggerStringLiterals': sum(c['stringLiteralCount'] for c in identity_rows),
            'candidateFlagControllers': len(candidates),
            'candidateSlots': candidate_slots,
        },
        'identitySites': identity_sites,
        'candidateFlagControllers': candidates,
        'slotFlows': slot_flows,
        'notes': [
            'Identity symbols are collected from real AST nodes, preserving redirect scope.',
            'String literal values are never emitted; only counts.',
            'Candidate flag controllers are discovered generically (identity trigger + var write); no slot index or state number is hardcoded.',
            'Slot reads distinguish local reads (scope null) from redirected reads; global consumers are local reads in negative states.',
        ],
    }


def validate_identity_table(records, required_symbols=()):
    """Validate a proposed reusable identity table against missing/ambiguity gates."""
    errors = []
    seen_seats = set()
    resolved = {}
    required = set(required_symbols)
    if not isinstance(records, list) or not records:
        return {'ok': False, 'errors': ['missing-identity-table'], 'resolved': {}}
    for idx, rec in enumerate(records):
        if not isinstance(rec, dict):
            errors.append(f'record-{idx}:invalid-record')
            continue
        seat = rec.get('seat')
        if not isinstance(seat, int) or isinstance(seat, bool) or seat < 0:
            errors.append(f'record-{idx}:missing-or-invalid-seat')
            continue
        if seat in seen_seats:
            errors.append(f'seat-{seat}:duplicate-seat-ambiguous')
            continue
        seen_seats.add(seat)
        character_key = rec.get('characterKey')
        if not isinstance(character_key, str) or not character_key:
            errors.append(f'seat-{seat}:missing-character-key')
        name = rec.get('name')
        if not isinstance(name, str) or name == '':
            errors.append(f'seat-{seat}:missing-name')
        elif name.strip() != name:
            errors.append(f'seat-{seat}:ambiguous-name-whitespace')
        author = rec.get('author')
        if author is not None and not isinstance(author, str):
            errors.append(f'seat-{seat}:invalid-author')
        elif 'authorname' in required and author is None:
            errors.append(f'seat-{seat}:missing-author-for-predicate')
        display = rec.get('displayName', name)
        if not isinstance(display, str):
            errors.append(f'seat-{seat}:invalid-display-name')
        provenance = rec.get('source')
        if not isinstance(provenance, dict) or not provenance.get('definitionSha256'):
            errors.append(f'seat-{seat}:missing-definition-provenance')
        resolved[seat] = {
            'seat': seat, 'characterKey': character_key, 'name': name,
            'author': author, 'displayName': display,
            'authorPresent': author is not None,
        }
    return {'ok': not errors, 'errors': errors, 'resolved': resolved}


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
    print(json.dumps({'counts': result['counts'], 'slotFlows': result['slotFlows']},
                     ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
