"""R19-E5 layered coverage report over the whole-character conversion.

The report never hides, filters or rescopes a gap: every explicit gap of the
whole-character conversion is counted exactly once and assigned to one layer by an
auditable rule. The rule that fired is reported next to the count so the classification
can be re-checked against the source.
"""
import argparse
import json
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))

from mugen_importer.combat import archive_inputs, compile_character  # noqa: E402
from mugen_importer.source_ir import build_ir, summarize_gaps  # noqa: E402

LAYERS = ('parsedStates', 'generatedStates', 'runtimeVerifiedActions', 'unclosedDependencies',
          'nativeAdaptations', 'globalControllers', 'objectDependencies', 'explicitlyUnsupported')

# Rule table: (layer, reason predicate). The first matching rule wins; the rule id is reported.
DEPENDENCY = re.compile(r'(route target state not compiled|cancel source not compiled|'
                        r'automatic chain has no compiled root entry|missing transition state|'
                        r'unresolved external source value|missing required source|'
                        r'source has no complete entry|no compiled root entry|'
                        r'uncompiled or competing automatic transition)', re.I)
OBJECT = re.compile(r'(helper|parentvar|destroyself|selfstate|targetstate|targetbind|bindtoroot)', re.I)
NATIVE = re.compile(r'(unmapped character constant|air launch/fall|air\.velocity|independent slide|'
                    r'ground launch/pull|guard pull|inward target velocity|nonzero source corner|'
                    r'unmapped source reaction type|unsupported source air|projectile|'
                    r'conflicting character constant|duplicate state)', re.I)
GLOBAL = re.compile(r'(unmapped global controller|global)', re.I)


def classify(gap):
    """Return (layer, rule id) for one explicit gap."""
    reason = str(gap.get('reason', ''))
    field = str(gap.get('field', ''))
    if field == 'route' or DEPENDENCY.search(reason):
        return 'unclosedDependencies', 'dependency-on-another-state'
    if OBJECT.search(reason) or OBJECT.search(field):
        return 'objectDependencies', 'independent-object-semantics'
    if GLOBAL.search(reason):
        return 'globalControllers', 'global-controller'
    if NATIVE.search(reason):
        return 'nativeAdaptations', 'needs-native-system-adapter'
    return 'explicitlyUnsupported', 'unmapped-source-semantics'


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--archive', type=Path, required=True)
    p.add_argument('--def-file', required=True)
    p.add_argument('--output', type=Path, required=True)
    p.add_argument('--verified', type=Path, nargs='*', default=[],
        help='generated action folders that passed runtime verification')
    a = p.parse_args()
    sources, air, missing, provenance = archive_inputs(a.archive, a.def_file)
    policy = json.loads((ROOT / 'tests/fixtures/generic-import/policy.json').read_text())
    policy['attack'] = json.loads((ROOT / 'tools/R19D/native-combat-policy.json').read_text())
    policy['attack'].pop('note', None)
    policy['binding'] = json.loads((ROOT / 'tools/MugenImporter/profiles/terry98.binding.json').read_text(encoding='utf-8-sig'))
    fighter, binding, report = compile_character(sources, air, policy, 'CoverageAudit', 'terry98-coverage')

    ir = build_ir(sources, air)
    gaps = report['gaps']
    layers = {name: {'count': 0, 'rules': Counter(), 'examples': []} for name in LAYERS}
    for gap in gaps:
        layer, rule = classify(gap)
        entry = layers[layer]
        entry['count'] += 1
        entry['rules'][rule] += 1
        if len(entry['examples']) < 5:
            entry['examples'].append({'file': gap.get('file'), 'line': gap.get('line'),
                'field': gap.get('field'), 'reason': gap.get('reason')})
    for entry in layers.values():
        entry['rules'] = dict(sorted(entry['rules'].items(), key=lambda kv: -kv[1]))

    parsed = [s['number'] for s in ir['states'] if s['number'] >= 0]
    generated = sorted({row['state'] for row in report.get('convertedStates', [])})
    verified = []
    for folder in a.verified:
        path = Path(folder)
        if not path.is_dir():
            continue
        generated_file = path / 'fighter.json'
        if not generated_file.is_file():
            continue
        data = json.loads(generated_file.read_text(encoding='utf-8'))
        for move in data.get('moves', []):
            verified.append({'source': path.name, 'moveId': move.get('moveId'),
                'startupFrames': move.get('startupFrames'), 'activeFrames': move.get('activeFrames'),
                'recoveryFrames': move.get('recoveryFrames')})

    report_out = {
        'format': 1,
        'source': {'archive': str(a.archive), 'definition': a.def_file,
            'zipSha256': provenance.get('zipSha256'), 'memberSha256': provenance.get('memberSha256')},
        'wholeCharacter': {'status': report['status'], 'explicitGapCount': len(gaps),
            'convertedStateCount': len(generated), 'unroutedStateCount': len(report.get('unroutedStates', [])),
            'gapSummary': summarize_gaps(gaps),
            'triggerParseIssues': len(ir.get('parseIssues', [])),
            'triggerParseIssueList': ir.get('parseIssues', [])[:20]},
        'layers': {
            'parsedStates': {'count': len(parsed), 'sourceStates': len(parsed),
                'note': 'source states parsed into the IR (negative numbers are global routes)'},
            'generatedStates': {'count': len(generated), 'states': generated,
                'note': 'states that produced a move configuration'},
            'runtimeVerifiedActions': {'count': len(verified), 'actions': verified,
                'note': 'actions whose native configuration passed runtime verification'},
            'unclosedDependencies': layers['unclosedDependencies'],
            'nativeAdaptations': layers['nativeAdaptations'],
            'globalControllers': layers['globalControllers'],
            'objectDependencies': layers['objectDependencies'],
            'explicitlyUnsupported': layers['explicitlyUnsupported'],
        },
    }
    a.output.parent.mkdir(parents=True, exist_ok=True)
    a.output.write_text(json.dumps(report_out, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(json.dumps({'explicitGaps': len(gaps),
        'byLayer': {k: v['count'] for k, v in report_out['layers'].items()}}, indent=2))


if __name__ == '__main__':
    main()
