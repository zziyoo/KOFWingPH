"""Supplementary registry-only control. Vary DEF default ACT selection, nothing else."""
import argparse
from collections import Counter
from pathlib import Path

from prepare import batch, inventory, read, save


def audit(work):
    manifest = work / 'standard.json'
    receipt = read(work / 'standard-receipt.json')
    if (receipt['compilerSha256'] != batch.compiler_fingerprint()
            or receipt['manifestSha256'] != batch.digest(manifest)):
        raise ValueError('stale control input')
    results = []
    for pin, case, row in zip(inventory(), batch.load_manifest(manifest), receipt['cases'], strict=True):
        label, sha, def_sha, _, _ = pin
        if (case['caseId'] != label or row['caseId'] != label or batch.digest(work / case['archive']) != sha
                or batch.digest(work / case['policy']) != row['policySha256']
                or batch.digest(work / case['sourceDomain']) != row['sourceDomainSha256']):
            raise ValueError('control fingerprint mismatch')
        try:
            source, air, missing, proof = batch.archive_inputs(work / case['archive'], case['defFile'],
                                                               act_request='def-default')
        except ValueError as error:
            if str(error) != 'default ACT selection requires one authored Pal.Defaults list':
                raise
            results.append(dict(caseId=label, status='no-unique-authored-default', measurement=None))
            continue
        if proof['zipSha256'] != sha or proof['definitionSha256'] != def_sha:
            raise ValueError('unexpected source identity')
        fighter, binding, report = batch.compile_character(
            source, air, read(work / case['policy']), label, label.lower(),
            source_domain=read(work / case['sourceDomain']))
        batch.apply_archive_gaps(fighter, binding, report, missing)
        measurement = batch.measure(report)
        reasons = Counter()
        for gap in report['gaps']:
            if gap['field'] == 'ownpal':
                if gap['reason'].startswith('ownpal requires dynamic palette semantics:'):
                    reasons['dynamic-palette'] += 1
                elif gap['reason'].startswith('ownpal requires HelperVar(OwnPal)'):
                    reasons['live-palette-read'] += 1
                else:
                    raise ValueError('unclassified palette gate')
        results.append(dict(caseId=label, status='compiled', slot=source.act_selection.slot,
                            sameBatchMetrics=all(row[k] == v for k, v in measurement.items()),
                            ownPalReasons=dict(reasons), measurement=measurement))
    return dict(scope='supplementary-registry-def-default', cases=results)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', type=Path, required=True)
    args = parser.parse_args()
    save(args.work / 'default-act.json', audit(args.work))
