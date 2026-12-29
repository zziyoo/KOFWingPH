"""Recompile the 14 registered archive/mode pairs with the three evidence-bound opt-ins.

Only fixed diagnostic codes, counts, line/state numbers and hashes leave the run.
The unchanged ZIP-only replay is an independent prerequisite for acceptance.
"""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / 'tools/Q6/Matrix'), str(ROOT / 'tools/Q7/Native')]
import replay as q6
from replay import d, literal, require
from verify import fingerprint, guard, read, write

BASE = 'b097eb22e0be51bc719b1f0fed8f9e1215357942'
COMMON = {'KyoOrochiType': (52, 712, 0, 23, 40, 0), 'Krizalid': (40, 917, 50, 145, 42, 59)}


def frozen(path):
    data = subprocess.check_output(['git', 'show', BASE + ':' + path], cwd=ROOT).replace(b'\r\n', b'\n')
    require(data == (ROOT / path).read_bytes().replace(b'\r\n', b'\n'), 'Q6 reference changed')
    return data


def inventory(label, f, b, r, m):
    p = r['phaseCoverage']
    generated = p['locallyGenerated']
    expected = dict(root=[COMMON[label][2]] if label in COMMON else [],
                    object=[185, 186, 187] if label == 'Terry98' else [])
    require(generated == expected and not r.get('localObjectStateProducts'), 'unexpected state inventory')
    for role in d.batch.ROLES:
        require(set(generated[role]) <= set(p['parsed'][role]) and
                not any(p[k][role] for k in ('dependencyClosed', 'finalLinked', 'coreVerified', 'windowsVerified')),
                'unexpected state promotion')
    require(not any((r['convertedStates'], r['installedInFighter'], r.get('sourceObjectPlan'), f.get('sourceNeutral'),
                     f['moves'], f['commands'], b['moves'], b['effects'], b['moveSounds'], r['releaseAccepted'],
                     r['objectGraph']['runtimeVerified'], m['wholeSourceLinked'], m['closedObjectGraphs'],
                     m['finalLinkedObjectGraphs'], any(t['pairLinked'] for t in r['targetStateTransfers'])))
            and m['compileStatus'] == 'incomplete', 'unreviewed installation')
    require(all(not w['active'] and w['program'] for w in r.get('nativeWinnerFragments', {}).get('products', []))
            and all(not (v['entryVerified'] or v['runtimeVerified'])
                    for v in r.get('localRangeControllers', {}).get('products', [])), 'active fragment')
    return {k: m['phaseCounts'][k] for k in d.PHASES}


def births(r, source):
    group, = [g for g in r['objectComponents']['components'] if 187 in g['states']]
    require(group['states'] == [185, 186, 187] and group['blockedCreatorOwners'] == [181, 183] and
            not any(group[k] for k in ('unloweredCreationSites', 'incompletePrograms', 'missingActions',
                                        'incompleteSpriteReferences', 'motionGaps', 'dependencyClosed', 'finalLinked')),
            'birth closure vs. owner boundary')
    products = r['objectBirthProducts']
    require(len(products) == 2 and products == source['objectBirthProducts'], 'CLI and matrix products differ')
    states = {}
    sites = []
    for p in products:
        require(p['birthDependencyClosed'] and not p['finalLinked'] and p['palette']['slot'] == 4 and
                p['rule']['birthPalette']['actSha256'] == p['palette']['actSha256'], 'invalid site')
        body = p['definition']
        for definition in [body, *body['states']]:
            program = definition['program']
            state = program['state']
            item = dict(state=state, controllers=len(program['controllers']), programSha256=d.config_sha(program))
            require(item['controllers'] and states.setdefault(state, item) == item, 'conflicting object state bodies')
        sites.append(dict(owner=p['ownerState'], target=p['entryState'], line=p['site']['controllerLine'],
                          slot=p['palette']['slot'], element=p['element'], tick=p['tick'],
                          compiledSiteSha256=fingerprint(p), birthDependencyClosed=True, finalLinked=False))
    require(sorted(states) == [185, 186, 187] and len(set(x['compiledSiteSha256'] for x in sites)) == 2,
            'missing or conflated bodies')
    return dict(sites=sites, objects=[states[k] for k in sorted(states)], blockedOwners=group['blockedCreatorOwners'])


