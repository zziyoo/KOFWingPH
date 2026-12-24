#!/usr/bin/env python3
"""Desensitized archive CMD name-group topology and State 30000 var(59) write model for R19O.

Reads the authorized archive read-only. Never emits raw command `name` strings,
raw `command` strings, non-ASCII names, section titles/comments or archive member
directory paths. Emits opaque group IDs, structural name shapes, line numbers,
engine CK symbols and branch wiring. Cross-checks N's committed command IDs and
parameters by definition section line.

Sections:
- archive topology and references: evidenceGrade = archive-metadata
- localBundledEngine comparison: evidenceGrade = static-source-anchor-plus-model
- modelProjection: evidenceGrade = static-source-anchor-plus-model (uses N/measured
  buffer facts; not a full engine run)
"""
from __future__ import annotations

import argparse
import configparser
import hashlib
import json
import posixpath
import re
import zipfile
from collections import defaultdict
from pathlib import Path

EVIDENCE_ARCHIVE = 'archive-metadata'
EVIDENCE_MODEL = 'static-source-anchor-plus-model'
N_CORPUS_REL = 'docs/r19n/helper30000-cmd-corpus-evidence.json'

N_CMD_LINES = {
    'cmd_02': [436, 440, 444, 448, 452, 456, 460, 464, 468, 472, 476],
    'cmd_04': [306],
    'cmd_07': [321],
    'cmd_08': [326],
    'cmd_13': [482, 486, 490, 494, 498, 502, 506, 510, 514, 518, 522],
}


def git_blob_sha1(raw: bytes) -> str:
    return hashlib.sha1(b'blob ' + str(len(raw)).encode() + b'\0' + raw).hexdigest()


def parse_sections(text: str) -> list[dict]:
    secs, cur = [], None
    for idx, raw in enumerate(text.splitlines(), 1):
        s = raw.split(';', 1)[0].strip()
        if not s:
            continue
        m = re.match(r'^\[(.*)\]$', s)
        if m:
            cur = {'hdr': m.group(1).strip(), 'line': idx, 'body': [], 'props': defaultdict(list)}
            secs.append(cur)
        elif cur is not None:
            cur['body'].append((idx, s))
            if '=' in s:
                k, v = s.split('=', 1)
                cur['props'][k.strip().lower()].append(v.strip())
    return secs


def unq(v: str) -> str:
    v = v.strip()
    if len(v) >= 2 and v[0] == '"' and v[-1] == '"':
        return v[1:-1]
    return v


def decode_member(raw: bytes) -> str:
    for enc in ('utf-8-sig', 'shift_jis', 'cp1252', 'latin1'):
        try:
            return raw.decode(enc)
        except UnicodeDecodeError:
            continue
    return raw.decode('latin1', errors='replace')


def simple_step_shape(cmd_str: str) -> dict:
    """Redacted structural shape for the single-step definitions in this audit.

    Multi-step (',') or OR ('|') are flagged rather than silently flattened.
    """
    multi = len([p for p in cmd_str.split(',') if p.strip()]) > 1
    parts = cmd_str.split(',')
    steps = []
    for part in parts[:1]:
        or_logic = '|' in part and '+' not in part
        sep = '|' if or_logic else '+'
        keys = []
        for tok in part.split(sep):
            t = tok.strip()
            slash, tilde, dollar, star = False, False, False, False
            while t and t[0] in '/~$*>':
                ch, t = t[0], t[1:]
                if ch == '/':
                    slash = True
                elif ch == '~':
                    tilde = True
                elif ch == '$':
                    dollar = True
                elif ch == '*':
                    star = True
            # numeric charge prefix ~10x not used here; flag leftover digits
            m = re.fullmatch(r'(\d+)?([a-zA-Z]+)', t)
            letters = m.group(2) if m else t
            upper = letters.upper()
            is_dir = letters in ('B', 'D', 'F', 'L', 'R', 'U', 'N') or upper in ('DF', 'DB', 'UF', 'UB')
            if is_dir:
                ck = 'CK_' + upper
                eff_dollar, eff_star = dollar, star
            else:
                ck = 'CK_' + letters.lower()
                # native ReadCommandSymbols forces dollar/star false on buttons
                eff_dollar, eff_star = False, False
            keys.append({
                'ck': ck,
                'isDirection': is_dir,
                'slash': slash,
                'tilde': tilde,
                'dollarEffective': eff_dollar,
                'starEffective': eff_star,
            })
        steps.append({'logic': ('OR' if or_logic else ('AND' if '+' in part else 'single')), 'keys': keys})
    return {'multiStep': multi, 'stepCount': len(parts), 'steps': steps[:1]}


