"""Opt-in D2 dependency ledger. No lowering, scheduling, execution or installation."""
import argparse
from collections import Counter
import csv
import io
from pathlib import Path
import re

import batch_blocker_matrix as d
from batch_blocker_matrix import require
from mugen_importer.source_ir import select_archive_positive_states

RECORDS = d.ROOT / 'docs/r19-global-literal-changestate'
GAP = 'unconverted global controller or dynamic route: changestate'


def literal(controller):
    values = [v for k, v in controller['entries'] if k == 'value']
    if len(values) != 1 or not re.fullmatch('[0-9]{1,10}', values[0]):
        return None
    n = int(values[0])
    return n if n <= 2147483647 else None


def resolve(target, definitions, phases):
    root = target in phases['parsed']['root']
    obj = target in phases['parsed']['object']
    closed = target in phases['dependencyClosed']['root']
    count = definitions[target]
    require(not closed or root and count == 1 and not obj, 'inconsistent root closure')
    if count == 0:
        require(not root and not obj, 'parsed without definition')
        return 'missing'
    if count != 1 or root and obj:
        return 'ambiguous'
    if not root:
        return 'object-only' if obj else 'not-parsed'
    return 'target-closed' if closed else 'defined-unclosed'


def register(ir, report):
    """Join by physical site, not destination. Only observe post-archive coverage."""
    owners = [s for s in ir['states'] if s['number'] == -2]
    if not owners:
        return []
    require(len(owners) == 1 and not owners[0]['entries'], 'unsupported -2 scope')
    controllers = owners[0]['controllers']
    blocked = Counter((g['file'], g['line']) for g in report['gaps']
                      if g['field'] == 'global' and g['reason'] == GAP)
    effective, _ = select_archive_positive_states(ir)
    raw = Counter(s['number'] for s in ir['states'])
    definitions = Counter(s['number'] for s in effective['states'])
    phases = report['phaseCoverage']
    pauses = '|'.join(f"{i}-{c['type']}" for i, c in enumerate(controllers, 1)
                      if c['type'] in ('pause', 'superpause'))
    rows = []
    for order, c in enumerate(controllers, 1):
        kinds = [value.lower() for key, value in c['entries'] if key == 'type']
        require('changestate' not in kinds or kinds == ['changestate'], 'ambiguous controller type')
        if c['type'] != 'changestate':
            continue
        target = literal(c)
        if target is None:
            continue  # Leave nonliteral/invalid sites to the original global blocker.
        require(blocked[c['file'], c['line']] == 1, 'no unique unconverted site')
        keys = Counter(k for k, _ in c['entries'])
        require(kinds == ['changestate'] and c['stateDependencies'] == [target], 'invalid source edge')
        require(c['condition'] is not None, 'unparsed trigger groups')
        require(keys['ignorehitpause'] <= 1 and c['semantics']['ignorehitpause'] in ('0', '1'),
                'unsupported hitpause flag')
        sizes = []
        while keys[f'trigger{len(sizes) + 1}']:
            sizes.append(keys[f'trigger{len(sizes) + 1}'])
        require(sizes and sum(sizes) + keys['triggerall'] ==
                sum(n for k, n in keys.items() if k.startswith('trigger')), 'invalid trigger grouping')
        resolution = resolve(target, definitions, phases)
        rows.append(dict(order=order, total=len(controllers), line=c['line'],
                         allCount=keys['triggerall'], groupSizes='|'.join(map(str, sizes)),
                         conditionSha256=d.config_sha(c['condition']),
                         ignoreHitPause=c['semantics']['ignorehitpause'] if keys['ignorehitpause'] else 'default-0',
                         pauseControllers=pauses or 'none', target=target,
                         rawDefinitions=raw[target], effectiveDefinitions=definitions[target],
                         parsedRoot=int(target in phases['parsed']['root']),
                         generatedRoot=int(target in phases['locallyGenerated']['root']),
                         targetClosed=int(target in phases['dependencyClosed']['root']),
                         resolution=resolution, dispatch='blocked'))
    return rows


