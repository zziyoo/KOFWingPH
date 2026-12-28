"""Read-only comparison of the five explicitly authorized original packages.

Only counts/phase and safe error classes are emitted. No original data,
resource generation, installed roster, or runtime verification is claimed.
"""
from pathlib import Path
import argparse
import json
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/R19E'))
import batch_blocker_matrix as matrix
from mugen_importer.source_ir import build_ir

def policy_for(label):
    # Use the exact historically published live reaction-policy fingerprint;
    # the older C2 Git object is not required to replay that pinned input.
    policy = matrix.read('tests/fixtures/generic-import/policy.json')
    native = matrix.read('tools/R19D/native-combat-policy.json')
    native.pop('note')
    policy.update(native)
    binding = matrix.read('tools/' + matrix.PROFILES[label] + '.binding.json')
    for key in ('moves', 'moveSounds', 'effects'):
        binding.pop(key, None)
    policy['binding'] = binding
    matrix.require(matrix.config_sha(policy) == matrix.Q_POLICIES[label], 'live policy fingerprint drift')
    return policy


def audit(archives):
    refs = {r['caseId']: r for r in json.loads(
        (ROOT / 'docs/r19-e20-five-case/standard-receipt.json').read_text())['cases']}
    indexed = {matrix.batch.digest(path): path for path in archives}
    expected = {r['archiveSha256'] for r in refs.values()}
    matrix.require(set(indexed) == expected, 'unexpected authorized archive set')
    rows = []
    for label in matrix.PROFILES:
        reference = refs[label]
        path = indexed[reference['archiveSha256']]
        matrix.verify_zip(path, label, reference)
        sources, air, missing, provenance = matrix.batch.archive_inputs(path)
        matrix.require(provenance['definitionSha256'] == reference['definitionSha256']
                       and provenance['zipSha256'] == reference['archiveSha256'], 'archive identity drift')
        ir = build_ir(sources, air)
        zeros = sum(state['number'] == 0 for state in ir['states'])
        for mode in ('standard', 'ordered', 'neutral', 'ordered-neutral'):
            if mode in ('neutral', 'ordered-neutral') and zeros != 1:
                continue
            domain = matrix.domain_for('neutral' if mode == 'ordered-neutral' else mode)
            if mode == 'ordered-neutral':
                domain['routeModel'] = 'E3'
            row = {'caseId': label, 'mode': mode, 'status': 'compiled'}
            try:
                f, b, r = matrix.batch.compile_character(
                    sources, air, policy_for(label),
                    label, label.lower(), source_domain=domain)
                matrix.batch.apply_archive_gaps(f, b, r, missing)
                row.update(matrix.batch.measure(r))
                row['installed'] = len(r['installedInFighter'])
                # Hashes cover exact state identities and serialized compiler
                # products without publishing the authored program or assets.
                phase_ids = {phase: {role: sorted(r['phaseCoverage'][phase][role])
                                     for role in matrix.batch.ROLES}
                             for phase in matrix.batch.PHASES}
                row['phaseIdSha256'] = matrix.config_sha(phase_ids)
                row['productSha256'] = matrix.config_sha({
                    'fighter': f, 'binding': b,
                    'localObjectStates': r.get('localObjectStateProducts', {}),
                    'sourceObjectPlan': r.get('sourceObjectPlan'),
                    'installedStates': sorted(r['installedInFighter']),
                })
            except AttributeError as exc:
                # Distinguish the known baseline crash from unexpected failures.
                if str(exc) != "'tuple' object has no attribute 'values'":
                    raise
                row.update(status='ordered-neutral-map-overwritten',
                           phaseCounts=None, gapCount=None, installed=None,
                           wholeSourceLinked=None)
            rows.append(row)
    return {'scope': 'compile-only', 'rows': rows}

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archives', nargs=5, required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    args = parser.parse_args()
    with args.output.open('x', encoding='utf-8') as output:
        json.dump(audit(args.archives), output, indent=2, sort_keys=True)
        output.write('\n')