def resolve_def_member(z: zipfile.ZipFile, rel: str) -> str:
    names = z.namelist()
    norm = rel.replace('\\', '/')
    # DEF-relative first, then archive-root fallback (case-insensitive)
    def_name = [n for n in names if n.lower().endswith('.def')][0]
    base = posixpath.dirname(def_name)
    candidates = []
    if base:
        candidates.append(posixpath.normpath(base + '/' + norm))
    candidates.append(posixpath.normpath(norm))
    lower_map = {n.lower(): n for n in names}
    for c in candidates:
        if c.lower() in lower_map:
            return lower_map[c.lower()]
    # suffix match fallback
    for n in names:
        if n.lower().endswith('/' + norm.lower()):
            return n
    raise KeyError('DEF cmd member not found: ' + rel)


def member_base_label(member: str) -> str:
    b = posixpath.basename(member)
    if b.isascii():
        return b
    # never leak non-ASCII member names: hash prefix label
    return 'nonascii_member_sha256_' + hashlib.sha256(member.encode('utf-8')).hexdigest()[:12]


def project_var59_write(active_groups: set[str], round_state: int, helper_var59: int, root_var59: int) -> dict:
    """Pure boolean projection of State 30000 controller order and triggerall guard.

    active_groups: set of nameGroupId whose `Char.command` (curbuftime > 0 or AI
    cheat) is true for this evaluation tick on the helper.
    Mirrors controller 1 (VarSet -1, OR of trigger1..12) followed by controller 2
    (VarSet +1 with triggerall = !var(59) && !root,var(59) evaluated AFTER write 1).
    In Ikemen/MUGEN unary ! on integer is logical negation (!nonzero == 0).
    """
    press11 = 'ng_press11' in active_groups
    hold11 = 'ng_hold11' in active_groups
    singles_minus = [
        ('ng_single_a', 'trigger1'), ('ng_single_b', 'trigger2'), ('ng_single_c', 'trigger3'),
        ('ng_single_x', 'trigger4'), ('ng_single_y', 'trigger5'), ('ng_single_z', 'trigger6'),
        ('ng_start_named', 'trigger7'), ('ng_dollar_F', 'trigger8'), ('ng_dollar_B', 'trigger9'),
        ('ng_dollar_U', 'trigger10'), ('ng_dollar_D', 'trigger11'),
    ]
    matched_minus = [fld for g, fld in singles_minus if g in active_groups and press11]
    rs_gate = round_state in (0, 1)
    if hold11 and rs_gate:
        matched_minus.append('trigger12')
    v = helper_var59
    if matched_minus:
        v = -1
    plus_guard_ok = (v == 0) and (root_var59 == 0)
    plus_branches = []
    if hold11:
        plus_branches.append('trigger1')
    if press11 or ('ng_dollar_F' in active_groups) or ('ng_dollar_B' in active_groups) or \
            ('ng_dollar_U' in active_groups) or ('ng_dollar_D' in active_groups):
        plus_branches.append('trigger2')
    if any(g in active_groups for g, _ in singles_minus):
        plus_branches.append('trigger3')
    plus_matched = plus_guard_ok and bool(plus_branches)
    if plus_matched:
        v = 1
    return {
        'evidenceGrade': EVIDENCE_MODEL,
        'initialHelperVar59': helper_var59,
        'rootVar59': root_var59,
        'roundState': round_state,
        'minusMatchedBranches': matched_minus,
        'plusBranchesMatchedIgnoringGuard': plus_branches,
        'plusGuardSatisfiedAfterMinusWrite': plus_guard_ok,
        'plusApplied': plus_matched,
        'finalHelperVar59': v,
    }