def common(label, r, source):
    owner, line, target, decl, selected, repeated = COMMON[label]
    library = r['nativeCommon']
    product, = library['products']
    body = product['program']
    require(library == source['nativeCommon'] and len(library['selected']) == selected and
            len(library['declarations']) == 53 and library['repeatedPositiveDefinitions'] == repeated and
            body['state'] == target and body['line'] == decl and not (product['dependencyClosed'] or
            product['finalLinked']) and any(g['field'] == 'commonStateLink' for g in r['gaps']),
            'external definition or body drift')
    original, = [row for row in r['states'] if row['state'] == owner]
    edge, = [e for e in original['dependencies'] if e.get('line') == line]
    require(edge.get('provider') == 'ikemen-common-zss' and edge['generated'] and
            (edge['target'], edge['definitionLine']) == (target, decl) and
            not (edge['adapter'] or edge['dependencyClosed'] or edge['finalLinked']) and
            not any(g.get('state') == owner and g.get('line') == line and
                    g['reason'].startswith('missing source state') for g in r['gaps']), 'common edge')
    return dict(owner=owner, line=line, target=target, definitionLine=decl, programSha256=fingerprint(body),
                selectedDeclarations=selected, shadowed=len(library['shadowed']), repeated=repeated,
                dependencyClosed=False, finalLinked=False)


