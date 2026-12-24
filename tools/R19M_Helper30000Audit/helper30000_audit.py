#!/usr/bin/env python3
"""Read-only, desensitized dependency audit for helper ID 30000 in the
authorized original archive.

Only derived metadata is emitted: state/file/line coordinates, controller
kinds, redacted expression trees, counts, scopes, and a dependency graph.
String literals (command names, helper name, character/author literals), raw
archive paths, source excerpts and extracted assets are never written.

Run from the repository root:
  python -B tools/R19M_Helper30000Audit/helper30000_audit.py \
      --archive <authorized-archive.zip> \
      --out docs/r19m/helper30000-corpus-evidence.json \
      --graph-out docs/r19m/helper30000-dependency-graph.json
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

TOOL = 'R19M_Helper30000Audit'
PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
EXPECTED_ARCHIVE_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
TARGET_HELPER_ID = 30000
TARGET_VAR = 59
TARGET_STATE = 30000


def sha256_bytes(raw: bytes) -> str:
    return hashlib.sha256(raw).hexdigest()


def physical_lines(text: str):
    return re.split(r'\r\n|\n|\r', text)


def normalize_fields(entries):
    return [(str(k).strip(), str(v).strip()) for k, v in entries]


def field_map(entries):
    out = {}
    for key, value in entries:
        out.setdefault(key.lower(), value)
    return out


def as_int(value):
    if isinstance(value, (int, float)):
        return int(value)
    if isinstance(value, str) and re.fullmatch(r'[+\-]?\d+', value.strip()):
        return int(value.strip())
    return None


def canonical_target(node):
    if not isinstance(node, dict):
        return '<unknown>'
    kind = node.get('kind')
    if kind == 'symbol':
        return str(node.get('value')).lower()
    if kind == 'number':
        return str(node.get('value'))
    if kind == 'call':
        return (str(node.get('value')).lower() + '(' +
                ','.join(canonical_target(a) for a in node.get('args', [])) + ')')
    return '<unknown>'


def render_redacted(node):
    """Redacted structural rendering: literal strings become <str>."""
    if not isinstance(node, dict):
        return '<unknown>'
    kind = node.get('kind')
    args = node.get('args') or []
    if kind == 'number':
        return str(node.get('value'))
    if kind == 'string':
        return '<str>'
    if kind == 'symbol':
        return str(node.get('value')).lower()
    if kind == 'call':
        return str(node.get('value')).lower() + '(' + ','.join(render_redacted(a) for a in args) + ')'
    if kind == 'redirect':
        if len(args) >= 2:
            return render_redacted(args[0]) + ' -> ' + render_redacted(args[1])
        return 'redirect(' + ','.join(render_redacted(a) for a in args) + ')'
    if kind == 'unary':
        return '(' + str(node.get('value')) + ' ' + ' '.join(render_redacted(a) for a in args) + ')'
    if kind == 'binary':
        return '(' + (' ' + str(node.get('value')) + ' ').join(render_redacted(a) for a in args) + ')'
    if kind == 'legacy-animelem':
        return 'animelem(' + ','.join(render_redacted(a) for a in args) + ')'
    if 'value' in node:
        return str(kind) + '(' + str(node.get('value')) + ':' + ','.join(render_redacted(a) for a in args) + ')'
    return str(kind) + '(' + ','.join(render_redacted(a) for a in args) + ')'


def parse_trigger_ast(value):
    return parse_expression(value).document()


def summarize_triggers(entries):
    """Compile MUGEN trigger grouping: repeated same-key = AND,
    different triggerN = OR, triggerall = AND guard.
    """
    parsed = []
    parse_errors = []
    for key, value in entries:
        lk = key.lower()
        if not (lk == 'triggerall' or re.fullmatch(r'trigger\d+', lk)):
            continue
        try:
            doc = parse_trigger_ast(value)
            parsed.append((lk, doc))
        except Exception as exc:  # noqa: BLE001
            parse_errors.append({'field': lk, 'error': type(exc).__name__})
    triggerall = [doc for key, doc in parsed if key == 'triggerall']
    groups = defaultdict(list)
    for key, doc in parsed:
        if key != 'triggerall':
            groups[key].append(doc)

    def branch_summary(docs):
        return ' && '.join(render_redacted(d) for d in docs)

    branches = []
    for key in sorted(groups, key=lambda k: int(k[6:]) if k[6:].isdigit() else 10 ** 9):
        docs = groups[key]
        branches.append({
            'field': key,
            'expr': branch_summary(docs),
            'exprCount': len(docs),
            'commandMentions': sum(count_symbol_named(d, 'command') for d in docs),
            'stringLiteralCount': sum(count_strings(d) for d in docs),
            'symbols': sorted(set(collect_symbols(docs))),
        })
    guard = branch_summary(triggerall) if triggerall else None
    if guard is not None:
        condition = '(' + guard + ')' + (' && (' + ' || '.join(b['expr'] for b in branches) + ')' if branches else '')
    elif branches:
        condition = ' || '.join('(' + b['expr'] + ')' for b in branches)
    else:
        condition = None
    return {
        'triggerAll': guard,
        'triggerAllExprCount': len(triggerall),
        'branches': branches,
        'branchCount': len(branches),
        'condition': condition,
        'parseErrors': parse_errors,
    }


def count_calls(node, name):
    if not isinstance(node, dict):
        return 0
    total = 1 if node.get('kind') == 'call' and str(node.get('value')).lower() == name else 0
    for arg in node.get('args') or []:
        total += count_calls(arg, name)
    return total


def count_symbol_named(node, name):
    if not isinstance(node, dict):
        return 0
    total = 1 if node.get('kind') == 'symbol' and str(node.get('value')).lower() == name else 0
    for arg in node.get('args') or []:
        total += count_symbol_named(arg, name)
    return total


def count_strings(node):
    if not isinstance(node, dict):
        return 0
    total = 1 if node.get('kind') == 'string' else 0
    for arg in node.get('args') or []:
        total += count_strings(arg)
    return total


def collect_symbols(docs):
    out = set()

    def walk(node):
        if not isinstance(node, dict):
            return
        if node.get('kind') == 'symbol':
            out.add(str(node.get('value')).lower())
        for arg in node.get('args') or []:
            walk(arg)

    for doc in docs:
        walk(doc)
    return out


def walk_ast(node, scope, sink):
    """Collect var/sysvar reads and helper predicate call occurrences."""
    if not isinstance(node, dict):
        return
    kind = node.get('kind')
    args = node.get('args') or []
    if kind == 'redirect' and len(args) >= 2:
        target = canonical_target(args[0])
        walk_ast(args[0], scope, sink)
        walk_ast(args[1], target, sink)
        return
    if kind == 'call':
        fn = str(node.get('value')).lower()
        if fn in ('var', 'fvar', 'sysvar', 'sysfvar') and len(args) == 1:
            slot = as_int(args[0].get('value')) if args[0].get('kind') == 'number' else None
            if slot is not None:
                sink['varReads'].append({'fn': fn, 'slot': slot, 'scope': scope})
        if fn in ('helper', 'numhelper', 'ishelper', 'numexplod'):
            sink['predicates'].append({
                'fn': fn,
                'args': [render_redacted(a) for a in args],
                'scope': scope,
            })
    if kind == 'symbol':
        name = str(node.get('value')).lower()
        if name in ('ishelper',):
            sink['bareSymbols'].append({'symbol': name, 'scope': scope})
    for arg in args:
        walk_ast(arg, scope, sink)


def parse_and_sink(value):
    sink = {'varReads': [], 'predicates': [], 'bareSymbols': []}
    try:
        doc = parse_expression(value).document()
    except Exception as exc:  # noqa: BLE001
        return sink, type(exc).__name__
    walk_ast(doc, None, sink)
    return sink, None


def load_archive(archive: Path):
    raw = archive.read_bytes()
    digest = sha256_bytes(raw)
    if digest != EXPECTED_ARCHIVE_SHA256:
        raise ValueError(f'archive SHA256 mismatch: {digest}')
    with zipfile.ZipFile(archive) as zf:
        members = {name: zf.read(name) for name in zf.namelist() if not name.endswith('/')}
    names = set(members)
    def_member = next(n for n in sorted(names)
                      if n.rsplit('/', 1)[-1].lower() == 'terry-kof98.def')
    sections = sa.parse_def(sa.decode_names(members[def_member]))
    resolved = sa.ordered_state_files(sections, def_member, names)
    controllers = ia.parse_def_files(members, resolved)
    states, edges = sa.parse_source(members, resolved)
    return {
        'raw': raw, 'sha256': digest, 'members': members, 'names': names,
        'def_member': def_member, 'sections': sections, 'resolved': resolved,
        'controllers': controllers, 'states': states, 'edges': edges,
    }


def site_identity(ctl):
    return {'state': ctl['state'], 'file': ctl['file'], 'line': ctl['line'],
            'controller': field_map(ctl['entries']).get('type', '').lower()}


def analyze(data):
    controllers = data['controllers']
    resolved = data['resolved']
    summary = {
        'controllers': len(controllers),
        'helperControllers': 0,
        'helper30000CreationSites': 0,
        'state30000DefinitionSites': 0,
        'var59WriteSites': 0,
        'var59ReadOccurrences': 0,
        'var59ReadFieldSites': 0,
        'predicateCallSites': {},
        'parseErrors': 0,
    }
    writes = []
    helper_creation = []
    state_defs = defaultdict(list)
    for st in data['states']:
        if st['id'] in (-1, 0, 30000, 5900):
            entries = {str(k).lower(): v for k, v in (st.get('entries') or {}).items()}
            state_defs[st['id']].append({
                'state': st['id'],
                'file': st['file'],
                'line': st['line'],
                'headerKeys': sorted(entries),
                'fields': {k: entries[k] for k in ('type', 'physics', 'movetype', 'ctrl', 'anim')
                           if k in entries},
                'controllerCount': len(st['controllers']),
            })
    if state_defs[30000]:
        summary['state30000DefinitionSites'] = len(state_defs[30000])

    var_reads = []
    var_read_sites = 0
    var_read_field_keys = set()
    predicate_occ = Counter()
    predicate_controller_sites = defaultdict(set)
    var_write_details = []
    guard_controllers = []
    helper_controllers = []

    for ctl in controllers:
        entries = normalize_fields(ctl['entries'])
        fields = field_map(entries)
        ctype = fields.get('type', '').lower()
        if ctype == 'helper':
            summary['helperControllers'] += 1
            helper_controllers.append(ctl)
            stateno = as_int(fields.get('stateno'))
            hid = as_int(fields.get('id'))
            if stateno == TARGET_HELPER_ID or hid == TARGET_HELPER_ID:
                safe_fields = {}
                for key in ('type', 'helpertype', 'stateno', 'id', 'pos', 'keyctrl',
                            'pausemovetime', 'supermovetime', 'helpertype'):
                    if key in fields:
                        safe_fields[key] = fields[key]
                if 'name' in fields:
                    safe_fields['name'] = '<redacted>'
                helper_creation.append({
                    **site_identity(ctl),
                    'fields': safe_fields,
                    'triggerSummary': summarize_triggers(entries),
                })
                summary['helper30000CreationSites'] += 1

        site_sink = {'varReads': [], 'predicates': [], 'bareSymbols': []}
        site_parse_errors = []
        for key, value in entries:
            lk = key.lower()
            if not value:
                continue
            looks_expr = (lk == 'triggerall' or re.fullmatch(r'trigger\d+', lk)
                          or 'var(' in value.lower() or 'fvar(' in value.lower()
                          or 'sysvar(' in value.lower() or 'helper(' in value.lower()
                          or 'ishelper' in value.lower() or 'numhelper' in value.lower())
            if not looks_expr:
                continue
            sink, err = parse_and_sink(value)
            for r in sink['varReads']:
                site_sink['varReads'].append({**r, 'field': lk})
            for p in sink['predicates']:
                site_sink['predicates'].append({**p, 'field': lk})
            for b in sink['bareSymbols']:
                site_sink['bareSymbols'].append({**b, 'field': lk})
            if err and (lk == 'triggerall' or re.fullmatch(r'trigger\d+', lk)):
                site_parse_errors.append({'field': lk, 'error': err})

        if site_parse_errors:
            summary['parseErrors'] += len(site_parse_errors)

        has_target_var_field = False
        for read in site_sink['varReads']:
            if read['slot'] == TARGET_VAR:
                var_reads.append({**site_identity(ctl), 'scope': read['scope'],
                                  'fn': read['fn'], 'field': read['field']})
                has_target_var_field = True
        if has_target_var_field:
            for read in site_sink['varReads']:
                if read['slot'] == TARGET_VAR:
                    var_read_field_keys.add((ctl['state'], ctl['file'], ctl['line'], read['field']))

        for pred in site_sink['predicates']:
            fn = pred['fn']
            arg0 = pred['args'][0] if pred['args'] else ''
            if fn == 'helper' and arg0 == str(TARGET_HELPER_ID):
                key = 'helper(30000)'
            elif fn == 'numhelper' and arg0 == str(TARGET_HELPER_ID):
                key = 'numhelper(30000)'
            elif fn == 'ishelper' and arg0 == str(TARGET_HELPER_ID):
                key = 'ishelper(30000)'
            elif fn == 'ishelper':
                key = 'ishelper'
            else:
                continue
            predicate_occ[key] += 1
            predicate_controller_sites[key].add((ctl['state'], ctl['file'], ctl['line']))
        for bare in site_sink['bareSymbols']:
            key = 'ishelper-bare'
            predicate_occ[key] += 1
            predicate_controller_sites[key].add((ctl['state'], ctl['file'], ctl['line']))

        # Collect var(59) writes and State -1 guards.
        for key, value in entries:
            lk = key.lower()
            m = re.fullmatch(r'var\(\s*(\d+)\s*\)', lk)
            if m and int(m.group(1)) == TARGET_VAR and ctype in ('varset', 'varadd'):
                rhs_summary = None
                literal = as_int(value)
                try:
                    rhs_doc = parse_expression(value).document()
                    rhs_summary = render_redacted(rhs_doc)
                except Exception:  # noqa: BLE001
                    rhs_doc = None
                redirect_reads = []
                if rhs_doc is not None:
                    sink = {'varReads': [], 'predicates': [], 'bareSymbols': []}
                    walk_ast(rhs_doc, None, sink)
                    redirect_reads = [
                        {'fn': r['fn'], 'slot': r['slot'], 'scope': r['scope']}
                        for r in sink['varReads'] if r['slot'] == TARGET_VAR
                    ]
                if ctype == 'varset' and ctl['state'] == 30000 and literal in (-1, 1):
                    kind = 'helper_local_literal'
                elif ctype == 'varset' and ctl['state'] == -1 and redirect_reads:
                    kind = 'root_sync_from_helper'
                else:
                    kind = 'other_var59_write'
                detail = {
                    **site_identity(ctl),
                    'kind': kind,
                    'literal': literal,
                    'rhsSummary': rhs_summary,
                    'rhsRedirectReads': redirect_reads,
                    'ignorehitpause': fields.get('ignorehitpause'),
                    'triggerSummary': summarize_triggers(entries),
                    'var59ReadsInController': [
                        {'field': r['field'], 'scope': r['scope']}
                        for r in site_sink['varReads'] if r['slot'] == TARGET_VAR
                    ],
                }
                var_write_details.append(detail)
                summary['var59WriteSites'] += 1
            if lk == 'trigger1' or re.fullmatch(r'trigger\d+', lk) or lk == 'triggerall':
                if 'ishelper(30000)' in value.lower().replace(' ', ''):
                    guard_controllers.append({
                        **site_identity(ctl),
                        'triggerSummary': summarize_triggers(entries),
                    })

    summary['var59ReadOccurrences'] = len(var_reads)
    var_read_sites = len(var_read_field_keys)
    summary['var59ReadFieldSites'] = var_read_sites
    summary['predicateCallSites'] = {
        key: {'occurrences': predicate_occ[key], 'controllerSites': len(predicate_controller_sites[key])}
        for key in sorted(predicate_occ)
    }

    # De-duplicate guard list by coordinate (a controller may quote it in multiple triggers).
    seen_guard = set()
    guards = []
    for g in guard_controllers:
        ident = (g['state'], g['file'], g['line'])
        if ident in seen_guard:
            continue
        seen_guard.add(ident)
        guards.append(g)

    # var59 scope/state counts.
    scope_counts = Counter(r['scope'] or 'local' for r in var_reads)
    by_state_scope = Counter((r['state'], r['scope'] or 'local') for r in var_reads)
    read_states = sorted({r['state'] for r in var_reads})

    # State 30000 controllers in order.
    state30000_controllers = []
    for ctl in controllers:
        if ctl['state'] != 30000:
            continue
        entries = normalize_fields(ctl['entries'])
        fields = field_map(entries)
        state30000_controllers.append({
            'line': ctl['line'],
            'file': ctl['file'],
            'controller': fields.get('type', '').lower(),
            'triggerSummary': summarize_triggers(entries),
            'fieldsRedacted': {
                k: (v if k not in ('name', 'value2') else '<redacted>')
                for k, v in fields.items()
                if k not in ('type',) and not k.startswith('trigger')
            },
        })

    # State 5900 VarRangeSet resets and DEF intpersistindex.
    def_sections = data['sections']
    def_data = [(k.lower(), v) for k, v in def_sections.get('data', [])]
    def_intpersist_present = any(k == 'intpersistindex' for k, v in def_data)
    resets_5900 = []
    for ctl in controllers:
        if ctl['state'] != 5900:
            continue
        fields = field_map(normalize_fields(ctl['entries']))
        if fields.get('type', '').lower() == 'varrangeset':
            resets_5900.append({
                **site_identity(ctl),
                'first': as_int(fields.get('first')),
                'last': as_int(fields.get('last')),
                'value': as_int(fields.get('value')),
                'fvalue': as_int(fields.get('fvalue')),
                'effectiveRange': [0, 59] if as_int(fields.get('first')) is None and as_int(fields.get('last')) is None else None,
                'triggerSummary': summarize_triggers(normalize_fields(ctl['entries'])),
            })

    # Helper creation controller ordering relative to sync inside State -1.
    state_minus1_lines = sorted(c['line'] for c in controllers if c['state'] == -1 and c['file'] == 'Terry.cmd')
    creation_line = helper_creation[0]['line'] if helper_creation else None
    sync_line = next((w['line'] for w in var_write_details if w['kind'] == 'root_sync_from_helper'), None)

    # Sanity checks.
    if summary['helper30000CreationSites'] > 1:
        # Still report all; graph will list each.
        pass

    resolved_summary = [{'key': r['key'], 'resolved': r['member'] is not None} for r in resolved]
    state_file_roles = {r['key']: (r['member'].rsplit('/', 1)[-1] if r['member'] else None) for r in resolved}

    corpus = {
        'schemaVersion': 1,
        'tool': TOOL,
        'purpose': 'Read-only desensitized corpus audit of helper 30000 creation, var(59) writes and root State -1 sync',
        'referencePin': PIN,
        'archive': {
            'sha256': data['sha256'],
            'allowedArchiveOnly': True,
            'emitsStringLiterals': False,
            'emitsSourceExcerpts': False,
            'emitsAssets': False,
        },
        'definition': {'resolved': True, 'stateFiles': resolved_summary, 'stateFileRoles': state_file_roles},
        'summary': summary,
        'creation': {
            'sites': helper_creation,
            'stateMinus1ControllersBeforeCreation': sum(1 for line in state_minus1_lines if line < (creation_line or 0)),
            'syncAfterCreationSameState': bool(creation_line and sync_line and sync_line > creation_line),
        },
        'stateDefinitions': {
            'minus1': state_defs[-1],
            'zero': state_defs[0],
            'target': state_defs[30000],
            'roundIntro5900': state_defs[5900],
        },
        'state30000': {
            'controllersInOrder': state30000_controllers,
            'entryFields': state_defs[30000][0]['fields'] if state_defs[30000] else None,
        },
        'var59': {
            'writes': var_write_details,
            'reads': {
                'occurrences': len(var_reads),
                'fieldSites': var_read_sites,
                'scopeCounts': dict(sorted(scope_counts.items())),
                'states': read_states,
                'stateCount': len(read_states),
                'byStateScope': [
                    {'state': s, 'scope': sc, 'count': n}
                    for (s, sc), n in sorted(by_state_scope.items(), key=lambda kv: (kv[0][0], kv[0][1]))
                ],
            },
            'guardsInStateMinus1': guards,
        },
        'roundLifecycle': {
            'defHasIntPersistIndex': def_intpersist_present,
            'effectiveIntPersistIndex': 'MaxInt32 (engine default; resetRound clears var slots below it)' if not def_intpersist_present else 'definition-provided',
            'state5900VarRangeSets': resets_5900,
            'helper30000ControllerFields': {
                'pausemovetime': as_int(helper_creation[0]['fields'].get('pausemovetime')) if helper_creation else None,
                'supermovetime': as_int(helper_creation[0]['fields'].get('supermovetime')) if helper_creation else None,
            },
        },
        'evidenceGrade': 'static-source-metadata',
        'limitations': [
            'Corpus metadata only; no engine run over the original archive.',
            'Command literal names are counted and redacted, never emitted.',
            'Reachability of individual command branches is not evaluated here.',
        ],
    }

    graph = build_graph(corpus)
    return corpus, graph


def build_graph(corpus):
    nodes = []
    edges = []

    def node(nid, kind, label, **meta):
        nodes.append({'id': nid, 'kind': kind, 'label': label, **meta})

    def edge(src, dst, relation, **meta):
        edges.append({'from': src, 'to': dst, 'relation': relation, **meta})

    node('root_state_minus1_clock', 'scheduler', 'Root State -1 per-tick execution (non-paused, keyctrl[0])',
         evidence='native-anchor+metadata')
    node('helper_30000_birth', 'creation', 'Helper ID 30000 birth controller (State -1)',
         state=-1, line=corpus['creation']['sites'][0]['line'] if corpus['creation']['sites'] else None,
         evidence='metadata+fixed-source-derived')
    node('numhelper_30000', 'predicate', 'NumHelper(30000): live slot count for own playerNo (skips CSF_destroy)',
         callSites=corpus['summary']['predicateCallSites'].get('numhelper(30000)', {}),
         evidence='native-function-measured')
    node('helper_lookup_30000', 'predicate', 'Helper(30000): oldest live creationOrder match for own playerNo',
         callSites=corpus['summary']['predicateCallSites'].get('helper(30000)', {}),
         evidence='native-function-measured')
    node('helper_slot_pool', 'runtime', 'Per-player helper slot pool (reuse lowest helperIndex<0; append else; HelperMax)',
         evidence='native-function-measured')
    node('helper_30000_state', 'state', 'Helper State 30000 (movetype A, ctrl 0)',
         evidence='metadata')
    node('command_buffer_helper', 'input', 'Helper own command buffer (keyctrl=1; allocated lazily in tick; empty on birth tick)',
         evidence='fixed-source-derived')
    node('helper_var59', 'variable', 'Helper-local var(59)',
         writes=corpus['summary']['var59WriteSites'], evidence='metadata')
    node('root_var59', 'variable', 'Root-local var(59)',
         reads=corpus['var59']['reads']['occurrences'], evidence='metadata')
    node('root_sync_minus1', 'controller', 'Root State -1 VarSet sync (ignorehitpause=1)',
         line=next((w['line'] for w in corpus['var59']['writes'] if w['kind'] == 'root_sync_from_helper'), None),
         evidence='metadata+fixed-source-derived')
    node('destroy_self', 'lifecycle', 'Helper DestroySelf when root,var(59) truthy',
         evidence='fixed-source-derived')
    node('helper_state_minus1_guard', 'controller', 'State -1 guards redirect helper back to State 30000',
         sites=len(corpus['var59']['guardsInStateMinus1']), evidence='metadata')
    node('root_state0_turn', 'consumer', 'Root State 0 Turn and root AI gates consuming var(59)',
         readScopes=corpus['var59']['reads']['scopeCounts'], evidence='metadata')
    node('round_reset', 'lifecycle', 'Round reset: destroy non-preserve helpers; clear root var below intPersistIndex',
         defHasIntPersistIndex=corpus['roundLifecycle']['defHasIntPersistIndex'],
         state5900Resets=len(corpus['roundLifecycle']['state5900VarRangeSets']),
         evidence='metadata+fixed-source-derived')
    node('teamside_playerNo', 'relationship', 'PlayerNo (link key) vs TeamSide (birth copy only)',
         evidence='fixed-source-derived')
    node('pause_gate', 'scheduler', 'Pause/SuperPause per-char pauseBool; helper MaxInt movetime persists',
         evidence='fixed-source-derived')

    # Creation gating.
    edge('root_state_minus1_clock', 'helper_30000_birth', 'executes')
    edge('numhelper_30000', 'helper_30000_birth', 'gates', negated=True, group='trigger1 (AND)')
    edge('root_var59', 'helper_30000_birth', 'gates', negated=True, group='trigger1 (AND)')
    edge('helper_30000_birth', 'helper_slot_pool', 'allocates')
    edge('helper_slot_pool', 'helper_30000_state', 'initializes', state=30000)
    edge('helper_30000_birth', 'command_buffer_helper', 'keyctrl=1 opts into own cmd buffer', lazy=True)
    edge('command_buffer_helper', 'helper_30000_state', 'gates Command triggers')

    # Helper-local writes.
    edge('command_buffer_helper', 'helper_var59', 'writes', value=-1,
         branches=next((w['triggerSummary']['branchCount'] for w in corpus['var59']['writes'] if w['kind'] == 'helper_local_literal' and w['literal'] == -1), None))
    edge('helper_var59', 'helper_var59', 'gates', value=1, note='!var(59) triggerall guard on +1 write')
    edge('root_var59', 'helper_var59', 'gates', value=1, negated=True, note='!root,var(59) triggerall guard on +1 write')
    edge('command_buffer_helper', 'helper_var59', 'writes', value=1,
         branches=next((w['triggerSummary']['branchCount'] for w in corpus['var59']['writes'] if w['kind'] == 'helper_local_literal' and w['literal'] == 1), None))

    # Root sync path.
    edge('root_state_minus1_clock', 'root_sync_minus1', 'executes')
    edge('root_sync_minus1', 'root_var59', 'writes')
    edge('root_var59', 'root_sync_minus1', 'gates', negated=True, note='!IsHelper (root only)')
    edge('numhelper_30000', 'root_sync_minus1', 'gates')
    edge('helper_lookup_30000', 'root_sync_minus1', 'selects')
    edge('helper_var59', 'root_sync_minus1', 'reads', via='helper(30000),var(59); truthy gate')
    edge('helper_lookup_30000', 'helper_var59', 'reads_first_oldest_live')
    edge('helper_slot_pool', 'numhelper_30000', 'counts')
    edge('helper_slot_pool', 'helper_lookup_30000', 'orders')
    edge('teamside_playerNo', 'helper_lookup_30000', 'scopes_by_playerNo_not_teamside')

    # Root consumption.
    edge('root_var59', 'root_state0_turn', 'read')

    # Destruction and lifecycle.
    edge('root_var59', 'destroy_self', 'gates', note='root,var(59) truthy')
    edge('helper_30000_state', 'destroy_self', 'executes_in_order')
    edge('destroy_self', 'helper_lookup_30000', 'excludes', via='CSF_destroy')
    edge('destroy_self', 'numhelper_30000', 'excludes', via='CSF_destroy')
    edge('destroy_self', 'helper_slot_pool', 'frees_slot_next_update')
    edge('helper_state_minus1_guard', 'helper_30000_state', 'redirects_states_back')
    edge('helper_30000_state', 'helper_state_minus1_guard', 'enables_guard_via_ishelper(30000)')

    # Round reset / pause / side.
    edge('round_reset', 'root_var59', 'clears', note='varRangeSet(0,intPersistIndex-1,0)')
    edge('round_reset', 'helper_slot_pool', 'destroys_non_preserve')
    edge('round_reset', 'helper_var59', 'clears_on_new_helper_init', note='fresh map via init()')
    edge('pause_gate', 'root_state_minus1_clock', 'skips_when_root_pauseBool')
    edge('pause_gate', 'helper_30000_state', 'does_not_pause_helper_maxint_movetime')
    edge('teamside_playerNo', 'helper_slot_pool', 'copies_teamside_at_birth')
    edge('teamside_playerNo', 'root_var59', 'no_edge_from_teamside_or_facing')

    # Explicit negative/absent edges to document independence.
    non_edges = [
        {'between': ['teamside_or_facing', 'root_var59'], 'effect': 'none: sync/lookup keyed by playerNo, helper State 30000 has no teamside/facing trigger'},
        {'between': ['teamside_or_facing', 'helper_lookup_30000'], 'effect': 'none: helperTrigger filters playerNo, not teamSide'},
        {'between': ['helper_var59', 'root_var59'], 'effect': 'indirect only: no automatic sharing; copy occurs solely in root State -1 controller'},
        {'between': ['root_var59', 'helper_var59'], 'effect': 'indirect destroy gate only; no value copy into helper'},
    ]
    return {
        'schemaVersion': 1,
        'tool': TOOL,
        'source': 'desensitized metadata from authorized archive; no command names or source excerpts',
        'referencePin': PIN,
        'nodes': nodes,
        'edges': edges,
        'nonEdges': non_edges,
        'graphLegend': {
            'gates': 'truthiness / numeric requirement for execution or write',
            'writes': 'assignment destination',
            'reads': 'value read',
            'selects': 'target resolution',
            'excludes': 'skipped from query',
            'evidence': 'metadata = archive-derived; fixed-source-derived = static anchor/model; native-function-measured = extracted pinned Go function executed',
        },
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--archive', required=True)
    parser.add_argument('--out', required=True)
    parser.add_argument('--graph-out', required=True)
    args = parser.parse_args()
    data = load_archive(Path(args.archive))
    corpus, graph = analyze(data)
    out = Path(args.out)
    graph_out = Path(args.graph_out)
    out.parent.mkdir(parents=True, exist_ok=True)
    graph_out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(corpus, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    graph_out.write_text(json.dumps(graph, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({'summary': corpus['summary'], 'outputs': [str(out), str(graph_out)]}, ensure_ascii=False))


if __name__ == '__main__':
    main()