def as_csv(rows):
    stream = io.StringIO()
    writer = csv.DictWriter(stream, fieldnames=rows[0].keys(), lineterminator='\n')
    writer.writeheader()
    writer.writerows(rows)
    return stream.getvalue()


def measure(label, mode, sources, air, ir, missing, members, pin):
    policy, domain = d.policy_for(label), d.domain_for(mode)
    require(d.config_sha(policy) == pin['policySha256'] and
            d.config_sha(domain) == pin['sourceDomainSha256'], 'input policy drift')
    fighter, binding, report = d.batch.compile_character(
        sources, air, policy, label, label.lower(), source_domain=domain)
    d.batch.apply_archive_gaps(fighter, binding, report, missing)
    before = d.batch.measure(report)
    require(all(pin[k] == v for k, v in before.items()), 'E20 receipt drift')
    original = d.config_sha([fighter, binding, report])
    sites = register(ir, report)
    require(original == d.config_sha([fighter, binding, report]), 'registration mutated compiler output')
    after = d.batch.measure(report)
    row = d.project(mode, label, members, ir, missing, fighter, report, after)
    require(len(sites) == row['minus2LiteralSites'] and
            sum(s['parsedRoot'] for s in sites) == row['targetRootParsed'], 'D site mismatch')
    return row, sites


def replay(paths):
    refs = d.references()
    archives = {d.batch.digest(path): path for path in paths}
    require(set(archives) == {p['archiveSha256'] for p in refs['standard'].values()}, 'ZIP drift')
    matrix = {mode: [] for mode in d.MODES}
    ledger = []
    for label in d.PROFILES:
        pin = refs['standard'][label]
        path = archives[pin['archiveSha256']]
        members = d.verify_zip(path, label, pin)
        sources, air, missing, provenance = d.batch.archive_inputs(path)
        ir = d.build_ir(sources, air)
        for mode in d.MODES:
            if mode == 'neutral' and sum(s['number'] == 0 for s in ir['states']) != 1:
                continue
            expected = refs[mode][label]
            require(provenance['zipSha256'] == expected['archiveSha256'] == expected['expectedArchiveSha256']
                    and provenance['definitionSha256'] == expected['definitionSha256'], 'archive drift')
            row, sites = measure(label, mode, sources, air, ir, missing, members, expected)
            matrix[mode].append(row)
            if mode == 'standard':
                standard = sites
                ledger.extend(dict(caseId=label, **s) for s in sites)
            else:
                require(standard == sites, 'mode-dependent site evidence')
        print(label, len(standard), 'sites checked', flush=True)
    rows = [row for group in matrix.values() for row in group]
    require(as_csv(rows) == d.RECORD.read_text(encoding='ascii'), 'D matrix drift')
    require(len(ledger) == 13 and len(rows) == 14, 'incomplete audit')
    # The entire D CSV is identical. Keep only the phase columns plus the new diagnostic count.
    coverage = []
    for row in rows:
        counts = {phase + role.title(): row[phase + role.title()] for phase in d.PHASES for role in d.batch.ROLES}
        coverage.append(dict(mode=row['mode'], caseId=row['caseId'], **counts,
                             registered=row['minus2LiteralSites'], gaps=row['gaps'],
                             vsD='unchanged', runtime=row['runtime']))
    return {'sites.csv': as_csv(ledger), 'coverage.csv': as_csv(coverage)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archives', type=Path, nargs=5, required=True)
    parser.add_argument('--output', type=Path, help='new directory, otherwise verify public records')
    args = parser.parse_args()
    try:
        results = replay(args.archives)
        if args.output:
            args.output.mkdir(parents=True, exist_ok=False)
        for name, data in results.items():
            if args.output:
                with (args.output / name).open('x', encoding='ascii', newline='') as out:
                    out.write(data)
            else:
                require((RECORDS / name).read_text(encoding='ascii') == data, 'record mismatch')
    except Exception as error:
        parser.exit(1, f'No verified D2 result ({type(error).__name__}).\n')
    print('D2: 13 sites, 14 unchanged rows, zero new closures or links.')


if __name__ == '__main__':
    main()