def run(archives, engine, proof, common_products, output):
    guard(output)
    baseline = json.loads(frozen('docs/integration-q6/matrix.json'))
    original = frozen('docs/r19-batch-blocker-matrix/matrix.csv')
    old = {(r['caseId'], r['mode']): r for r in csv.DictReader(original.decode('ascii').splitlines())}
    refs = d.references()
    paths = {d.batch.digest(p): p for p in archives.glob('*.zip')}
    require(len(paths) == 5 and set(paths) == {p['archiveSha256'] for p in refs['standard'].values()}, 'ZIP set')
    rows = {mode: [] for mode in d.MODES}
    packages = {}
    sites = []
    counts = Counter()
    for label in d.PROFILES:
        guard(output)
        pin = refs['standard'][label]
        path = paths[pin['archiveSha256']]
        members = d.verify_zip(path, label, pin)
        options, source, kind = {}, None, 'zip'
        if label == 'Terry98':
            options, kind = dict(act_request='def-default'), 'def-default'
            source = read(proof / '4/import-report.json')
        if label in COMMON:
            options, kind = dict(ikemen_root=engine), 'ikemen-common'
            source = read(common_products / label / 'import-report.json')
        src, air, missing, provenance = d.batch.archive_inputs(path, **options)
        ir = d.build_ir(src, air)
        state0 = sum(s['number'] == 0 for s in ir['states'])
        package = packages[label] = dict(archiveSha256=pin['archiveSha256'], path=kind, zipState0=state0, gaps={})
        for mode in d.MODES:
            # Preserve Q6's exact input cohort. A ZSS 0 is not a ZIP-native neutral StateDef.
            if label not in refs[mode]:
                require(label == 'KyoOrochiType' and mode == 'neutral' and state0 == 0, 'unexpected omission')
                continue
            ref = refs[mode][label]
            domain = d.domain_for(mode)
            require(provenance['zipSha256'] == ref['expectedArchiveSha256'] == ref['archiveSha256'] and
                    provenance['definitionSha256'] == ref['definitionSha256'] and not missing and
                    d.config_sha(domain) == ref['sourceDomainSha256'], 'source inventory')
            f, b, r = d.batch.compile_character(src, air, d.policy_for(label, current=True),
                                                 label, label.lower(), source_domain=domain)
            d.batch.apply_archive_gaps(f, b, r, missing)
            m = d.batch.measure(r)
            row = d.project(mode, label, members, ir, missing, f, r, m)
            previous = old[label, mode]
            if kind == 'zip':
                require({k: str(v) for k, v in row.items()} == previous, 'unexpected change to refusal')
            phases = inventory(label, f, b, r, m)
            coverage = r['phaseCoverage']
            first = q6.blockers(label, r)
            detail = (births(r, source) if label == 'Terry98' else
                      common(label, r, source) if label in COMMON else {})
            incoming = [e for s in r['states'] for e in s['dependencies'] if e.get('provider')]
            require(all(e['provider'] == 'ikemen-common-zss' and e['adapter'] is None and
                        not (e['dependencyClosed'] or e['finalLinked']) for e in incoming), 'terminal promotion')
            edges = literal.register(ir, r)
            selected = r.get('nativeCommon', {}).get('selected', [])
            for site in edges:
                target = site['target']
                site['commonIndexed'] = int(target in selected)
                site['commonGenerated'] = int(target in selected and target in coverage['locallyGenerated']['root'])
            identity = (detail, edges, {k: coverage[k] for k in d.PHASES})
            if mode == 'standard':
                standard = identity
                sites.extend(dict(caseId=label, **site) for site in edges)
                before = baseline['packages'][label]
                require(row['graphs'] == before['graphs'] and (kind != 'zip' or first == before['standardBlockers']),
                        'object inventory or preserved blockers')
                package.update(phases=phases, graphs=row['graphs'], standardBlockers=first, products=detail,
                               generated=coverage['locallyGenerated'], commonDeclaredOnly=len(selected) -
                               len(coverage['locallyGenerated']['root']))
                for phase, roles in phases.items():
                    counts.update({phase + role.title(): count for role, count in roles.items()})
                counts.update(graphs=row['graphs'], closedGraphs=row['closedGraphs'], linkedGraphs=row['linkedGraphs'],
                              wholeLinked=int(m['wholeSourceLinked']), birthSitesClosed=len(detail.get('sites', [])))
            else:
                require(standard == identity, 'mode-dependent products or global site drift')
            row.update(input=kind, localRoots='|'.join(map(str, coverage['locallyGenerated']['root'])),
                       birthSitesClosed=len(detail.get('sites', [])), indexedCommonEdges=len(incoming),
                       generatedCommonEdges=sum(e['generated'] for e in incoming),
                       priorGaps=int(previous['gaps']), priorDependency=previous['dependencyReason'])
            rows[mode].append(row)
            package['gaps'][mode] = row['gaps']
        print(label, package['gaps'], flush=True)
    flat = [r for group in rows.values() for r in group]
    require([(r['caseId'], r['mode']) for r in flat] == list(old) and len(flat) == 14 and len(sites) == 13,
            'incomplete audit')
    require(dict(counts) == dict(parsedRoot=796, parsedObject=70, locallyGeneratedRoot=2, locallyGeneratedObject=3,
                                dependencyClosedRoot=0, dependencyClosedObject=0, finalLinkedRoot=0, finalLinkedObject=0,
                                graphs=59, closedGraphs=0, linkedGraphs=0, wholeLinked=0, birthSitesClosed=2),
            'aggregate inventory')
    require([(s['target'], s['commonIndexed']) for s in sites if s['caseId'] == 'Krizalid'] ==
            [(120, 1), (130, 1), (121, 0), (131, 1)] and
            all(s['dispatch'] == 'blocked' and not s['commonGenerated'] for s in sites), 'global site drift')
    grid, ledger = [literal.as_csv(rows).encode('ascii') for rows in (flat, sites)]
    guard(output)
    output.mkdir()
    (output / 'matrix.csv').write_bytes(grid)
    (output / 'sites.csv').write_bytes(ledger)
    write(output / 'matrix.json', dict(base=BASE, rows=len(flat), globalSites=len(sites), standardTotals=dict(counts),
          baselineSha256=d.sha(original), matrixSha256=d.sha(grid), sitesSha256=d.sha(ledger), packages=packages))
    print(dict(counts))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('archives', 'engine', 'proof', 'common-products', 'output'):
        parser.add_argument('--' + key, type=Path, required=True)
    run(**vars(parser.parse_args()))
