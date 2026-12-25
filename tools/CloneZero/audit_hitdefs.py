"""Sanitized per-HitDef controller evidence for Clone Zero (CloneZero2000).

Emits docs/clone-zero-import/hitdef-audit.json from the read-only parsed source and raw
file hashes. Does not copy CNS source blocks, private assets, engine binaries or packages.
Only small structured controller evidence (IDs, trigger expressions, line numbers) and
SHA-256 hashes are recorded.

Usage:
  python tools/CloneZero/audit_hitdefs.py
  python tools/CloneZero/audit_hitdefs.py --check
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PARSED = ROOT / 'local-mugen/r17/parsed/clone-zero-2000.json'
RAW_ROOT = next((ROOT / 'local-mugen/r17/raw/clone-zero-2000').glob('V1.3*'))
OUT = ROOT / 'docs/clone-zero-import/hitdef-audit.json'
FIGHTER_JSON = ROOT / 'data/fighters/r17/CloneZero2000.json'


def compact(text: str) -> str:
    return re.sub(r'\s+', '', text).lower()


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_text(text: str) -> str:
    return sha256_bytes(text.encode('utf-8'))


def section_owner(owner, section_name):
    """Controller ownership comes from the nearest preceding Statedef, never the label."""
    m = re.fullmatch(r'\s*statedef\s+(-?\d+)\s*', section_name, re.I)
    if m:
        return int(m.group(1))
    return owner


def controller_id(section):
    fields = [f for f in section['fields'] if f['key'].lower() == 'id']
    if not fields:
        return None, None
    value = fields[-1]['value'].strip()
    line = fields[-1].get('line', section['line'])
    return (int(value) if re.fullmatch(r'\d+', value) else value), line


def build_report() -> dict:
    parsed = json.loads(PARSED.read_text(encoding='utf-8'))
    file_hashes = {}
    for f in parsed:
        name = Path(f['path']).name
        raw_matches = list(RAW_ROOT.rglob(name))
        file_hashes[name] = sha256_bytes(raw_matches[0].read_bytes()) if len(raw_matches) == 1 else None

    raw_line_hashes = {}
    for name in file_hashes:
        matches = list(RAW_ROOT.rglob(name))
        if len(matches) == 1:
            text = matches[0].read_text(encoding='latin1').splitlines()
            raw_line_hashes[name] = {i + 1: sha256_text(line.strip()) for i, line in enumerate(text)}

    hit_defs = []
    projectile_ids = {}
    owner = None
    owner_anim = None
    source_files = Counter()
    for f in parsed:
        owner = None
        owner_anim = None
        for section in f['sections']:
            sec = section['section']
            m = re.fullmatch(r'statedef\s+(-?\d+)', sec, re.I)
            if m:
                owner = int(m.group(1))
                anim = [x['value'] for x in section['fields'] if x['key'].lower() == 'anim']
                owner_anim = int(anim[0]) if anim and anim[0].lstrip('-').isdigit() else None
                continue
            owner = section_owner(owner, sec)
            d = {x['key'].lower(): x['value'] for x in section['fields']}
            ctrl_type = d.get('type', '').lower()
            source_files[Path(f['path']).name] += 1
            if ctrl_type == 'projectile':
                cid, _ = controller_id(section)
                if isinstance(cid, int):
                    projectile_ids[cid] = section['line']
            if ctrl_type != 'hitdef':
                continue
            cid, id_line = controller_id(section)
            triggers = [
                {'field': x['key'].lower(), 'value': x['value'],
                 'line': x.get('line', section['line'])}
                for x in section['fields'] if x['key'].lower().startswith('trigger')
            ]
            has_not_var9 = any(compact(t['value']) == '!var(9)' for t in triggers)
            time_triggers = [t for t in triggers if compact(t['value']).startswith('time=')]
            elem_triggers = [t for t in triggers if compact(t['value']).startswith('animelem=')]
            if len(time_triggers) == 1 and compact(time_triggers[0]['value']) == 'time=0':
                timing_kind = 'Time=0'
                timing_tick_rule = 'moveTime=0'
            elif len(elem_triggers) == 1:
                timing_kind = 'AnimElem'
                timing_tick_rule = elem_triggers[0]['value']
            else:
                timing_kind = 'composite'
                timing_tick_rule = 'unconverted'
            end_line = section['line']
            canonical = json.dumps(section['fields'], ensure_ascii=False, sort_keys=True)
            hit_defs.append({
                'file': Path(f['path']).name,
                'line': section['line'],
                'section': sec,
                'state': owner,
                'anim': owner_anim,
                'controllerSha256': sha256_text(canonical),
                'id': cid,
                'idLine': id_line,
                'idLineSha256': raw_line_hashes.get(Path(f['path']).name, {}).get(id_line),
                'hasNotVar9': has_not_var9,
                'triggers': triggers,
                'timingKind': timing_kind,
                'executionTriggerEvidence': timing_tick_rule,
                'implementedInSlice': False,
                'runtimeStatus': 'blocked-unimplemented-state' if owner is not None and owner < 900 else 'blocked-unimplemented-route',
            })

    hit_defs.sort(key=lambda item: item['line'])
    by_state = {}
    for item in hit_defs:
        by_state.setdefault(item['state'], []).append(item)

    generated = json.loads(FIGHTER_JSON.read_text(encoding='utf-8'))
    implemented_attacks = []
    mapped_lines = set()
    for move in generated['moves']:
        for index, attack in enumerate(move.get('attacks', [])):
            m = re.fullmatch(r'CloneZero2000(Normal|Special)(\d+)', move['moveId'])
            if not m:
                continue
            state_no = int(m.group(2))
            candidates = by_state.get(state_no, [])
            if len(candidates) != 1:
                raise SystemExit(f'expected one source HitDef for implemented state {state_no}')
            hd = candidates[0]
            if hd['id'] != attack.get('sourceHitDefId') or hd['hasNotVar9'] != attack.get('requiresVar9Clear'):
                raise SystemExit(f'generated attack does not match verified source HitDef {state_no}')
            if hd['id'] is None or not hd['hasNotVar9']:
                raise SystemExit(f'implemented HitDef lacks proven ID or !var(9): {state_no}')
            if hd['timingKind'] == 'Time=0' and attack['retainedHitDef']['ticks'] != [0]:
                raise SystemExit(f'Time=0 mismatch on {move["moveId"]}')
            mapped_lines.add(hd['line'])
            hd['implementedInSlice'] = True
            hd['runtimeStatus'] = 'implemented-1v1-var9-subset'
            implemented_attacks.append({
                'moveId': move['moveId'], 'attackIndex': index,
                'sourceHitDefId': attack.get('sourceHitDefId'),
                'requiresVar9Clear': attack.get('requiresVar9Clear'),
                'sourceLine': hd['line'], 'retainedTicks': attack['retainedHitDef']['ticks'],
                'executionTriggerEvidence': hd['executionTriggerEvidence'],
            })

    rule = generated['var9Rule']
    hitdef_ids = {h['id'] for h in hit_defs if isinstance(h['id'], int)}
    latch_non_hd = [i for i in rule['latchHitDefIds'] if i not in hitdef_ids]
    excluded_non_hd = [i for i in rule['excludedHitDefIds'] if i not in hitdef_ids]
    if latch_non_hd or excluded_non_hd:
        raise SystemExit(f'unproven converted IDs: latch={latch_non_hd}, excluded={excluded_non_hd}')

    minus2 = next((f for f in parsed if f['path'].endswith('Zero2k0_-2.cns')), None)
    var9_source = {
        'file': 'Zero2k0_-2.cns',
        'sha256': file_hashes.get('Zero2k0_-2.cns'),
        'lines': [247, 272, 274, 285],
        'setController': {
            'line': 247, 'endLine': 272, 'ignoreHitPause': True,
            'moveTypeHLine': 249, 'latchListsLine': 266, 'airOrLatchBranchLine': 264,
            'moveHitLines': [265, 267, 269],
        },
        'resetController': {
            'line': 274, 'endLine': 285, 'ignoreHitPause': True,
            'moveTypeNotHLine': 278, 'stateTypeLLine': 279, 'state5120Line': 280,
        },
        'blockedConditions': [
            {'condition': 'EnemyNear(var(58)) partner reset', 'line': 276},
            {'condition': 'var(11)=[1,2] reset', 'line': 277},
            {'condition': 'P2StateNo=1005 set trigger', 'line': 270},
            {'condition': 'NumPartner/partner NumTarget reset', 'lines': [281, 282, 283]},
            {'condition': 'NumTarget(2030) unresolved ID (no source HitDef ID=2030)', 'line': 268},
            {'condition': 'NumTarget(2410..2427) Projectile-origin targets (Projectile IDs, not HitDef IDs)',
             'lines': [260, 261, 262, 263]},
        ],
    }

    pin = json.loads((ROOT / 'tools/CloneZero/probe/pinned-source.json').read_text(encoding='utf-8'))
    runtime_src = ROOT.parent / 'r19t/build/probe-runtime/src'
    char_lines = (runtime_src / 'char.go').read_text(encoding='utf-8').splitlines()
    bytecode_lines = (runtime_src / 'bytecode.go').read_text(encoding='utf-8').splitlines()
    # Verify exact source lines cited below rather than assuming them from memory.
    assert 'c.pauseBool = c.superMovetime == 0' in char_lines[12254]
    assert 'c.pauseBool = true' in char_lines[12256]
    assert 'if !c.pauseBool {' in char_lines[12472]
    assert 'c.gi().states[-2]; ok' in char_lines[12483]
    assert 'if c.hitPause() {' in bytecode_lines[5069]
    assert 'if !b.ignorehitpause {' in bytecode_lines[5071]
    pause_source_evidence = {
        'upstreamRepository': pin['upstream']['repository'],
        'upstreamCommit': pin['upstream']['commit'],
        'charGoSha256': pin['patchedSourceSha256']['char.go'],
        'bytecodeGoSha256': pin['patchedSourceSha256']['bytecode.go'],
        'actionPreparePauseBool': {
            'lines': [12250, 12258],
            'semantics': 'pauseBool=false initially; true only when sys.supertime>0 and superMovetime==0, or sys.pausetime>0 and pauseMovetime==0. Local hitPauseTime is not part of pauseBool.',
        },
        'actionRunStateMinus2Gate': {
            'lines': [12473, 12487],
            'semantics': 'State -3, State -2 and State -1 controllers run only inside if !c.pauseBool.',
        },
        'stateBlockHitPauseRule': {
            'file': 'src/bytecode.go',
            'lines': [5070, 5074],
            'semantics': 'When c.hitPause() is true, a StateBlock runs only if ignorehitpause=true; pauseBool already gated State -2 outside it.',
        },
        'hitPauseDefinition': {
            'file': 'src/char.go', 'lines': [9560, 9562],
            'semantics': 'c.hitPause() is c.hitPauseTime > 0 (local HitPause), distinct from pauseBool.',
        },
    }

    blocked_counts = Counter(h['runtimeStatus'] for h in hit_defs)
    return {
        'schemaVersion': 1,
        'scope': 'Sanitized HitDef controller audit; line numbers, structured triggers, SHA-256 hashes only (no source blocks or assets).',
        'sourceFiles': [
            {'file': name, 'sha256': digest, 'parsedSectionCount': source_files[name]}
            for name, digest in sorted(file_hashes.items())
        ],
        'var9SourceEvidence': var9_source,
        'pauseBoolSourceEvidence': pause_source_evidence,
        'summary': {
            'hitDefControllers': len(hit_defs),
            'hitDefsWithNotVar9': sum(1 for h in hit_defs if h['hasNotVar9']),
            'hitDefsWithExplicitId': sum(1 for h in hit_defs if h['id'] is not None),
            'uniqueHitDefIds': len(hitdef_ids),
            'implementedMoveSourceHitDefs': len(mapped_lines),
            'implementedAttackDefinitions': len(implemented_attacks),
            'projectileIdExclusionsConverted': len(excluded_non_hd),
            'unresolved2030LatchConverted': 1 if 2030 in rule['latchHitDefIds'] else 0,
            'latchIdsNotSourceHitDefs': len(latch_non_hd),
            'blockedByStatus': dict(sorted(blocked_counts.items())),
        },
        'runtimeConvertedRule': rule,
        'projectileIdReferences': {
            'idsFrom2100': [i for i in range(2410, 2418)] + [i for i in range(2420, 2428)],
            'status': 'Projectile controllers, not HitDef IDs; projectile var(9)/exclusion modeling remains blocked.',
            'controllerLineSample': projectile_ids.get(2410),
        },
        'implementedAttacks': implemented_attacks,
        'hitDefs': hit_defs,
        'stateMinus2FileSha256': file_hashes.get('Zero2k0_-2.cns'),
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    report = build_report()
    text = json.dumps(report, ensure_ascii=False, indent=2) + '\n'
    if args.check:
        if not OUT.exists() or OUT.read_text(encoding='utf-8') != text:
            print('hitdef-audit.json is missing or stale')
            return 1
        print('hitdef-audit.json matches source evidence')
        return 0
    OUT.write_text(text, encoding='utf-8')
    print(json.dumps(report['summary'], ensure_ascii=False))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
