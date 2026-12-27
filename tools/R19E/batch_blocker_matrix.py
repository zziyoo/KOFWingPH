"""Replay E20 from five local ZIPs. Emit only numeric evidence and fixed codes."""
import argparse
from collections import Counter
import csv
import hashlib
import io
import json
from pathlib import Path
import re
import subprocess
import zipfile

import batch_import_audit as batch
from mugen_importer.source_ir import build_ir

ROOT = batch.ROOT
BASE = '4e3d684e58e17c00830f6599ea54c7892ab9f1e8'
C2 = '5bc102c386b900cfa2777f630bafb5b89cc414d2'
# Independent pins from the five-archive Q4 replay, including the F7 and G2 CLI.
Q_COMPILER = '3e3558e16868b6b997923bae1f3d7519738c6e8567227b7067cae64443a17ba9'
Q_POLICIES = {
    'Terry98': '809c117b45f153abf4992cf5fef1b11ce0d290a28f1d7644e8c5748023dc3430',
    'CloneZero2000': '4ad448667ee87f0289f0b3720f2eda797ffcd03cf9ec7e82f13193889417a546',
    'KyoOrochiType': 'e23f8a10f8be4828ff0958e1ff74192538f25b642cebb7783d111323ad6bb97b',
    'Rugal2002': '7569c39082fbc37c18ffef55655b2e7e5bae7dc9539e5e0d4d3a1938f5fb4f86',
    'Krizalid': '80f790e9e2cc015e9770349bd64b196b12d46c3b2575e2b79631022b84ef00bc',
}
MODES = {'standard': 5, 'ordered': 5, 'neutral': 4}
PROFILES = {
    'Terry98': 'MugenImporter/profiles/terry98',
    'CloneZero2000': 'R17/profiles/clone-zero-2000',
    'KyoOrochiType': 'R17/profiles/kyo-orochi',
    'Rugal2002': 'R17/profiles/rugal-2002',
    'Krizalid': 'R17/profiles/krizalid',
}
PHASES = ('parsed', 'locallyGenerated', 'dependencyClosed', 'finalLinked')
RECORD = ROOT / 'docs/r19-batch-blocker-matrix/matrix.csv'


def require(ok, message):
    if not ok:
        raise ValueError(message)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def config_sha(value):
    # Same sorted ASCII serialization as the private E20 manifests.
    return sha((json.dumps(value, sort_keys=True, indent=2) + '\n').encode('ascii'))


def compiler_sha(sources):
    fingerprint = hashlib.sha256()
    for name in sorted(sources, key=str.lower):
        fingerprint.update(name.encode('ascii') + b'\0')
        fingerprint.update(bytes.fromhex(sha(sources[name].replace(b'\r\n', b'\n'))))
    return fingerprint.hexdigest()


def verify_throw_delta(package, audits, current):
    # Derive the only permitted compiler from the frozen Q pin and the
    # reviewed F7 -> F9 changes. Never fingerprint the candidate as a baseline.
    q2 = 'e45d74d6ea9ecec22373f71546d50af9dbc39eda'
    f7 = 'ae5f12f0718ee05d8f3e398becb83dd914bf4e8f'
    f9 = 'bfd8748047c4a2cccf6a96d1eb0b02ae4a6514af'

    def sources(commit):
        data = subprocess.check_output(['git', 'archive', '--format=zip', commit, package, *audits], cwd=ROOT)
        with zipfile.ZipFile(io.BytesIO(data)) as archive:
            return {s: archive.read(s).replace(b'\r\n', b'\n') for s in archive.namelist()
                    if s in audits or (Path(s).parent.as_posix() == package and s.endswith('.py'))}

    expected, before, after = map(sources, (q2, f7, f9))
    require(compiler_sha(expected) == Q_COMPILER, 'compiler differs from Q integration')
    cli = package + '/__main__.py'
    modules = {package + '/' + name for name in ('root_throw.py', 'root_throw_real.py', 'root_throw_normal.py')}
    changed = {p for p in before.keys() | after.keys() if before.get(p) != after.get(p)}
    require(changed == modules | {cli}, 'unexpected F9 compiler delta')
    for name in modules:
        require(expected.get(name) == before.get(name), 'divergent F7 throw source')
        expected[name] = after[name]
    old = b'    if "--root-throw-1500" in sys.argv[1:]:'
    new = b'    if {"--root-throw-1500", "--root-throw-800"}.intersection(sys.argv[1:]):'
    require(before[cli].count(old) == expected[cli].count(old) == 1 and
            before[cli].replace(old, new) == after[cli], 'unreviewed F9 CLI delta')
    expected[cli] = expected[cli].replace(old, new)
    # Validate the Q7 revision against the entire independently reconstructed
    # F9 baseline. No local file or mutable branch is used as the new pin.
    reviewed = sources('70cee31d66861a1834546eff1b65ac664b129b55')
    allowed = {package + '/' + name + '.py' for name in (
        'act_selection', 'combat', 'common_states', 'component_assets',
        'palette_birth', 'source_objects', 'whole_registry')}
    changed = {p for p in expected.keys() | reviewed.keys() if expected.get(p) != reviewed.get(p)}
    require(changed == allowed and compiler_sha(reviewed) ==
            '8304c5fdb8232f6e8c8d54955e251e2de487f4bfe5593c9bc63be4ea0959b803', 'unexpected Q7 compiler delta')
    require({k: v.replace(b'\r\n', b'\n') for k, v in current.items()} == reviewed,
            'compiler differs from Q integration plus F9 and Q7')
    return expected


