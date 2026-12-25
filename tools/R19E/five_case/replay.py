"""Reconcile private registry diagnostics with the official batch receipts."""
from collections import Counter
from pathlib import Path

from prepare import batch, diagnostic_domain, diagnostic_policy, inventory, read
from mugen_importer.air import select_equivalent_air_blocks
from mugen_importer.source_ir import build_ir, select_archive_positive_states


def source_inventory(source, air, policy, record):
    # Match the registry's equivalent-AIR normalization and state selection.
    raw = build_ir(source, select_equivalent_air_blocks(air)[0])
    selected, _ = select_archive_positive_states(raw)
    states = raw['states']
    text = [s for s in states if Path(s['file']).suffix.lower() == '.txt']
    counter = Counter(c['type'] for s in states for c in s['controllers'])
    extra = Counter(c['type'] for s in text for c in s['controllers'])
    if record and (counter - extra != Counter(record['controllers'])
                   or len(states) - len(text) != len(record['stateDefinitions'])):
        raise ValueError('R17 inventory difference requires investigation')
    postures = {dict(s['entries']).get('type') for s in states if s['number'] >= 0}
    if not set('SCA') <= postures:
        raise ValueError('diagnostic entry posture not observed')
    clips = policy['binding']['clips']
    actions = {a['action'] for a in raw['actions']}
    if any(clip['action'] not in actions for clip in clips.values()):
        raise ValueError('binding action absent from source AIR')
    return selected, dict(
        headings=len(states), uniqueNonnegative=len({s['number'] for s in states if s['number'] >= 0}),
        negativeHeadings=sum(s['number'] < 0 for s in states), commands=len(raw['commands']),
        controllers=sum(counter.values()), types=len(counter), textHeadings=len(text),
        textControllers=sum(extra.values()), suppressed=len(states) - len(selected['states']),
        compilerMembers='stateCompilerMembers' in raw['sourceInfo'],
        compilerOrder='stateCompilerOrder' in raw['sourceInfo'], bindingClips=len(clips),
        conditionErrors=len(raw['parseIssues']), airDiagnostics=len(raw['airDiagnostics']))


def replay(work, mode):
    manifest = work / f'{mode}.json'
    receipt = read(work / f'{mode}-receipt.json')
    if (receipt['manifestSha256'] != batch.digest(manifest)
            or receipt['compilerSha256'] != batch.compiler_fingerprint()):
        raise ValueError('manifest or importer changed after measurement')
    cases = batch.load_manifest(manifest)
    pins = list(inventory())
    if mode == 'neutral':
        requested = {case['caseId'] for case in cases}
        pins = [pin for pin in pins if pin[0] in requested]
    for pin, case, row in zip(pins, cases, receipt['cases'], strict=True):
        label, sha, def_sha, profile, record = pin
        if case['caseId'] != label or row['caseId'] != label or case['archiveSha256'] != sha:
            raise ValueError('case mismatch')
        for key in ('archive', 'policy', 'sourceDomain'):
            if batch.digest(work / case[key]) != row[key + 'Sha256']:
                raise ValueError(f'{label}: {key} changed after measurement')
        policy = read(work / case['policy'])
        domain = read(work / case['sourceDomain'])
        if policy != diagnostic_policy(profile) or domain != diagnostic_domain(mode):
            raise ValueError('different diagnostic configuration')
        if mode == 'ordered' and label == 'Krizalid' and row['status'] == 'compile-error':
            continue  # reproduced separately, never fill its nulls
        source, air, missing, proof = batch.archive_inputs(work / case['archive'], case['defFile'])
        if proof['zipSha256'] != sha or proof['definitionSha256'] != def_sha or row['definitionSha256'] != def_sha:
            raise ValueError('unexpected archive or DEF')
        fighter, binding, report = batch.compile_character(source, air, policy, label, label.lower(),
                                                           source_domain=domain)
        batch.apply_archive_gaps(fighter, binding, report, missing)
        if row['status'] != 'compiled' or any(row[k] != v for k, v in batch.measure(report).items()):
            raise ValueError(f'{label}: registry replay disagrees with batch')
        ir, facts = source_inventory(source, air, policy, record)
        facts['missingFields'] = sorted(gap['field'] for gap in missing)
        yield label, ir, facts, report