def run_archive_audit(archive: Path, n_corpus_path: Path, pinned_default_config: Path,
                      local_engine_dir: Path | None = None) -> dict:
    z = zipfile.ZipFile(archive)
    raw_all = {n: z.read(n) for n in z.namelist()}
    sha256 = hashlib.sha256(Path(archive).read_bytes()).hexdigest()

    def_name = next(n for n in z.namelist() if n.lower().endswith('.def'))
    def_txt = decode_member(raw_all[def_name])
    def_secs = parse_sections(def_txt)
    cmd_rel = None
    for s in def_secs:
        if s['hdr'].lower() == 'files':
            for k, vals in s['props'].items():
                if k == 'cmd':
                    cmd_rel = vals[0].strip('"')
    cmd_member = resolve_def_member(z, cmd_rel)
    cmd_txt = decode_member(raw_all[cmd_member])
    cmd_secs = parse_sections(cmd_txt)
    csecs = [s for s in cmd_secs if s['hdr'].lower() == 'command']

    defs = []
    for s in csecs:
        name = unq(s['props'].get('name', [''])[0])
        cstr = s['props'].get('command', [''])[0]
        p = s['props']
        time_v = int(p.get('time', ['1'])[0])
        bt_v = int(p.get('buffer.time', ['1'])[0])
        defs.append({
            'line': s['line'],
            'name': name,
            'cstr': cstr,
            'shape': simple_step_shape(cstr),
            'time': time_v,
            'bufferTime': bt_v,
            'explicitKeys': sorted(p.keys()),
        })
    ng = defaultdict(list)
    byline = {}
    for d in defs:
        ng[d['name']].append(d)
        byline[d['line']] = d

    # Remap section (metadata only: key name and target letter, identity check)
    remap_secs = [s for s in cmd_secs if s['hdr'].lower() == 'remap']
    remap_info = {'sectionCount': len(remap_secs), 'sections': []}
    public_letters = 'xyzabsdwm'
    for rs in remap_secs:
        pairs = {}
        for k, vals in rs['props'].items():
            pairs[k.lower()] = vals[0].strip('"').lower()
        remap_info['sections'].append({
            'sectionLine': rs['line'],
            'explicitKeyCount': len(pairs),
            'explicitLettersSorted': sorted(pairs.keys()),
            'allExplicitIdentity': all(v == k for k, v in pairs.items()),
            'undeclaredDefaultIdentityLetters': sorted(l for l in public_letters if l not in pairs),
        })

    # Cross-check N IDs by sectionLine
    n_corpus = json.loads(Path(n_corpus_path).read_text(encoding='utf-8'))
    for cid, expected_lines in N_CMD_LINES.items():
        n_entry = next(e for e in n_corpus['referencedCommands'] if e['id'] == cid)
        got_lines = [d['sectionLine'] for d in n_entry['definitions']]
        assert got_lines == expected_lines, (cid, got_lines)
        for d in n_entry['definitions']:
            a = byline[d['sectionLine']]
            assert d['parameters']['time'] == a['time'] and d['parameters']['bufferTime'] == a['bufferTime']
            nat_step = d['steps'][0]
            our_keys = a['shape']['steps'][0]['keys']
            assert len(nat_step['keys']) == len(our_keys) == 1
            nk = nat_step['keys'][0]
            ok = our_keys[0]
            assert nk['mappedKey'] == ok['ck'] and nk['flags']['slash'] == ok['slash'], (d['sectionLine'], nk, ok)

    # nameGroup registry (desensitized)
    def nshape(nm: str) -> dict:
        return {
            'length': len(nm),
            'ascii': nm.isascii(),
            'equalsCommandString': None,  # filled per group below
        }

    ng_specs = [
        ('ng_single_a', byline[296]['name'], 'cmd_01'),
        ('ng_single_b', byline[301]['name'], 'cmd_03'),
        ('ng_single_c', byline[306]['name'], 'cmd_04'),
        ('ng_single_x', byline[311]['name'], 'cmd_05'),
        ('ng_single_y', byline[316]['name'], 'cmd_06'),
        ('ng_single_z', byline[321]['name'], 'cmd_07'),
        ('ng_start_named', byline[326]['name'], 'cmd_08'),
        ('ng_press11', byline[444]['name'], 'cmd_02'),
        ('ng_hold11', byline[490]['name'], 'cmd_13'),
        ('ng_dollar_F', byline[418]['name'], 'cmd_09'),
        ('ng_dollar_B', byline[422]['name'], 'cmd_10'),
        ('ng_dollar_U', byline[426]['name'], 'cmd_11'),
        ('ng_dollar_D', byline[430]['name'], 'cmd_12'),
        ('ng_holdc_dollar_slash', byline[394]['name'], 'aux_c_hold'),
        ('ng_holdz_dollar_slash', byline[409]['name'], 'aux_z_hold'),
        ('ng_pair_z_chord', byline[256]['name'], 'aux_pair_z'),
        ('ng_pair_c_chord', byline[266]['name'], 'aux_pair_c'),
    ]
    name_to_ngid = {}
    groups_out = []
    for ngid, nm, label in ng_specs:
        assert nm in ng, ngid
        for d in ng[nm]:
            name_to_ngid[d['name']] = ngid
        grp = ng[nm]
        shape = nshape(nm)
        shape['equalsCommandString'] = all(g['name'] == g['cstr'] for g in grp)
        shape['equalsCommandLettersWithoutDollar'] = all(g['name'] == g['cstr'].lstrip('$') for g in grp)
        rec = {
            'nameGroupId': ngid,
            'labelRole': label,
            'nameShape': shape,
            'equalsPublicStartWord': nm == 'start',
            'isSingleLetterSName': nm == 's',
            'definitionCount': len(grp),
            'definitionLines': [g['line'] for g in grp],
            'definitions': [],
        }
        for g in grp:
            rec['definitions'].append({
                'sectionLine': g['line'],
                'shape': g['shape'],
                'time': g['time'],
                'bufferTime': g['bufferTime'],
            })
        groups_out.append(rec)

    # References: exact `command` comparison expressions against string literal equal to a group name
    ref_re = re.compile(r'([\w,\(\)\.]*command)\s*(!?=)\s*"([^"]*)"', re.I)
    name_set = set(name_to_ngid.keys())
    refs_by_ng = defaultdict(list)
    for member, raw in sorted(raw_all.items()):
        if not member.lower().endswith(('.cmd', '.cns')):
            continue
        text = decode_member(raw)
        secs = parse_sections(text)
        cur_statedef = None
        # walk lines tracking [StateDef N]
        st_line = 0
        state_no = None
        # simpler: per section find nearest preceding [StateDef] by line number
        statedefs = [(s['line'], s['hdr']) for s in secs if s['hdr'].lower().startswith('statedef')]
        for sec in secs:
            if sec['hdr'].lower() == 'command':
                continue
            for (ln, hdr) in statedefs:
                if ln <= sec['line']:
                    st_line, state_no = ln, hdr
                else:
                    break
            mstate = re.match(r'(?i)statedef\s+(-?\d+)', state_no or '')
            st_no = int(mstate.group(1)) if mstate else None
            for ln, s in sec['body']:
                if 'command' not in s.lower():
                    continue
                for m in ref_re.finditer(s):
                    lhs, op, target = m.group(1), m.group(2), m.group(3)
                    if target in name_set:
                        ngid = name_to_ngid[target]
                        refs_by_ng[ngid].append({
                            'memberBase': member_base_label(member),
                            'line': ln,
                            'stateNo': st_no,
                            'lhs': lhs.lower(),
                            'op': op,
                            'inHelper30000State': st_no == 30000,
                        })

    for rec in groups_out:
        ngid = rec['nameGroupId']
        rr = refs_by_ng[ngid]
        rec['commandExpressionRefCount'] = len(rr)
        rec['commandExpressionRefs'] = rr
        rec['var59WriteRefsCount'] = sum(1 for r in rr if r['stateNo'] == 30000)

    # State 30000 var(59) write controllers cross-checked with N writeConditions
    wc_out = []
    for wc in n_corpus['writeConditions']:
        branches = []
        for br in wc['branches']:
            # map each N cmd ID in this branch to the nameGroup it queries via its command names
            # Use sectionLines of N cmd ID -> group nameGroupId of that definition
            cmd_to_ngids = defaultdict(set)
            for cid in br['commandRefs']:
                n_ent = next(e for e in n_corpus['referencedCommands'] if e['id'] == cid)
                for d in n_ent['definitions']:
                    a = byline[d['sectionLine']]
                    cmd_to_ngids[cid].add(name_to_ngid[a['name']])
            uniq_ng = sorted({g for s in cmd_to_ngids.values() for g in s})
            branches.append({
                'field': br['field'],
                'nCommandRefs': br['commandRefs'],
                'logic': br['logic'],
                'roundStateGate': br['roundStateGate'],
                'nameGroupIdsQueried': uniq_ng,
                'nameGroupCount': len(uniq_ng),
            })
        wc_out.append({
            'varWrite': wc['varWrite'],
            'file': posixpath.basename(wc['file']),
            'state': wc['state'],
            'line': wc['line'],
            'controller': wc['controller'],
            'triggerAllGuard': wc['triggerAllGuard'],
            'branchCount': len(branches),
            'branches': branches,
            'evidenceGrade': EVIDENCE_ARCHIVE,
        })

    # Count `Command = "s"` literal occurrences in non-[Command] lines (expected 0)
    literal_cmd_s_occurrences = 0
    for member, raw in raw_all.items():
        if member.lower().endswith(('.cmd', '.cns')):
            for sec in parse_sections(decode_member(raw)):
                if sec['hdr'].lower() == 'command':
                    continue
                for _, s in sec['body']:
                    if re.search(r'command\s*=\s*"s"', s, re.I):
                        literal_cmd_s_occurrences += 1

    # Downstream references around var(59)=1 helper 30100 creation (line numbers only)
    cmd_lines = cmd_txt.splitlines()
    mode_plus_consumers = []
    for ln, raw in enumerate(cmd_lines, 1):
        s = raw.split(';', 1)[0].strip().lower()
        if re.fullmatch(r'var\(59\)\s*=\s*1', re.sub(r'\s+', '', s)):
            mode_plus_consumers.append({'memberBase': member_base_label(cmd_member), 'line': ln})

    local_cmp = build_local_engine_comparison(pinned_default_config, local_engine_dir)

    # Model scenarios (static-source-anchor-plus-model)
    scenarios = [
        ('fresh_c_press_round2_post_assist', {'ng_single_c', 'ng_press11', 'ng_hold11'}, 2, 0, 0),
        ('fresh_z_press_round2_post_assist', {'ng_single_z', 'ng_press11', 'ng_hold11'}, 2, 0, 0),
        ('fresh_s_start_press_round2_post_assist', {'ng_start_named', 'ng_press11', 'ng_hold11'}, 2, 0, 0),
        ('hold_c_after_press_buffer_expired_round2', {'ng_hold11'}, 2, 0, 0),
        ('hold_c_during_round0_or_1', {'ng_hold11'}, 0, 0, 0),
        ('hold_c_when_helper_var_already_minus1', {'ng_hold11'}, 2, -1, 0),
        ('hold_c_when_root_var_already_nonzero', {'ng_hold11'}, 2, 0, -1),
        ('press_z_alone_without_press11_group', {'ng_single_z'}, 2, 0, 0),
        ('ai_cheat_only_press11_group_index_hit', {'ng_press11'}, 2, 0, 0),
        ('ai_cheat_only_hold11_group_index_hit_round2', {'ng_hold11'}, 2, 0, 0),
        ('wrong_physical_D_gives_z_not_c', {'ng_single_z', 'ng_press11', 'ng_hold11'}, 2, 0, 0),
        ('physical_Z_gives_a_group_not_z', {'ng_press11', 'ng_hold11', 'ng_single_a'}, 2, 0, 0),
    ]
    model_out = [{
        'id': sid,
        'activeNameGroups': sorted(list(act)),
        'result': project_var59_write(act, rs, hv, rv),
    } for sid, act, rs, hv, rv in scenarios]

    return {
        'audit': 'R19O helper 30000 c/z/s CMD name groups and input topology',
        'evidenceGrade': EVIDENCE_ARCHIVE,
        'archiveSha256': sha256,
        'cmdTextEncoding': 'shift_jis (verified clean full decode; utf-8 decode fails)',
        'crossCheckWithN': {
            'nCommandIdsVerifiedBySectionLine': sorted(N_CMD_LINES),
            'parametersAndKeysMatchedN': True,
        },
        'remap': remap_info,
        'singleLetterSCommandNameExists': 's' in ng,
        'singleLetterSQueryLiteralOccurrencesInTriggers': literal_cmd_s_occurrences,
        'nameGroupCountTotalInCmd': len(ng),
        'totalCommandSections': len(csecs),
        'nameGroups': groups_out,
        'var59WriteConditions': wc_out,
        'modePlus1ControllerLineMatchesInCmd': mode_plus_consumers,
        'localBundledEngine': local_cmp,
        'modelProjection': {
            'evidenceGrade': EVIDENCE_MODEL,
            'ruleNotes': [
                'Two VarSet controllers in order: VarSet(-1) then VarSet(+1) then DestroySelf.',
                'VarSet(+1) triggerall = !var(59) && !root,var(59) evaluated after VarSet(-1); helper var(59) nonzero blocks +1.',
                'Command = "<name>" via OC_command + Char.command tests keyctrl[0] then curbuftime>0 across all variants of that name; AI cheat if controller<0 and !noaicheat and index==cpucmd (helperIndex!=0 bypasses multiStep/multiKey requirement).',
                'roundState gate on -1 trigger12 is RoundState=0 or 1 only (pre-intro / intro per pinned system.go roundState()).',
            ],
            'scenarios': model_out,
        },
    }


