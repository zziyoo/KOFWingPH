"""Recompute only the standard shortlist at 2c7fe75. Join extra normal attacks separately."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import re

from sample import LABELS, private, write_bytes
from analyze import controllers, gate_sets, replay, shortlist, site, surface_limits

CANDIDATE_SHA = '26eebec364d4bf3870f136b3553b037a534b7aba39af7077f12f8942e577669f'
EXTRA = {'T': (), 'Z': (200, 205, 400), 'K': (200, 205, 430, 400),
         'R': (200, 205, 400), 'D': (200, 201, 400)}
SLOT = re.compile(r'unresolved or not interval-proved root slot (f?var\(\d+\))$')


def standard(work):
    candidates = []
    comparison = []
    for code, (label, ir, facts, report) in zip(EXTRA, replay(work, 'standard'), strict=True):
        if label != LABELS[code]:
            raise ValueError('unexpected receipt order')
        roots = set(report['phaseCoverage']['parsed']['root'])
        objects = set(report['phaseCoverage']['parsed']['object'])
        graph_ids = {n: i for i, group in enumerate(report['objectComponents']['components'], 1)
                     for n in group['states']}
        adapters = {row['state']: row['capability'] for row in report['states']}
        sites = {site(c): (s['number'], c) for s in ir['states'] for c in s['controllers']}
        _, outside = controllers(label, sites, report['gaps'], roots, objects, adapters, graph_ids)
        primary, gates, groups, _ = gate_sets(report, sites, roots, objects)
        limits, _ = surface_limits(ir, adapters)
        _, selected = shortlist(label, ir, gates, adapters, outside, limits, [])
        candidates.extend(selected)
        slots = defaultdict(Counter)
        for gap in report['gaps']:
            if gap.get('stage') == 'root-route':
                match = SLOT.fullmatch(gap['reason'])
                if match:
                    for goal in set(sites[site(gap)][1]['stateDependencies']) & roots:
                        slots[goal][match[1]] += 1
        shape = {row['state']: int(row['returnShape']) for row in selected}
        for state in [*shape, *EXTRA[code]]:
            comparison.append(dict(case=code, state=state, original=int(state in shape),
                                   lastControlledZero=shape.get(state, ''), adapter=adapters.get(state) or '',
                                   first=primary[state], local='|'.join(sorted(gates[state])),
                                   slotStops='|'.join(f'{s}*{n}' for s, n in sorted(slots[state].items())),
                                   outside='|'.join(sorted(outside[state])), review=limits.get(state, '')))
        print(label, len(selected), 'candidates', groups['unconverted-global'], 'global diagnostics',
              groups['competition'], 'competition')
    canonical = (json.dumps(candidates, sort_keys=True, indent=2) + '\n').encode('ascii')
    if hashlib.sha256(canonical).hexdigest() != CANDIDATE_SHA:
        raise ValueError('canonical five_case shortlist changed')
    return comparison


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--standard', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    result = standard(private(args.standard))
    write_bytes(private(args.out), (json.dumps(result, indent=2) + '\n').encode('ascii'))
