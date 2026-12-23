"""Read-only resource gap matrix for one authorized Terry MUGEN archive.

Reuses the independent R19-C source auditor for SFF/AIR/DEF parsing without
changing it.  Emits metadata only: no sprite/palette/audio bytes, no original
source lines and no local absolute paths.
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
sys.path.insert(0, str(ROOT / 'tools' / 'R19C_SourceAudit'))
import source_audit as source_audit  # noqa: E402

TERRY_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'



def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def resolve_member(zf: zipfile.ZipFile, name: str):
    names = set(zf.namelist())

    def one(leaf):
        hits = sorted(n for n in names if n.rsplit('/', 1)[-1].lower() == leaf.lower())
        if len(hits) != 1:
            raise ValueError(f'expected exactly one member named {leaf}, got {len(hits)}')
        return hits[0]

    return one(name)


def resolve_def_file(names, def_member: str, item: str):
    """Resolve a DEF-relative file without letting another directory win.

    Priority: actual DEF-relative path, then archive-root path, then a unique
    basename fallback.  Missing and ambiguous names return diagnostics instead
    of selecting an arbitrary same-named member.
    """
    rel = item.replace('\\', '/')
    while rel.startswith('./'):
        rel = rel[2:]
    rel = rel.lstrip('/')
    base = def_member.rsplit('/', 1)[0] + '/' if '/' in def_member else ''
    names = set(names)
    def_relative = base + rel if base else rel
    if def_relative in names:
        return def_relative, 'def-relative', []
    if rel in names:
        return rel, 'archive-root', []
    leaf = rel.rsplit('/', 1)[-1].lower()
    matches = sorted(n for n in names if n.rsplit('/', 1)[-1].lower() == leaf)
    if len(matches) == 1:
        return matches[0], 'unique-basename-fallback', matches
    if len(matches) > 1:
        return None, 'ambiguous', matches
    return None, 'missing', []


def def_files_order(sections):
    files = next((s['entries'] for s in sections if s['name'] == 'files'), [])
    d = {k: v for k, v in files}
    order = []
    st = [(k, v) for k, v in d.items() if re.fullmatch(r'st\d*', k)]
    st.sort(key=lambda kv: (0 if kv[0] == 'st' else 1, int(kv[0][2:] or 0)))
    order += [v.replace('\\', '/') for _, v in st]
    for key in ('cmd', 'stcommon'):
        if key in d:
            order.append(d[key].replace('\\', '/'))
    return d, order


def parse_state_anim_refs(text: str, member: str):
    """Read-only anim bindings and var(39)/state metadata from CNS/CMD text."""
    lines = re.split(r'\r\n|\n|\r', text)
    literal_refs = {}          # action -> set(states)
    dynamic_bindings = []      # {state, member, line, kind, literals}
    state_defs = []
    current_state = None
    current_ctl = None

    def add_ref(action, state):
        if state is not None and action >= 0:
            literal_refs.setdefault(action, set()).add(state)

    def close_ctl():
        nonlocal current_ctl
        if current_ctl is None or current_state is None:
            current_ctl = None
            return
        typ = current_ctl['type']
        entries = current_ctl['entries']
        d = {k: v for k, v in entries}
        if typ in ('changeanim',) and 'value' in d:
            val = d['value'].strip()
            if re.fullmatch(r'\d+', val):
                add_ref(int(val), current_state['number'])
            elif val:
                nums = sorted({int(x) for x in re.findall(r'\b\d+\b', val)
                               if int(x) >= 150})
                dynamic_bindings.append({'state': current_state['number'], 'member': member,
                                         'line': current_ctl['line'], 'kind': typ,
                                         'numericLiterals': nums})
        if typ == 'explod' and 'anim' in d:
            val = d['anim'].strip()
            if re.fullmatch(r'\d+', val):
                add_ref(int(val), current_state['number'])
            elif val:
                nums = sorted({int(x) for x in re.findall(r'\b\d+\b', val)
                               if int(x) >= 150})
                dynamic_bindings.append({'state': current_state['number'], 'member': member,
                                         'line': current_ctl['line'], 'kind': typ,
                                         'numericLiterals': nums})
        current_ctl = None

    for line_no, raw in enumerate(lines, 1):
        code = raw.split(';', 1)[0].strip()
        if not code:
            continue
        if code.startswith('[') and code.endswith(']'):
            tag = code[1:-1].strip()
            m = re.fullmatch(r'statedef\s+(-?\d+)', tag, re.I)
            if m:
                close_ctl()
                n = int(m.group(1))
                current_state = {'number': n, 'member': member, 'line': line_no}
                state_defs.append(current_state)
                continue
            if re.match(r'state\b', tag, re.I) or re.fullmatch(r'state\s*', tag, re.I):
                close_ctl()
                current_ctl = {'line': line_no, 'member': member, 'entries': []}
                continue
            close_ctl()
            current_state = None
            continue
        if current_state is None:
            continue
        if '=' not in code:
            continue
        k, v = [x.strip() for x in code.split('=', 1)]
        kl = k.lower()
        if current_ctl is None:
            # StateDef header properties (anim = N or anim = expression).
            if kl == 'anim' and current_state['number'] >= 0:
                if re.fullmatch(r'\d+', v):
                    add_ref(int(v), current_state['number'])
                elif v:
                    nums = sorted({int(x) for x in re.findall(r'\b\d+\b', v) if int(x) >= 150})
                    dynamic_bindings.append({'state': current_state['number'], 'member': member,
                                             'line': line_no, 'kind': 'statedef-anim',
                                             'numericLiterals': nums})
            continue
        if kl == 'type':
            current_ctl['type'] = v.lower()
        else:
            current_ctl['entries'].append((kl, v))
    close_ctl()
    return {'stateDefs': state_defs, 'literalRefs': literal_refs,
            'dynamicBindings': dynamic_bindings}


def parse_source_anims(zf: zipfile.ZipFile, def_member: str, sections):
    files, order = def_files_order(sections)
    names = zf.namelist()
    refs = defaultdict(set)
    dynamic = []
    states = []
    resolution = []
    diagnostics = []
    for item in order:
        member, method, candidates = resolve_def_file(names, def_member, item)
        resolution.append({'item': item, 'member': member, 'method': method})
        if member is None:
            diagnostics.append({'scope': 'sourceFile', 'item': item,
                                'status': method, 'candidates': candidates})
            continue
        text = zf.read(member).decode('latin1')
        parsed = parse_state_anim_refs(text, member)
        states.extend(parsed['stateDefs'])
        for action, owners in parsed['literalRefs'].items():
            refs[action].update(owners)
        dynamic.extend(parsed['dynamicBindings'])
    return refs, dynamic, states, order, resolution, diagnostics


def sprite_payload_hash(raw_sff: bytes, subheader: int, sprite):
    start = sprite['offset'] + subheader
    end = start + sprite['length']
    return hashlib.sha256(raw_sff[start:end]).hexdigest()[:16]


def analyze_archive(archive: Path, def_leaf='Terry-KOF98.def'):
    raw = archive.read_bytes()
    archive_sha = sha256(raw)
    with zipfile.ZipFile(archive) as zf:
        def_name = def_leaf if def_leaf in zf.namelist() else resolve_member(zf, def_leaf)
        def_bytes = zf.read(def_name)
        sections = source_audit.parse_definition(def_bytes.decode('gbk', errors='replace'))
        file_blocks=[s['entries'] for s in sections if s['name']=='files']
        if len(file_blocks)!=1:
            raise ValueError('expected one DEF Files section')
        def declared_asset(key):
            refs=[v for k,v in file_blocks[0] if k==key]
            if len(refs)!=1:
                raise ValueError('expected exactly one DEF '+key+' reference')
            member,method,_=resolve_def_file(zf.namelist(),def_name,refs[0])
            if member is None or method not in ('def-relative','archive-root'):
                raise ValueError('unproved DEF '+key+' resource location: '+method)
            return member
        sff_name=declared_asset('sprite')
        air_name=declared_asset('anim')
        sff_bytes=zf.read(sff_name)
        air_bytes=zf.read(air_name)
        sff=source_audit.parse_sff(sff_bytes)
        actions,air_diags=source_audit.parse_air(air_bytes.decode('latin1'))
        anim_refs, dynamic_bindings, state_defs, order, state_resolution, path_diagnostics = \
            parse_source_anims(zf, def_name, sections)
        all_members = {n: {'bytes': zf.getinfo(n).file_size,
                           'sha256': sha256(zf.read(n))}
                       for n in zf.namelist() if not n.endswith('/')}
        act_members = sorted(n for n in zf.namelist()
                             if n.lower().endswith('.act'))

    present_keys = set(sff['keys'])
    actions_by_id = defaultdict(list)
    for action in actions:
        actions_by_id[action['id']].append(action)

    # Missing sprite keys and their exact frame/action references.
    missing = defaultdict(lambda: {'frames': [], 'actions': set()})
    action_frames = {}
    for action in actions:
        action_frames[action['id']] = action_frames.get(action['id'], 0) + len(action['frames'])
        for frame in action['frames']:
            if frame['group'] < 0 or frame['image'] < 0:
                continue
            key = (frame['group'], frame['image'])
            if key not in present_keys:
                missing[key]['frames'].append({'action': action['id'], 'line': frame['line'],
                                               'time': frame['time']})
                missing[key]['actions'].add(action['id'])
    missing_rows = []
    for (g, i), info in sorted(missing.items(), key=lambda kv: (-len(kv[1]['actions']), -len(kv[1]['frames']), kv[0])):
        acts = sorted(info['actions'])
        refs = sorted({s for a in acts for s in anim_refs.get(a, ())})
        missing_rows.append({
            'sprite': f'{g},{i}', 'group': g, 'image': i, 'availableInSff': False,
            'frameRefs': len(info['frames']), 'actions': acts, 'actionCount': len(acts),
            'literalStateRefs': refs,
            'framesSample': info['frames'][:5],
            'classification': 'missing-resource',
        })

    # Duplicate AIR action IDs (reference engine keeps the first and warns).
    duplicate_actions = []
    for action_id, blocks in sorted(actions_by_id.items()):
        if len(blocks) < 2:
            continue
        signatures = []
        for block in blocks:
            signature = tuple((f['group'], f['image'], f['x'], f['y'], f['time'],
                               f['flip'], f['blend'], tuple(f['extra']))
                              for f in block['frames'])
            signatures.append(signature)
        duplicate_actions.append({
            'action': action_id,
            'blocks': [{'member': air_name, 'line': block['line'], 'frames': len(block['frames']),
                        'frameSignatureSha256': sha256(json.dumps(sig).encode())}
                       for block, sig in zip(blocks, signatures)],
            'identicalFrames': len(set(signatures)) == 1,
            'literalStateRefs': sorted(anim_refs.get(action_id, ())),
            'engineRule': 'first-definition-wins; later duplicate ignored with warning',
            'classification': 'direct-source-semantics',
        })

    # Duplicate SFF key metadata (payload hashes are metadata, never pixel copies).
    duplicate_sprites = []
    for (g, i), indices in sorted(sff['keys'].items()):
        if len(indices) < 2:
            continue
        rows = []
        for idx in indices:
            sp = sff['sprites'][idx]
            rows.append({
                'index': idx, 'offset': sp['offset'], 'length': sp['length'],
                'x': sp['x'], 'y': sp['y'], 'size': list(sp['size']),
                'kind': sp['kind'], 'bank': sp.get('bank'),
                'payloadSha256_16': sprite_payload_hash(sff_bytes, sff['subheader'], sp),
            })
        duplicate_sprites.append({
            'sprite': f'{g},{i}', 'indices': indices, 'records': rows,
            'identicalPayload': len({r['payloadSha256_16'] for r in rows}) == 1,
            'literalStateRefs': sorted(anim_refs.get(g, ())),
            'airReferenced': any((f['group'], f['image']) == (g, i)
                                 for a in actions for f in a['frames']),
            'engineRule': 'first sprite record wins; duplicate index ignored with warning',
            'classification': 'direct-source-semantics',
        })

    # Held frames and blend effects per action (source-valid capability gaps).
    held = []
    blend = []
    for action_id, blocks in sorted(actions_by_id.items()):
        for block in blocks:
            held_frames = [f for f in block['frames'] if f['time'] == -1]
            if held_frames:
                final_only = all(f is block['frames'][-1] for f in held_frames)
                held.append({'action': action_id, 'line': block['line'],
                             'heldFrames': len(held_frames), 'finalFrameOnly': final_only,
                             'totalFrames': len(block['frames']),
                             'literalStateRefs': sorted(anim_refs.get(action_id, ()))})
            blend_frames = [f for f in block['frames'] if f['blend']]
            if blend_frames:
                blend.append({'action': action_id, 'line': block['line'],
                              'frames': len(blend_frames),
                              'tokens': dict(sorted(Counter(f['blend'] for f in blend_frames).items())),
                              'literalStateRefs': sorted(anim_refs.get(action_id, ()))})

    # DEF palette modes and legally usable same-package ACT references.
    info = next((s['entries'] for s in sections if s['name'] == 'info'), [])
    info_map = {k: v for k, v in info}
    defaults = info_map.get('pal.defaults')
    default_slot = int(defaults) if defaults and re.fullmatch(r'\d+', defaults) else None
    files_entries = next((s['entries'] for s in sections if s['name'] == 'files'), [])
    pal_decl = [(k, v) for k, v in files_entries if re.fullmatch(r'pal\d+', k)]
    base = def_name.rsplit('/', 1)[0] + '/' if '/' in def_name else ''
    pal_rows = []
    pal_resolution = []
    for key, value in pal_decl:
        rel = value.replace('\\', '/')
        member, method, candidates = resolve_def_file(all_members.keys(), def_name, rel)
        pal_resolution.append({'slot': int(key[3:]), 'item': rel,
                               'member': member, 'method': method})
        if member is None:
            path_diagnostics.append({'scope': 'palette', 'slot': int(key[3:]),
                                     'item': rel, 'status': method,
                                     'candidates': candidates})
        rows = all_members.get(member) if member else None
        pal_rows.append({'slot': int(key[3:]), 'declaredPath': rel, 'member': member,
                         'present': rows is not None,
                         'bytes': rows['bytes'] if rows else None,
                         'sha256': rows['sha256'] if rows else None,
                         'resolutionMethod': method})
    declared_members = {r['member'] for r in pal_rows if r['member']}
    referenced_declared_paths = {r['declaredPath'] for r in pal_rows}
    act_rows = []
    for member in act_members:
        rel = member[len(base):] if base and member.startswith(base) else member
        meta = all_members[member]
        act_rows.append({'member': member, 'bytes': meta['bytes'], 'sha256': meta['sha256'],
                         'declaredByDef': member in declared_members,
                         'declaredPath': rel})
    default_row = next((r for r in pal_rows if r['slot'] == default_slot), None)

    # Verify the independent source audit receipt when present.
    audit_json_path = ROOT / 'docs/r19c/source-integrity-audit.json'
    audit_receipt = None
    if audit_json_path.is_file():
        receipt=json.loads(audit_json_path.read_text(encoding='utf-8'))
        src=receipt.get('source',{})
        matched_receipt=(src.get('archiveSha256')==archive_sha and
                         src.get('definitionSha256')==sha256(def_bytes) and
                         src.get('members',{}).get('sffSha256')==sha256(sff_bytes) and
                         src.get('members',{}).get('airSha256')==sha256(air_bytes))
    else:
        matched_receipt=False
    if matched_receipt:
        audit_receipt = {
            'archiveSha256': receipt['source']['archiveSha256'],
            'missingCount': next(e['count'] for e in receipt['classifications']['unprovable']
                                 if e['id'] == 'air.missingSprites'),
            'missingKeys': next(e['keys'] for e in receipt['classifications']['unprovable']
                                if e['id'] == 'air.missingSprites'),
            'missingActions': next(e['affectedActions'] for e in receipt['classifications']['unprovable']
                                   if e['id'] == 'air.missingSprites'),
            'duplicateActionIds': receipt['inventory']['air']['duplicateActionIds'],
            'heldFrames': receipt['inventory']['frames']['held'],
            'heldActions': next(e['actions'] for e in receipt['classifications']['needsExtension']
                                if e['id'] == 'air.heldFrames'),
            'blendFrames': receipt['inventory']['frames']['blend'],
            'blendActions': next(e['actions'] for e in receipt['classifications']['needsExtension']
                                 if e['id'] == 'air.blend'),
            'duplicateSpriteKey': next(e['count'] for e in receipt['classifications']['needsExtension']
                                       if e['id'] == 'sff.duplicateSpriteKey'),
        }

    missing_frame_total = sum(r['frameRefs'] for r in missing_rows)
    missing_action_total = len({a for r in missing_rows for a in r['actions']})
    held_frames = sum(h['heldFrames'] for h in held)
    blend_frames = sum(b['frames'] for b in blend)
    summary = {
        'archiveSha256': archive_sha,
        'definitionSha256': sha256(def_bytes),
        'sffSha256': sha256(sff_bytes),
        'airSha256': sha256(air_bytes),
        'spriteRecords': sff['count'],
        'spriteKeys': len(present_keys),
        'airActions': len(actions),
        'airFrames': sum(len(a['frames']) for a in actions),
        'missingKeys': len(missing_rows),
        'missingFrameRefs': missing_frame_total,
        'missingAssociatedActions': missing_action_total,
        'duplicateAirActionIds': {str(d['action']): len(d['blocks']) for d in duplicate_actions},
        'duplicateSpriteKeyCount': len(duplicate_sprites),
        'heldFrames': held_frames,
        'heldActionBlocks': len(held),
        'heldDistinctActionIds': len({h['action'] for h in held}),
        'heldNonFinalFrameActions': sum(1 for h in held if not h['finalFrameOnly']),
        'blendFrames': blend_frames,
        'blendActionIds': sorted({b['action'] for b in blend}),
        'defPalSlots': len(pal_rows),
        'defPalSlotsPresent': sum(1 for r in pal_rows if r['present']),
        'defPalDefaultSlot': default_slot,
        'defPalDefaultPath': default_row['declaredPath'] if default_row else None,
        'declaredActMembers': len(declared_members),
        'archiveActMembers': len(act_rows),
        'unreferencedActMembers': sorted(r['declaredPath'] for r in act_rows if not r['declaredByDef']),
    }
    return {
        'schemaVersion': 1,
        'tool': 'R19C independent asset gap matrix',
        'source': {
            'archiveSha256': archive_sha, 'archiveBytes': len(raw),
            'members': {'def': def_name, 'defSha256': sha256(def_bytes),
                        'sff': sff_name, 'sffSha256': sha256(sff_bytes),
                        'air': air_name, 'airSha256': sha256(air_bytes)},
            'sourceFileOrder': order,
            'pathResolution': {
                'sourceFiles': state_resolution,
                'palettes': pal_resolution,
                'diagnostics': path_diagnostics,
            },
            'auditReceiptCheck': audit_receipt,
        },
        'summary': summary,
        'missingSpriteKeys': missing_rows,
        'duplicateAirActions': duplicate_actions,
        'duplicateSffKeys': duplicate_sprites,
        'heldFramesByAction': held,
        'blendFramesByAction': blend,
        'dynamicAnimBindings': dynamic_bindings,
        'defPaletteModes': {
            'defaultSlot': default_slot,
            'defaultFilePath': default_row['declaredPath'] if default_row else None,
            'slots': pal_rows,
            'archiveActMembers': act_rows,
            'uniqueActHashes': len({r['sha256'] for r in act_rows}),
        },
        'runtimeAcceptancePerformed': False,
        'limitations': [
            'Missing sprite keys are absent SFF records; palette/ACT changes cannot create them.',
            'Held-frame and additive-blend frames are source-valid capability gaps, not missing bytes.',
            'Duplicate AIR action IDs and duplicate SFF keys follow pinned first-wins reference rules.',
            'Only same-package DEF-declared assets are legally referenceable; other characters assets are never a source.',
        ],
    }


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--archive', type=Path, required=True)
    p.add_argument('--out', type=Path)
    p.add_argument('--def-file',default='Terry-KOF98.def',help='DEF archive member or unique leaf')
    args = p.parse_args(argv)
    result = analyze_archive(args.archive,args.def_file)
    text = json.dumps(result, ensure_ascii=False, indent=2) + '\n'
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(text, encoding='utf-8')
    print(json.dumps(result['summary'], ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