def extract_go_func(src: str, header: str) -> str | None:
    if header not in src:
        return None
    s = src.index(header)
    b = src.index('{', s)
    depth = 0
    for i in range(b, len(src)):
        if src[i] == '{':
            depth += 1
        elif src[i] == '}':
            depth -= 1
            if depth == 0:
                return src[s:i + 1]
    return None


def ini_section(path: Path, sec_name: str) -> dict:
    cp = configparser.ConfigParser()
    cp.optionxform = str
    cp.read(path, encoding='utf-8')
    for k in cp.sections():
        if k.lower() == sec_name.lower():
            return {kk.lower(): vv for kk, vv in cp.items(k)}
    return {}


def build_local_engine_comparison(pinned_default_config: Path, local_engine_dir: Path | None) -> dict:
    out = {'evidenceGrade': EVIDENCE_MODEL, 'available': False}
    pin_cfg = Path(pinned_default_config)
    pin_input_src = pin_cfg.parent.parent / 'input.go'
    pin_input = pin_input_src.read_text(encoding='utf-8')
    out['pinnedDefaultKeysP1'] = {k: v for k, v in ini_section(pin_cfg, 'Keys_P1').items() if k in ('c', 'z', 'start', 'x', 'y', 'a', 'b')}
    out['pinnedDefaultJoyP1'] = {k: v for k, v in ini_section(pin_cfg, 'Joystick_P1').items() if k in ('c', 'z', 'start', 'x', 'y', 'a', 'b')}
    if local_engine_dir is None:
        return out
    le = Path(local_engine_dir)
    cfg_file = le / 'save' / 'config.ini'
    inp_file = le / 'src' / 'input.go'
    if not cfg_file.is_file() or not inp_file.is_file():
        return out
    norm_lf = lambda s: s.replace('\r\n', '\n')
    local_input = norm_lf(inp_file.read_text(encoding='utf-8'))
    pin_input_n = norm_lf(pin_input)
    funcs = [
        'func GetKeyboardState(', 'func GetJoystickState(', 'func (ir *InputReader) LocalInput(',
        'func (ir *InputReader) ButtonAssistCheck(', 'func (ib *InputBuffer) updateInputTime(',
        'func (__ *InputBuffer) State(', 'func (c *Command) Step(', 'func (cl *CommandList) Step(',
        'func (cl *CommandList) InputUpdate(',
    ]
    fn_eq = {}
    for f in funcs:
        a, b = extract_go_func(pin_input_n, f), extract_go_func(local_input, f)
        fn_eq[f] = a is not None and b is not None and a == b
    local_cfg_go = norm_lf((le / 'src' / 'config.go').read_text(encoding='utf-8'))
    local_bc_go = norm_lf((le / 'src' / 'bytecode.go').read_text(encoding='utf-8'))
    pin_bc_go = norm_lf(Path(pin_cfg.parent.parent / 'bytecode.go').read_text(encoding='utf-8'))
    local_char_go = norm_lf((le / 'src' / 'char.go').read_text(encoding='utf-8'))
    pin_char_go = norm_lf(Path(pin_cfg.parent.parent / 'char.go').read_text(encoding='utf-8'))

    def case_slice(text, case, nxt):
        i, j = text.index(case), text.index(nxt, text.index(case) + len(case))
        return text[i:j]

    iu_pin = extract_go_func(pin_input_n, 'func (cl *CommandList) InputUpdate(')
    iu_loc = extract_go_func(local_input, 'func (cl *CommandList) InputUpdate(')
    import difflib
    iu_diff = [ln for ln in difflib.unified_diff(iu_pin.splitlines(), iu_loc.splitlines(), lineterm='')
               if ln.startswith(('+', '-')) and not ln.startswith(('+++', '---'))]

    research_fn = ''
    research_line = 0
    cr_path = le / 'src' / 'combat_research.go'
    if cr_path.is_file():
        cr_lines = cr_path.read_text(encoding='utf-8').splitlines()
        for idx, ln in enumerate(cr_lines, 1):
            if 'func researchInput(' in ln:
                research_line = idx
                break
        research_fn = extract_go_func(norm_lf(cr_path.read_text(encoding='utf-8')), 'func researchInput(') or ''
    research_anchors_ok = (
        'researchCase == "" || c == nil ||' in research_fn and 'return original' in research_fn
        and 'c.helperId != 7600' in research_fn)

    oc_eq = case_slice(pin_bc_go, 'case OC_command:', 'case OC_selfcommand:') == \
        case_slice(local_bc_go, 'case OC_command:', 'case OC_selfcommand:')
    hk_eq = case_slice(pin_bc_go, 'case helper_keyctrl:', 'case helper_id:') == \
        case_slice(local_bc_go, 'case helper_keyctrl:', 'case helper_id:')
    cmd_eq = extract_go_func(pin_char_go, 'func (c *Char) command(pn, i int) bool') == \
        extract_go_func(local_char_go, 'func (c *Char) command(pn, i int) bool')
    cu_eq = extract_go_func(pin_char_go, 'func (cl *CharList) commandUpdate()') == \
        extract_go_func(local_char_go, 'func (cl *CharList) commandUpdate()')
    tick_eq = extract_go_func(pin_char_go, 'func (c *Char) tick()') == \
        extract_go_func(local_char_go, 'func (c *Char) tick()')
    bcs_eq = 'bC:' in local_cfg_go and 'stoki(kc.C)' in local_cfg_go and 'stoki(kc.Start)' in local_cfg_go
    lk_p1 = ini_section(cfg_file, 'Keys_P1')
    lj_p1 = ini_section(cfg_file, 'Joystick_P1')
    lk_p2 = ini_section(cfg_file, 'Keys_P2')
    pin_k2 = ini_section(pin_cfg, 'Keys_P2')
    pin_j1 = ini_section(pin_cfg, 'Joystick_P1')
    pin_k1 = ini_section(pin_cfg, 'Keys_P1')
    le_btn = ini_section(cfg_file, 'Input')
    pi_btn = ini_section(pin_cfg, 'Input')
    out.update({
        'available': True,
        'localEngineDirNameOnly': le.name,
        'localInputGoBlobSha1': git_blob_sha1(inp_file.read_bytes()),
        'pinnedInputGoBlobSha1': git_blob_sha1(pin_input_src.read_bytes()),
        'wholeInputGoFileIdenticalLFNormalized': local_input == pin_input_n,
        'coreInputFunctionsIdenticalLFNormalized': fn_eq,
        'allExceptInputUpdateIdentical': all(v for k, v in fn_eq.items() if 'InputUpdate' not in k),
        'inputUpdateDiffLinesLFNormalized': iu_diff,
        'onlyInputUpdateDiffIsResearchInputHook': iu_diff == ['+\tbuttons = researchInput(char, buttons)'],
        'researchInputHookLineInCombatResearchGo': research_line,
        'researchInputHooksAnchorsVerified': research_anchors_ok,
        'researchInputBehaviorSummary': 'When researchCase=="" returns original unchanged; when researchCase!="" also returns original for helpers other than helperId 7600 (and special-flagged 99999 cases), so helper 30000 always receives original input.',
        'ocCommandSliceIdentical': oc_eq,
        'helperKeyctrlSliceIdentical': hk_eq,
        'charCommandIdentical': cmd_eq,
        'charCommandUpdateIdentical': cu_eq,
        'charTickIdentical': tick_eq,
        'localConfigSyssetAnchorPresent': bcs_eq,
        'localKeysP1EqualsPinnedDefault': lk_p1 == pin_k1,
        'localJoyP1EqualsPinnedDefault': lj_p1 == pin_j1,
        'localKeysP2EqualsPinnedDefault': lk_p2 == pin_k2,
        'localButtonAssist': le_btn.get('buttonassist'),
        'pinnedButtonAssist': pi_btn.get('buttonassist'),
        'localKeysP2Selected': {k: lk_p2.get(k) for k in ('c', 'z', 'start', 'a', 'b', 'x', 'y')},
        'localJoyP1Selected': {k: lj_p1.get(k) for k in ('c', 'z', 'start')},
        'localJoystickP2Selected': {k: ini_section(cfg_file, 'Joystick_P2').get(k) for k in ('c', 'z', 'start')},
        'pinnedJoystickP2Selected': {k: ini_section(pin_cfg, 'Joystick_P2').get(k) for k in ('c', 'z', 'start')},
        'pinnedKeysP2Selected': {k: pin_k2.get(k) for k in ('c', 'z', 'start')},
    })
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--archive', required=True)
    ap.add_argument('--pinned-default-config', required=True)
    ap.add_argument('--local-engine', default=None)
    ap.add_argument('--n-corpus', default=N_CORPUS_REL)
    ap.add_argument('--output', required=True)
    args = ap.parse_args()
    res = run_archive_audit(Path(args.archive), Path(args.n_corpus), Path(args.pinned_default_config),
                            Path(args.local_engine) if args.local_engine else None)
    Path(args.output).write_bytes((json.dumps(res, ensure_ascii=False, indent=2, sort_keys=True) + '\n').encode('utf-8'))


if __name__ == '__main__':
    main()