def verify_compilers():
    package = 'tools/MugenImporter/mugen_importer'
    audits = ['tools/R19E/batch_import_audit.py', 'tools/R19E/coverage_report.py']
    files = list((ROOT / package).glob('*.py')) + [ROOT / name for name in audits]
    current = {p.relative_to(ROOT).as_posix(): p.read_bytes() for p in files}
    baseline = verify_throw_delta(package, audits, current)
    # Recompute the original A2 pin independently. Match all common files byte
    # for byte after LF normalization, including the actual lowering code.
    data = subprocess.check_output(['git', 'archive', '--format=zip', C2, package, *audits], cwd=ROOT)
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        original = {s: archive.read(s) for s in archive.namelist()
                    if s in audits or (str(Path(s).parent.as_posix()) == package and s.endswith('.py'))}
    require(compiler_sha(original) == 'c58717ff2bc55ebf638226c838d23486a62669a3e217a6d4bbc69e584b25a6a8',
            'compiler differs from integrated A2')
    changed = {name for name in original
               if name not in baseline or original[name].replace(b'\r\n', b'\n') != baseline[name]}
    require(changed == {package + '/__main__.py', package + '/component_assets.py'},
            'unreviewed change to A2 sources')


def references():
    verify_compilers()
    refs = {}
    for mode, size in MODES.items():
        blob = f'{BASE}:docs/r19-e20-five-case/{mode}-receipt.json'
        receipt = json.loads(subprocess.check_output(['git', 'show', blob], cwd=ROOT))
        require(receipt['compilerSha256'] == '9c55ae093221f85ec082b4bc0dcaab2900030176bcc75c432ddcc83b0c5dc588',
                'unexpected original E20 compiler')
        blob = f'5bc102c386b900cfa2777f630bafb5b89cc414d2:docs/r19-explicit-animation-restart/{mode}-receipt.json'
        integrated = json.loads(subprocess.check_output(['git', 'show', blob], cwd=ROOT))
        for key in ('manifestSha256', 'compilerSha256'):
            integrated.pop(key)
            receipt.pop(key)
        require(integrated == receipt, 'published C2 and E20 results differ')
        rows = receipt['cases']
        require(len(rows) == size and all(r['status'] == 'compiled' for r in rows),
                'invalid E20 reference')
        refs[mode] = {r['caseId']: r for r in rows}
        require(len(refs[mode]) == size, 'duplicate reference case')
    return refs


def read(name):
    return json.loads((ROOT / name).read_bytes())


def policy_for(label, *, current=False):
    policy = read('tests/fixtures/generic-import/policy.json')
    native = read('tools/R19D/native-combat-policy.json')
    native.pop('note')
    policy.update(native)
    name = 'tools/' + PROFILES[label] + '.binding.json'
    live = read(name)
    original = json.loads(subprocess.check_output(['git', 'show', C2 + ':' + name], cwd=ROOT))
    require(dict(original, clips=live['clips']) == live, 'unexpected non-clip change')
    for binding in (original, live):
        for key in ('moves', 'moveSounds', 'effects'):
            binding.pop(key, None)
    require(config_sha(dict(policy, binding=live)) == Q_POLICIES[label], 'Q reaction policy drift')
    # D10's command slices and the published CSV use the C2 policies. The
    # archive replay below also runs the actual Q policies on the same input.
    policy['binding'] = live if current else original
    return policy


def domain_for(mode):
    domain = read('tests/fixtures/whole-import/domain.json')
    domain.update(entryPostures=['S', 'C', 'A'], nativeTerminals={}, sourceObjects={'schemaVersion': 2})
    if mode == 'ordered':
        domain['routeModel'] = 'E3'
    elif mode == 'neutral':
        domain.update(entryPostures=['S'], nativeTerminals={'0': 'Standing'}, rootNeutralState=0)
    return domain


