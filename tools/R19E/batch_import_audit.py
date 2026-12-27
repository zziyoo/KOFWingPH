"""Run the same registered converter over a pinned, locally authorized ZIP corpus.

Read only: never extract archives, copy assets, write fighter files, or alter a
roster. Missing or unmeasured coverage is null, not zero. The result contains
case labels, fingerprints and counts only; no source text or private paths.
"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
import zipfile

from coverage_report import ROOT, classify
from mugen_importer.combat import apply_archive_gaps, archive_inputs, compile_character

PHASES = ('parsed', 'localSemantics', 'locallyGenerated', 'dependencyClosed',
          'finalLinked', 'coreVerified', 'windowsVerified', 'blockedUpstream')
ROLES = ('root', 'object')
CASE_KEYS = {'caseId', 'archive', 'defFile', 'archiveSha256', 'policy', 'sourceDomain'}


def digest(path):
    sha = hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            sha.update(block)
    return sha.hexdigest()


def compiler_fingerprint():
    # Include exact logic files, not the caller's mutable Git branch label.
    paths = list((ROOT / "tools/MugenImporter/mugen_importer").glob("*.py"))
    paths += [Path(__file__).resolve(), ROOT / "tools/R19E/coverage_report.py"]
    sha = hashlib.sha256()
    for path in sorted(paths):
        sha.update(path.relative_to(ROOT).as_posix().encode("ascii") + b"\0")
        sha.update(bytes.fromhex(digest(path)))
    return sha.hexdigest()


def load_manifest(path):
    raw = json.loads(path.read_text(encoding='utf-8-sig'))
    if not isinstance(raw, dict) or set(raw) != {'schemaVersion','cases'} or \
            type(raw['schemaVersion']) is not int or raw['schemaVersion'] != 1:
        raise ValueError('expected batch manifest schemaVersion 1')
    cases = raw['cases']
    if not isinstance(cases, list) or not cases:
        raise ValueError('batch requires a nonempty cases array')
    ids = set()
    for case in cases:
        if not isinstance(case, dict) or set(case) != CASE_KEYS or any(
                not isinstance(value, str) or not value.strip() for value in case.values()):
            raise ValueError('each case requires explicit label, archive, DEF, SHA-256, policy and source domain')
        label = case['caseId']
        if not re.fullmatch(r'[A-Za-z][A-Za-z0-9_-]{0,63}', label) or label.lower() in ids:
            raise ValueError('case IDs must be unique safe ASCII labels')
        if not re.fullmatch(r'[0-9a-f]{64}', case['archiveSha256']):
            raise ValueError('archive SHA-256 must be 64 lowercase hexadecimal digits')
        ids.add(label.lower())
    return cases


def measure(report):
    receipt = report['phaseCoverage']
    states = {}
    for phase in PHASES:
        states[phase] = {}
        for role in ROLES:
            values = receipt[phase][role]
            if not isinstance(values, list) or any(type(n) is not int for n in values) or len(set(values)) != len(values):
                raise ValueError('inconsistent coverage receipt')
            states[phase][role] = set(values)
    for role in ROLES:
        if not states['finalLinked'][role] <= states['dependencyClosed'][role]:
            raise ValueError('linked source state is not dependency closed')
        if states['coreVerified'][role] or states['windowsVerified'][role]:
            raise ValueError('compile-only operation cannot certify runtime')
    if report.get('releaseAccepted',False):
        raise ValueError('compile-only operation cannot certify release')
    counts = {phase:{role:len(states[phase][role]) for role in ROLES} for phase in PHASES}
    graphs = report.get('objectComponents', {}).get('components')
    if graphs is not None:
        for graph in graphs:
            if graph['finalLinked'] and (not graph['dependencyClosed'] or not set(graph['states']) <= states['finalLinked']['object'] or any(graph.get(k) for k in ('archiveBlocked', 'unloweredCreationSites', 'blockedCreatorOwners', 'incompletePrograms', 'missingActions', 'motionGaps', 'incompleteSpriteReferences'))):
                raise ValueError('incomplete object graph cannot be final linked')
    layers = Counter(classify(gap)[0] for gap in report['gaps'])
    status = report['status']
    linked = (status == 'isolated-generated-pending-runtime-validation' and not report['gaps']
              and bool(states['parsed']['root'])
              and all(states['parsed'][role] == states['finalLinked'][role] for role in ROLES)
              and (graphs is None or all(graph['finalLinked'] for graph in graphs))
              and not report.get('targetStatePairing') and not report.get('rootIdentityPairing'))
    return {'compileStatus':status, 'phaseCounts':counts, 'gapCount':len(report['gaps']),
            'gapsByLayer':dict(sorted(layers.items())),
            'objectGraphs':None if graphs is None else len(graphs),
            'closedObjectGraphs':None if graphs is None else sum(bool(g['dependencyClosed']) for g in graphs),
            'finalLinkedObjectGraphs':None if graphs is None else sum(bool(g['finalLinked']) for g in graphs),
            'wholeSourceLinked':linked, 'releaseAccepted':False}


def measure_case(case, base):
    label = case['caseId']
    row = {'caseId':label, 'expectedArchiveSha256':case['archiveSha256'],
           'archiveSha256':None, 'definitionSha256':None, 'policySha256':None, 'sourceDomainSha256':None,
           'status':'unavailable', 'missingInputs':[], 'failureStage':None,
           'compileStatus':None, 'phaseCounts':None, 'gapCount':None,
           'gapsByLayer':None, 'objectGraphs':None, 'closedObjectGraphs':None, 'finalLinkedObjectGraphs':None,
           'wholeSourceLinked':None, 'releaseAccepted':False}
    path, policy_path, domain_path = (base / case[key] for key in ('archive','policy','sourceDomain'))
    row['missingInputs']=[key for key,p in zip(('archive','policy','sourceDomain'),(path,policy_path,domain_path)) if not p.is_file()]
    if row['missingInputs']:
        return row
    stage='archive'
    try:
        row['archiveSha256'] = digest(path)
        if row['archiveSha256'] != case['archiveSha256']:
            row['status'] = 'fingerprint-mismatch'
            return row
        stage='configuration'
        policy_bytes, domain_bytes = policy_path.read_bytes(), domain_path.read_bytes()
        row['policySha256'] = hashlib.sha256(policy_bytes).hexdigest()
        row['sourceDomainSha256'] = hashlib.sha256(domain_bytes).hexdigest()
        policy, domain = (json.loads(data.decode('utf-8-sig')) for data in (policy_bytes,domain_bytes))
        if not isinstance(policy,dict) or not isinstance(domain,dict):
            raise ValueError('explicit registered policy and domain must be JSON objects')
        stage='archive'
        source, air, missing, provenance = archive_inputs(path,case['defFile'])
        if provenance['zipSha256'] != row['archiveSha256']:
            row['status'] = 'fingerprint-mismatch'
            return row
        row['definitionSha256'] = provenance['definitionSha256']
        stage='compilation'
        fighter, binding, report = compile_character(source,air,policy,label,label.lower(),source_domain=domain)
        apply_archive_gaps(fighter,binding,report,missing)
        stage='coverage-receipt'
        row.update(measure(report))
        row['status'] = 'compiled'
    except (OSError, ValueError, KeyError, TypeError, SyntaxError, UnicodeError, zipfile.BadZipFile, ArithmeticError):
        # A corrupt or unsupported input must be visible without copying the
        # exception (which may include private paths or source expressions).
        row['status'] = 'compile-error'
        row['failureStage'] = stage
    return row


def audit(manifest):
    cases = [measure_case(case,manifest.parent) for case in load_manifest(manifest)]
    measured = [row for row in cases if row['status']=='compiled']
    by_layer = Counter()
    affected = {}
    for row in measured:
        for layer,count in row['gapsByLayer'].items():
            by_layer[layer] += count
            affected.setdefault(layer,[]).append(row['caseId'])
    return {'schemaVersion':1, 'scope':'registered-source-compile-only',
            'manifestSha256':digest(manifest), 'compilerSha256':compiler_fingerprint(), 'cases':cases,
            'totals':{'compiledCases':len(measured),'unmeasuredCases':len(cases)-len(measured),
                      'fullyLinkedCases':sum(row['wholeSourceLinked'] for row in measured),
                      'runtimeVerifiedCases':0,'releaseAcceptedCases':0},
            'commonGapLayers':{layer:{'occurrences':by_layer[layer],'caseIds':affected[layer]}
                               for layer in sorted(by_layer)}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--manifest',type=Path,required=True)
    parser.add_argument('--output',type=Path,required=True)
    args = parser.parse_args()
    if args.output.exists():
        parser.error('choose a new audit report')
    try:
        result = audit(args.manifest)
    except (OSError, ValueError):
        parser.error('invalid or unreadable batch manifest')
    args.output.parent.mkdir(parents=True,exist_ok=True)
    with args.output.open('x',encoding='utf-8') as out:
        json.dump(result,out,indent=2,ensure_ascii=True)
        out.write('\n')
    print(json.dumps(result['totals'],sort_keys=True))


if __name__=='__main__':
    main()
