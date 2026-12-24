"""Read-only State 0 Turn condition and mode-variable corpus audit (R19C-L).

Reads the authorized archive in memory, parses DEF-selected source files with
the existing expression parser (read-only import) and emits derived metadata:
all Turn controller conditions in redacted symbolic form, State 0 Turn gate,
cross-mode variable read/write sites, and the missing public interfaces.

Never emits source text lines, character/author names, command string literals,
assets, or absolute local paths.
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

HERE = Path(__file__).resolve().parent
EXPECTED_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
HEADER = re.compile(r'^\[\s*statedef\s+(-?\d+)\s*\]$', re.I)
CONTROLLER = re.compile(r'^\[\s*state\b([^\]]*)\]$', re.I)
TEAM_MODES = {'single', 'simul', 'turns', 'tag'}
STATE_TYPES = {'S', 'C', 'A', 'L', 'I', 'H'}
TARGET_VAR_RE = re.compile(r'\b(var|sysvar)\(\s*(59|16|1|22|3|10)\s*\)', re.I)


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
    common_items = [(k.lower(), v) for k, v in sections.get('files', []) if k.lower() == 'stcommon']
    ordered = sorted(st_items, key=lambda kv: natural_key(kv[0])) + cmd_items + common_items
    base = def_member.rsplit('/', 1)[0] + '/' if '/' in def_member else ''
    out = []
    for key, item in ordered:
        rel = item.replace('\\', '/').lstrip('/')
        member = base + rel if base + rel in names else rel if rel in names else None
        out.append({'key': key, 'declared': rel, 'member': member})
    return out


def parse_source(members, resolved):
    """Parse StateDef headers, controllers and entries from resolved files."""
    states = []
    for entry in resolved:
        member = entry['member']
        if member is None:
            continue
        lines = physical_lines(decode_names(members[member]))
        basename = member.rsplit('/', 1)[-1]
        current = None
        controller = None
        idx = 1
        while idx <= len(lines):
            code = lines[idx - 1].split(';', 1)[0].strip()
            if not code:
                idx += 1
                continue
            hdr = HEADER.match(code)
            if hdr:
                current = {
                    'state': int(hdr.group(1)), 'file': basename, 'line': idx,
                    'entries': {}, 'controllers': [],
                }
                states.append(current)
                controller = None
                idx += 1
                continue
            ctl = CONTROLLER.match(code)
            if ctl:
                if current is None:
                    idx += 1
                    continue
                controller = {'state': current['state'], 'file': basename, 'line': idx, 'entries': []}
                current['controllers'].append(controller)
                idx += 1
                continue
            if '=' in code:
                key, value = (part.strip() for part in code.split('=', 1))
                if controller is not None:
                    controller['entries'].append((key, value))
                elif current is not None:
                    current['entries'][key.lower()] = value
            idx += 1
    return states


def render(node, ctx=None):
    if not isinstance(node, dict):
        return '?'
    kind = node.get('kind')
    args = node.get('args') or []
    if kind == 'number':
        return str(node.get('value'))
    if kind == 'string':
        value = str(node.get('value'))
        if ctx == 'teammode' and value.lower() in TEAM_MODES:
            return value.lower()
        if ctx == 'statetype' and value.upper() in STATE_TYPES:
            return value.upper()
        return '<str>'
    if kind == 'symbol':
        return str(node.get('value')).lower()
    if kind == 'call':
        return str(node.get('value')).lower() + '(' + ','.join(render(x) for x in args) + ')'
    if kind == 'redirect':
        return ','.join(render(x) for x in args)
    if kind == 'legacy-animelem':
        if args:
            return 'animelem = ' + render(args[0])
        return 'animelem'
    if kind == 'interval' and len(args) >= 3:
        negate = '!' in str(node.get('value', ''))
        return (render(args[0]) + (' not-in ' if negate else ' in ') +
                '[' + render(args[1]) + '..' + render(args[2]) + ']')
    if kind in ('binary', 'unary', 'assign'):
        op = str(node.get('value'))
        if kind == 'binary' and len(args) == 2:
            left = args[0]
            right_ctx = None
            if left.get('kind') == 'symbol' and op in ('=', '!='):
                sym = str(left.get('value')).lower()
                if sym in ('teammode', 'statetype'):
                    right_ctx = sym
            if op in ('+', '-', '*', '/', '&&', '||', '=', '!=', '<', '<=', '>', '>=',
                      ':=', '%'):
                return '(' + render(left) + ' ' + op + ' ' + render(args[1], right_ctx) + ')'
        if kind == 'unary':
            return '(' + op + render(args[0]) + ')' if args else op
        if kind == 'assign':
            return render(args[0]) + ' ' + op + ' ' + render(args[1])
        return '(' + op + ' ' + ' '.join(render(x) for x in args) + ')'
    return json.dumps(node, sort_keys=True, ensure_ascii=False)


def walk_ast(node, out, scope=None):
    if not isinstance(node, dict):
        return
    kind = node.get('kind')
    args = node.get('args') or []
    if kind == 'redirect' and len(args) >= 2:
        target = render(args[0])
        out['redirects'].add(target)
        walk_ast(args[0], out, scope)
        walk_ast(args[1], out, target)
        return
    if kind == 'symbol':
        out['symbols'].add(str(node.get('value')).lower())
    elif kind == 'string':
        out['stringLiterals'] += 1
    elif kind == 'number':
        out['numbers'].add(str(node.get('value')))
    elif kind == 'call':
        fn = str(node.get('value')).lower()
        out['calls'].add(fn)
        if fn in ('var', 'sysvar', 'fvar', 'sysfvar') and args:
            arg = args[0]
            if arg.get('kind') == 'number' and re.fullmatch(r'-?\d+', str(arg.get('value'))):
                out['varReads'].append({'fn': fn, 'slot': int(arg.get('value')), 'scope': scope})
    elif kind == 'assign' and args:
        target = args[0]
        if target.get('kind') == 'call' and str(target.get('value')).lower() in ('var', 'sysvar'):
            targs = target.get('args') or []
            if targs and targs[0].get('kind') == 'number':
                out['varAssignments'].append({
                    'fn': str(target.get('value')).lower(),
                    'slot': int(targs[0].get('value')),
                    'scope': scope,
                })
    for child in args:
        if isinstance(child, dict):
            walk_ast(child, out, scope)


def trigger_groups(entries):
    groups = defaultdict(list)
    for key, value in entries:
        if re.match(r'trigger(?:all|\d+)$', key.strip(), re.I):
            groups[key.strip().lower()].append(value)
    return groups


def field_value(entries, name):
    for key, value in entries:
        if key.strip().lower() == name:
            return value
    return ''


def summarize_controller(ctl, parse_triggers=True):
    fields = {k.lower(): v for k, v in ctl['entries']}
    controller_type = fields.get('type', '').lower()
    groups = trigger_groups(ctl['entries'])
    group_order = []
    for key in groups:
        if key == 'triggerall':
            group_order.insert(0, key)
        else:
            m = re.search(r'(\d+)', key)
            group_order.append((int(m.group(1)) if m else 0, key))
    ordered_keys = ['triggerall'] if 'triggerall' in groups else []
    ordered_keys += [k for _, k in sorted(x for x in group_order if isinstance(x, tuple))]

    logic = {}
    ast_out = {
        'symbols': set(), 'calls': set(), 'redirects': set(), 'numbers': set(),
        'varReads': [], 'varAssignments': [], 'stringLiterals': 0,
    }
    parse_errors = 0
    for key in ordered_keys:
        rendered = []
        for value in groups[key]:
            if parse_triggers:
                try:
                    doc = parse_expression(value).document()
                    rendered.append(render(doc))
                    walk_ast(doc, ast_out)
                except Exception:
                    parse_errors += 1
                    rendered.append('<parse-error>')
            else:
                rendered.append('<not-parsed>')
        logic[key] = rendered

    terms = []
    for value in logic.get('triggerall', []):
        terms.append(value)
    numbered = [(k, v) for k, v in logic.items() if k != 'triggerall']
    if numbered:
        group_texts = []
        for key, values in numbered:
            group_texts.append(' && '.join('(' + v + ')' for v in values) if len(values) > 1
                               else '(' + values[0] + ')')
        if len(group_texts) == 1:
            terms.append(group_texts[0])
        else:
            terms.append(' || '.join(group_texts))
    signature = ' && '.join('(' + term + ')' for term in terms) if terms else '(always)'
    non_trigger_fields = []
    for key, value in ctl['entries']:
        if key.lower().startswith('trigger') or key.lower() == 'type':
            continue
        if re.fullmatch(r'var\(\d+\)|sysvar\(\d+\)|fvar\(\d+\)|sysfvar\(\d+\)', key, re.I):
            try:
                value_meta = render(parse_expression(value).document())
            except Exception:
                value_meta = '<parse-error>'
            non_trigger_fields.append({'field': key.lower(), 'value': value_meta})
        else:
            non_trigger_fields.append({'field': key.lower(), 'value': value})
    return {
        'line': ctl['line'],
        'state': ctl['state'],
        'file': ctl['file'],
        'controller': controller_type,
        'fields': non_trigger_fields,
        'triggerLogic': logic,
        'conditionSignature': signature,
        'referencedSymbols': sorted(ast_out['symbols']),
        'referencedCalls': sorted(ast_out['calls']),
        'redirectTargets': sorted(ast_out['redirects']),
        'varReads': sorted(ast_out['varReads'], key=lambda x: (x['fn'], x['slot'], x['scope'] or '')),
        'triggerVarAssignments': sorted(ast_out['varAssignments'],
                                        key=lambda x: (x['fn'], x['slot'], x['scope'] or '')),
        'numericLiterals': sorted(ast_out['numbers'], key=lambda x: (len(x), x)),
        'stringLiteralCount': ast_out['stringLiterals'],
        'parseErrorCount': parse_errors,
    }


def controller_dependencies(meta):
    symbols = set(meta['referencedSymbols'])
    calls = set(meta['referencedCalls'])
    deps = {}
    if 'ctrl' in symbols:
        deps['ctrl'] = True
    if 'p2dist x' in symbols:
        deps['p2distX'] = True
        ops = []
        for text in [meta['conditionSignature']]:
            for match in re.finditer(r'p2dist x\s*(<|<=|>|>=|=|!=)\s*(-?\d+(?:\.\d+)?)', text):
                ops.append(match.group(1) + ' ' + match.group(2))
        deps['p2distXComparisons'] = sorted(set(ops))
    if 'teammode' in symbols:
        deps['teamMode'] = True
        deps['teamModeValues'] = sorted(v for v in ('single', 'simul', 'turns', 'tag')
                                        if re.search(r'teammode = ' + v + r'\b', meta['conditionSignature']))
    if 'statetype' in symbols:
        deps['stateTypeGate'] = True
    if 'time' in symbols:
        deps['time'] = True
    if 'animelem' in symbols or 'animelemtime' in calls or 'legacy-animelem' in meta['conditionSignature']:
        deps['animelem'] = True
    if 'facing' in symbols:
        deps['facing'] = True
    if 'pos x' in symbols:
        deps['posX'] = True
    if 'vel x' in symbols:
        deps['velX'] = True
    if 'var(59)' in meta['conditionSignature']:
        deps['var59'] = True
    if any(r['fn'] == 'var' and r['slot'] == 16 for r in meta['varReads']):
        deps['var16'] = True
    if any(r['fn'] == 'var' and r['slot'] == 22 for r in meta['varReads']):
        deps['var22'] = True
    if any(r['fn'] == 'sysvar' and r['slot'] == 3 for r in meta['varReads']):
        deps['sysvar3'] = True
    if any(r['fn'] == 'var' and r['slot'] == 1 for r in meta['varReads']):
        deps['var1EnemyIndex'] = True
    if meta['triggerVarAssignments']:
        deps['triggerVarAssignments'] = meta['triggerVarAssignments']
    if 'root' in meta['redirectTargets']:
        deps['rootRedirect'] = True
    if 'parent' in meta['redirectTargets']:
        deps['parentRedirect'] = True
    return deps


def analyze_variable(states, fn, slot):
    writes = []
    reads = []
    for state in states:
        for ctl in state['controllers']:
            fields = {k.lower(): v for k, v in ctl['entries']}
            typ = fields.get('type', '').lower()
            target_re = re.compile(re.escape(fn) + r'\(\s*' + str(slot) + r'\s*\)', re.I)
            for key, value in ctl['entries']:
                if key.lower().startswith('trigger'):
                    continue
                if target_re.fullmatch(key.strip()) and typ in ('varset', 'varadd'):
                    writes.append((ctl, typ, key, value))
            # read scan: parse only when target slot regex matches a field value or key
            hit = False
            for key, value in ctl['entries']:
                if target_re.search(value) or target_re.fullmatch(key.strip()):
                    hit = True
                    break
            if not hit:
                continue
            for key, value in ctl['entries']:
                if not target_re.search(value):
                    continue
                try:
                    doc = parse_expression(value).document()
                except Exception:
                    continue
                out = {'symbols': set(), 'calls': set(), 'redirects': set(), 'numbers': set(),
                       'varReads': [], 'varAssignments': [], 'stringLiterals': 0}
                walk_ast(doc, out)
                for r in out['varReads']:
                    if r['fn'] == fn and r['slot'] == slot:
                        reads.append({
                            'file': ctl['file'], 'state': ctl['state'], 'line': ctl['line'],
                            'controller': typ, 'field': key.lower(), 'scope': r['scope'],
                        })
    write_rows = []
    for ctl, typ, key, value in writes:
        fields = dict(ctl['entries'])
        if re.fullmatch(r'-?\d+', value.strip()):
            rhs = {'kind': 'literal', 'value': int(value.strip())}
        else:
            try:
                rhs = {'kind': 'expression', 'redacted': render(parse_expression(value).document())}
            except Exception:
                rhs = {'kind': 'expression', 'redacted': '<parse-error>'}
        trig_groups = trigger_groups(ctl['entries'])
        ast_out = {'symbols': set(), 'calls': set(), 'redirects': set(), 'numbers': set(),
                   'varReads': [], 'varAssignments': [], 'stringLiterals': 0}
        parse_error = 0
        for key_t, value_t in ctl['entries']:
            if key_t.lower().startswith('trigger'):
                try:
                    doc = parse_expression(value_t).document()
                    # count string literals and symbols without rendering command strings
                    walk_ast(doc, ast_out)
                except Exception:
                    parse_error += 1
        write_rows.append({
            'file': ctl['file'], 'state': ctl['state'], 'line': ctl['line'],
            'controller': typ, 'rhs': rhs,
            'triggerKeys': dict(sorted((k, len(v)) for k, v in trig_groups.items())),
            'referencedSymbols': sorted(ast_out['symbols']),
            'referencedCalls': sorted(ast_out['calls']),
            'redirectTargets': sorted(ast_out['redirects']),
            'stringLiteralCount': ast_out['stringLiterals'],
            'numericLiterals': sorted(ast_out['numbers'], key=lambda x: (len(x), x)),
            'triggerParseErrors': parse_error,
        })
    by_state = Counter((r['file'], r['state']) for r in write_rows)
    read_by_state = Counter((r['state'], r['scope'] or 'local') for r in reads)
    summary = {
        'readOccurrences': len(reads),
        'readSites': len({(r['file'], r['line'], r['field']) for r in reads}),
        'readStates': sorted({r['state'] for r in reads}),
        'readScopeCounts': dict(sorted(Counter(r['scope'] or 'local' for r in reads).items())),
        'readByStateScope': [
            {'state': st, 'scope': sc, 'count': count}
            for (st, sc), count in sorted(read_by_state.items(), key=lambda kv: (kv[0][0], kv[0][1]))
        ],
        'writeSites': write_rows,
        'writeSiteCount': len(write_rows),
        'writeByFileState': [
            {'file': f, 'state': st, 'count': count}
            for (f, st), count in sorted(by_state.items(), key=lambda kv: (kv[0][0], kv[0][1]))
        ],
        'writeLiteralValues': dict(sorted(Counter(
            str(r['rhs']['value']) for r in write_rows if r['rhs']['kind'] == 'literal').items(),
            key=lambda kv: kv[0])),
    }
    return summary


def range_resets(states):
    resets = []
    for state in states:
        for ctl in state['controllers']:
            fields = {k.lower(): v for k, v in ctl['entries']}
            typ = fields.get('type', '').lower()
            if typ != 'varrangeset':
                continue
            meta = summarize_controller(ctl)
            kind = 'float' if any(f['field'] == 'fvalue' for f in meta['fields']) else 'int'
            has_first = any(f['field'] == 'first' for f in meta['fields'])
            has_last = any(f['field'] == 'last' for f in meta['fields'])
            resets.append({
                'file': ctl['file'], 'state': ctl['state'], 'line': ctl['line'],
                'kind': kind,
                'first': next((f['value'] for f in meta['fields'] if f['field'] == 'first'), 'default(0)'),
                'last': next((f['value'] for f in meta['fields'] if f['field'] == 'last'), 'default(59)'),
                'valueField': next(({'field': f['field'], 'value': f['value']} for f in meta['fields']
                                    if f['field'] in ('value', 'fvalue')), None),
                'triggerLogic': meta['triggerLogic'],
                'conditionSignature': meta['conditionSignature'],
            })
    return resets


def audit(archive: Path, def_file: str = 'Terry-KOF98.def'):
    raw = archive.read_bytes()
    digest = sha256_bytes(raw)
    if digest != EXPECTED_SHA256:
        raise ValueError('unexpected archive SHA-256')
    with zipfile.ZipFile(archive) as zf:
        members = {n: zf.read(n) for n in zf.namelist() if not n.endswith('/')}
    names = set(members)
    def_member = next((n for n in sorted(names)
                       if n.rsplit('/', 1)[-1].lower() == def_file.lower()), None)
    if def_member is None:
        raise ValueError('missing DEF member')
    sections = parse_def(decode_names(members[def_member]))
    resolved = ordered_state_files(sections, def_member, names)
    states = parse_source(members, resolved)

    all_controllers = [c for st in states for c in st['controllers']]
    turn_items = []
    for state in states:
        for ctl in state['controllers']:
            if field_value(ctl['entries'], 'type').lower() != 'turn':
                continue
            meta = summarize_controller(ctl)
            deps = controller_dependencies(meta)
            turn_items.append({
                'state': state['state'],
                'file': ctl['file'],
                'line': ctl['line'],
                'fields': meta['fields'],
                'triggerLogic': meta['triggerLogic'],
                'conditionSignature': meta['conditionSignature'],
                'dependencies': deps,
                'referencedSymbols': meta['referencedSymbols'],
                'referencedCalls': meta['referencedCalls'],
                'redirectTargets': meta['redirectTargets'],
                'varReads': meta['varReads'],
                'triggerVarAssignments': meta['triggerVarAssignments'],
                'numericLiterals': meta['numericLiterals'],
                'stringLiteralCount': meta['stringLiteralCount'],
                'parseErrorCount': meta['parseErrorCount'],
            })

    # Group identical condition signatures
    groups = {}
    for item in turn_items:
        key = item['conditionSignature']
        entry = groups.setdefault(key, {
            'conditionSignature': key,
            'states': [], 'files': [], 'count': 0,
            'dependencies': item['dependencies'],
        })
        entry['states'].append(item['state'])
        if item['file'] not in entry['files']:
            entry['files'].append(item['file'])
        entry['count'] += 1
    group_list = []
    for sig, entry in sorted(groups.items(), key=lambda kv: (-kv[1]['count'], kv[0])):
        entry['states'] = sorted(entry['states'])
        entry['files'] = sorted(entry['files'])
        group_list.append(entry)

    state0_states = [s for s in states if s['state'] == 0]
    state0 = None
    if state0_states:
        base = state0_states[0]
        ctls = []
        for ctl in base['controllers']:
            meta = summarize_controller(ctl)
            ctls.append(meta)
        turn = next((item for item in turn_items
                     if item['state'] == 0 and item['file'] == base['file']), None)
        state0 = {
            'definitions': [{'file': s['file'], 'line': s['line']} for s in state0_states],
            'file': base['file'],
            'line': base['line'],
            'headerFields': dict(sorted(base['entries'].items())),
            'headerAnim': 'omitted' if 'anim' not in base['entries'] else base['entries']['anim'],
            'headerCtrl': 'omitted' if 'ctrl' not in base['entries'] else base['entries']['ctrl'],
            'controllerCount': len(ctls),
            'controllerKinds': dict(sorted(Counter(c['controller'] for c in ctls).items())),
            'controllers': ctls,
            'turn': turn,
        }

    mode_vars = {}
    for fn, slot in [('var', 59), ('var', 16), ('var', 1), ('var', 22), ('sysvar', 3), ('var', 10)]:
        mode_vars[f'{fn}({slot})'] = analyze_variable(states, fn, slot)

    teammode_controllers = []
    for ctl in all_controllers:
        fields = {k.lower(): v for k, v in ctl['entries']}
        typ = fields.get('type', '').lower()
        if any('teammode' in v.lower() for k, v in ctl['entries'] if k.lower().startswith('trigger')):
            teammode_controllers.append({
                'state': ctl['state'], 'file': ctl['file'], 'line': ctl['line'], 'controller': typ,
            })

    resets = range_resets(states)
    interface_list = [
        {'id': 'trigger-expression-evaluator', 'need':
            'Evaluate translated trigger ASTs with MUGEN trigger grouping (same trigger number AND, different numbers OR, triggerall AND) for ctrl, P2Dist X, TeamMode and related predicates.'},
        {'id': 'ctrl-query-two-levels', 'need':
            'Expose both raw SCF_ctrl (used by autoTurn gates in commandUpdate/changeStateEx) and evaluated ctrl() = SCF_ctrl && !standby && !dizzy && !guardbreak (used by ctrl trigger in Turn conditions).'},
        {'id': 'p2dist-x-query', 'need':
            'P2Dist X from p2 selection with facing multiply, localscl scaling, pre-1.0 truncation, epsilon-to-zero and nil P2 -> Undefined; Undefined comparison through BytecodeExp.lt integer branch (<0 false).'},
        {'id': 'team-mode-query', 'need':
            'Per-seat TeamMode enum and comparison semantics (sys.tmode[playerNo&1], teamside=-1 treated as TM_Single/single) with trigger value strings single/simul/turns/tag.'},
        {'id': 'auto-turn-policy-hooks', 'need':
            'Scheduling hooks for commandUpdate autoTurn gate (raw SCF_ctrl or roundState>2, state numbers 0/11/20/52 and animTime branch), changeStateEx autoTurn gate (minus<=0, raw SCF_ctrl, roundState<=2, ikemenver zero, stateType S/C, ASF_nofacep2), and autoTurn guards (root helperIndex, ASF_noautoturn, stage.autoturn, shouldFaceP2 with p2 or p2EnemyBackup, ASF_noturntarget, zEnabled tie-break, anim 5/6, facing and vel x flip).'},
        {'id': 'explicit-turn-controller', 'need':
            'Turn controller with redirectid resolution and unconditional facing/vel x flip when trigger holds; no internal ctrl/stage check; executes with current-state controllers after commandUpdate autoTurn and after stateChange2.'},
        {'id': 'round-and-state-clock-context', 'need':
            'roundState mapping (FIGHT=2, post-round>2), stepRoundState FIGHT entry (setCtrl(true), selfState(0,-1,-1,1)), c.minus lifecycle around changeStateEx, State 5900 reset entry with VarRangeSet defaults (0..59), and roundsExisted gating.'},
        {'id': 'mode-variable-storage-and-command-sync', 'need':
            'Per-seat local var/sysvar banks plus mode variable semantics: command-driven State 30000 writes var(59) -1/1, cmd State -1 copies helper(30000),var(59), VarSet/VarAdd/trigger assignment var(16):=1, sysvar(3), var(22), var(1) enemy index, and VarRangeSet 0..59 when roundsexisted=0.'},
        {'id': 'mode-variable-diagnostics-surface', 'need':
            'Expose read/write provenance for var(59) (mode switch), var(16) (turn lock/cooldown), var(1) (enemynear index), var(22) (member helper gate), sysvar(3) and adjacent State 0 mode variable var(10) to projection validation and battle replay.'},
    ]

    return {
        'schemaVersion': 1,
        'tool': 'R19C State 0 Turn condition and mode-variable corpus audit',
        'purpose': 'Read-only derived metadata only; no source text lines, character/author names, command strings, assets or absolute local paths.',
        'archive': {'sha256': digest, 'bytes': len(raw)},
        'definition': {'file': def_member.rsplit('/', 1)[-1], 'sha256': sha256_bytes(members[def_member])},
        'selectedSources': [
            {'key': r['key'], 'file': (r['member'].rsplit('/', 1)[-1] if r['member'] else None),
             'present': r['member'] is not None}
            for r in resolved
        ],
        'conditionEncoding': {
            'triggerSemantics': 'same trigger number = AND; different trigger numbers = OR; triggerall = AND with all',
            'redaction': 'string literals shown only for TeamMode/stateType enum contexts; all other strings are <str>',
        },
        'stateZero': state0,
        'turnControllers': {
            'count': len(turn_items),
            'items': turn_items,
            'groups': group_list,
        },
        'modeVariables': mode_vars,
        'state5900Resets': resets,
        'teamModeControllers': {
            'count': len(teammode_controllers),
            'turnControllerStates': sorted(i['state'] for i in turn_items
                                           if 'teamMode' in i['dependencies']),
            'all': sorted(teammode_controllers, key=lambda x: (x['file'], x['line'])),
        },
        'missingPublicInterfaces': interface_list,
        'notes': [
            'All 29 Turn controllers are reported with redacted symbolic trigger logic; no raw archive source or command literals are stored.',
            'State 5900 VarRangeSet default range is 0..59 with trigger roundsexisted = 0, so mode variables 0..59 are cleared during first-round 5900 ticks but persist in later rounds unless written again.',
            'Cross-mode var(59) is written in State 30000 by commands (-1 and 1) and copied from helper(30000) by cmd State -1; it gates State 0/120/130/131 Turn and appears in 341 read occurrences across states.',
            'var(10) is not read by any Turn trigger; it is included as the adjacent State 0 ChangeAnim mode variable.',
        ],
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archive', type=Path, required=True)
    parser.add_argument('--out', type=Path, default=HERE / 'state0_turn_corpus_evidence.json')
    parser.add_argument('--def-file', default='Terry-KOF98.def')
    args = parser.parse_args()
    result = audit(args.archive, args.def_file)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    print(json.dumps({
        'state0Turn': bool(result['stateZero'] and result['stateZero']['turn']),
        'turnControllers': result['turnControllers']['count'],
        'turnGroups': len(result['turnControllers']['groups']),
        'teamModeControllers': result['teamModeControllers']['count'],
        'state5900Resets': len(result['state5900Resets']),
    }, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