def verify_zip(path, label, pin):
    # Full ZIP pin covers every byte, including Terry's unreferenced members.
    with zipfile.ZipFile(path, metadata_encoding=None if label == 'Terry98' else 'gb18030') as z:
        members = [m for m in z.infolist() if not m.is_dir()]
        definition, = [m for m in members if m.filename.lower().endswith('.def')]
        require(sha(z.read(definition)) == pin['definitionSha256'], 'DEF fingerprint mismatch')
        if label == 'Terry98':
            require(z.testzip() is None, 'ZIP CRC mismatch')
        else:
            inventory = read('docs/r17/sources/' + PROFILES[label].split('/')[-1] + '.json')
            expected = Counter((m['path'], m['bytes'], m['sha256']) for m in inventory['files'])
            actual = Counter((m.filename, m.file_size, sha(z.read(m))) for m in members)
            require(actual == expected, 'R17 inventory mismatch')
        return len(members)


# Match diagnostics in registry order. Never persist raw reasons, filenames or expressions.
REASONS = (
    ('duplicate object controller field', 'duplicate-object-field'),
    ('ownpal requires external/default palette', 'palette-at-birth'),
    ('unconsumed expression token', 'condition-token'),
    ('unproved inherited animation entry', 'inherited-clock'),
    ('no literal source command route', 'no-literal-CMD'),
    ('object-dependent trigger', 'object-trigger'),
    ('too many ordered trigger groups', 'trigger-group-limit'),
    ('unmapped ordered source condition: var', 'ordered-var'),
    ('source neutral: missing unconditional same-seat -2 initializer for var(10)', 'minus2-var10-init'),
    ('source neutral: requires explicit MUGEN 1.0', 'version-proof'),
    ('unresolved dynamic target of changestate', 'dynamic-ChangeState'),
)


def diagnostic(gap):
    reason = gap['reason']
    for prefix, code in REASONS:
        if reason.startswith(prefix):
            return code
    for pattern, code in (
        (r'authored object state (-?\d+) exists but its creation site did not lower', 'creator'),
        (r'missing source state (-?\d+)', 'missing-state'),
        (r'native adapter would shadow source state (-?\d+)', 'native-shadow'),
    ):
        match = re.match(pattern, reason)
        if match:
            return f'{code}-{int(match[1])}'
    raise ValueError('unclassified diagnostic, review locally')


def shared_sites(ir, gaps, parsed):
    blocked = {(g['file'], g['line']) for g in gaps if g['field'] == 'global'
               and g['reason'] == 'unconverted global controller or dynamic route: changestate'}
    targets = []
    for state in ir['states']:
        if state['number'] != -2:
            continue
        for c in state['controllers']:
            if c['type'] != 'changestate' or (c['file'], c['line']) not in blocked:
                continue
            values = [v for k, v in c['entries'] if k == 'value']
            if len(values) == 1 and re.fullmatch(r'-?[0-9]+', values[0]):
                targets.append(int(values[0]))
    require(targets, 'no shared literal -2 ChangeState site')
    return dict(minus2LiteralSites=len(targets), targetRootParsed=sum(n in parsed for n in targets))


def resources(components):
    # A failed SFF read cannot establish absence of a specific sprite.
    animations = components['animations'].values()
    frames = Counter(frame['resolution'] for anim in animations if not anim['spriteSourceIssue']
                     for frame in anim['frames'])
    return dict(animationsWithSffIssue=sum(bool(a['spriteSourceIssue']) for a in animations),
                missingSpriteFrames=frames['missing'], ambiguousSpriteFrames=frames['ambiguous'])


def project(mode, label, members, ir, missing, fighter, report, m):
    phases = report['phaseCoverage']
    # Check the real install boundary independently of the summary counters.
    require(not (report['installedInFighter'] or fighter['moves'] or fighter['commands']
                 or fighter.get('sourceNeutral') or report.get('sourceObjectPlan')
                 or m['finalLinkedObjectGraphs'] or m['wholeSourceLinked']
                 or any(phases['finalLinked'].values())),
            'unexpected installed product, review before reporting')
    if mode == 'neutral':
        neutral = report['rootNeutralCoverage']
        require(neutral['parsed'] == [0] and not any(neutral[p] for p in PHASES[1:]),
                'neutral source state has changed')
    fields = [g['field'] for g in missing]
    require(fields in ([], ['stcommon']), 'unexpected archive dependency')
    gaps = report['gaps']
    root = next(g for g in gaps if 'state' in g)
    dep = next(g for g in gaps if g['field'] == 'dependency')
    graphs = report['objectComponents']['components']
    local = phases['locallyGenerated']['object']
    groups = [g for g in graphs if set(local).intersection(g['states'])]
    row = dict(mode=mode, caseId=label, members=members, state0=sum(s['number'] == 0 for s in ir['states']))
    for phase in PHASES:
        for role in batch.ROLES:
            row[phase + role.title()] = m['phaseCounts'][phase][role]
    row.update(installedMoves=len(fighter['moves']), graphs=len(graphs),
               closedGraphs=m['closedObjectGraphs'], linkedGraphs=m['finalLinkedObjectGraphs'],
               gaps=m['gapCount'], archiveMissing='stcommon' if fields else 'none',
               unresolvedActions=sum(len(g['missingActions']) for g in graphs),
               incompleteRefs=sum(len(g['incompleteSpriteReferences']) for g in graphs),
               firstGap=diagnostic(gaps[0]), firstRoot=root['state'], rootReason=diagnostic(root),
               dependencyOwner=dep['state'], dependencyReason=diagnostic(dep),
               localObjects='|'.join(map(str, local)),
               localGroupStates='|'.join(str(n) for g in groups for n in g['states']),
               unloweredSitesInLocalGroups=sum(len(g['unloweredCreationSites']) for g in groups),
               incompleteProgramsInLocalGroups=sum(len(g['incompletePrograms']) for g in groups))
    row.update(resources(report['objectComponents']))
    row.update(shared_sites(ir, gaps, phases['parsed']['root']))
    row.update(compileStatus=m['compileStatus'], runtime='unverified')
    return row


def replay(paths):
    refs = references()
    archives = {batch.digest(p): p for p in paths}
    pins = refs['standard']
    require(set(archives) == {pin['archiveSha256'] for pin in pins.values()},
            'five distinct E20 ZIP fingerprints required')
    rows = {mode: [] for mode in MODES}
    for label in PROFILES:
        pin = pins[label]
        path = archives[pin['archiveSha256']]
        members = verify_zip(path, label, pin)
        sources, air, missing, provenance = batch.archive_inputs(path)
        ir = build_ir(sources, air)
        zeros = sum(s['number'] == 0 for s in ir['states'])
        for mode in MODES:
            if mode == 'neutral' and zeros != 1:
                continue
            expected = refs[mode][label]
            policy, domain = policy_for(label), domain_for(mode)
            require(provenance['zipSha256'] == expected['archiveSha256'] == expected['expectedArchiveSha256']
                    and provenance['definitionSha256'] == expected['definitionSha256']
                    and config_sha(policy) == expected['policySha256']
                    and config_sha(domain) == expected['sourceDomainSha256'], 'E20 input drift')
            fighter, binding, report = batch.compile_character(
                sources, air, policy, label, label.lower(), source_domain=domain)
            batch.apply_archive_gaps(fighter, binding, report, missing)
            actual = batch.measure(report)
            require(all(expected[k] == value for k, value in actual.items()), 'E20 measurement drift')
            row = project(mode, label, members, ir, missing, fighter, report, actual)
            current = policy_for(label, current=True)
            q_fighter, q_binding, q_report = batch.compile_character(
                sources, air, current, label, label.lower(), source_domain=domain_for(mode))
            batch.apply_archive_gaps(q_fighter, q_binding, q_report, missing)
            measured = batch.measure(q_report)
            require(measured == actual, 'Q measurement drift')
            require(project(mode, label, members, ir, missing, q_fighter, q_report, measured) == row,
                    'Q blocker row drift')
            rows[mode].append(row)
        print(label, 'verified', flush=True)
    for mode, group in rows.items():
        require([r['caseId'] for r in group] == list(refs[mode]), 'incomplete matrix')
    output = io.StringIO()
    writer = csv.DictWriter(output, fieldnames=rows['standard'][0].keys(), lineterminator='\n')
    writer.writeheader()
    for group in rows.values():
        writer.writerows(group)
    return output.getvalue()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archives', type=Path, nargs=5, required=True)
    parser.add_argument('--output', type=Path, help='new CSV, otherwise verify tracked matrix')
    args = parser.parse_args()
    try:
        result = replay(args.archives)
        if args.output:
            with args.output.open('x', encoding='ascii', newline='') as stream:
                stream.write(result)
        else:
            require(RECORD.read_text(encoding='ascii') == result, 'matrix differs')
    except Exception as exc:
        # Archive exceptions and converter errors may contain private source text.
        parser.exit(1, f'Audit failed ({type(exc).__name__}). No successful receipt.\n')
    print('E20 standard 5/5, ordered 5/5, neutral 4/4')


if __name__ == '__main__':
    main()
