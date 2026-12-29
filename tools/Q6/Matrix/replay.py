"""Recompile the five original archives with the live policy. Emit no source or assets."""
import argparse
import csv
import json
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'tools/R19E'))
import batch_blocker_matrix as d
import global_literal_audit as literal
from batch_blocker_matrix import require

Q5 = 'a876eab8638d16964e4a7f890c9c767c53eb2171'
RECEIPT = ROOT / 'docs/integration-q6/matrix.json'


def frozen(path):
    pinned = subprocess.check_output(['git', 'show', f'{Q5}:{path}'], cwd=ROOT).replace(b'\r\n', b'\n')
    if path == 'tools/R19E/batch_blocker_matrix.py':
        # Only the compiler allowlist has evolved. Keep both the original
        # Q5 script and the reviewed Q7 pin change immutable.
        require(d.sha(pinned) == 'c37e0cbb4bb0c0100cf346189e6cf45951cbe949ffcb4f3886e0ecd40258a535',
                'unrecognized Q5 compiler verifier')
        current = (ROOT / path).read_bytes().replace(b'\r\n', b'\n')
        require(d.sha(current) == 'bedb68bac6aa089032946039481df4c3bf5d6d9ff4e6a22ea6a742af71e57186',
                'unrecognized Q7 compiler verifier')
        return current
    require((ROOT / path).read_bytes().replace(b'\r\n', b'\n') == pinned, 'Q5 file drift')
    return pinned


def reserve():
    require(shutil.disk_usage('D:/').free >= 3 * 1024**3, 'D: reserve')


def products(report, fighter, binding, measured, baseline):
    phases = report['phaseCoverage']
    states = report['localObjectStateProducts']
    require(sorted(map(int, states)) == sorted(phases['locallyGenerated']['object']), 'local inventory')
    local = []
    for key, p in states.items():
        program = p['program']
        require(p['kind'] == 'LocalObjectStateProgram' and int(key) == p['state'] == program['state']
                and program['controllers'] and not (p['finalLinked'] or p['coreBehaviorVerified']
                                                     or p['windowsVerified']), 'local object proof')
        local.append(dict(state=p['state'], incoming=p['incomingObjectStates'],
                          controllers=len(program['controllers']), programSha256=d.config_sha(program)))
    old = {int(s) for s in baseline['localObjects'].split('|') if s}
    new = set(map(int, states)) - old
    require(int(baseline['locallyGeneratedRoot']) == 0 and not phases['locallyGenerated']['root']
            and old.issubset(map(int, states)), 'revisit whole-state delta')

    # Local controller fragments and profile clips are not complete state programs.
    winners = report.get('nativeWinnerFragments', {}).get('products', [])
    ranges = report.get('localRangeControllers', {}).get('products', [])
    require(all(not w['active'] and w['program'] for w in winners)
            and all(not (c['entryVerified'] or c['runtimeVerified']) for c in ranges), 'active fragment')
    graphs = report['objectComponents']['components']
    install = dict(moves=len(fighter['moves']), commands=len(fighter['commands']),
                   installedStates=len(report['installedInFighter']), convertedStates=len(report['convertedStates']),
                   neutral=bool(fighter.get('sourceNeutral')), objectPlan=bool(report.get('sourceObjectPlan')),
                   boundMoves=len(binding['moves']), effects=len(binding['effects']), sounds=len(binding['moveSounds']),
                   linkedTransfers=sum(t['pairLinked'] for t in report['targetStateTransfers']),
                   closedGraphs=sum(g['dependencyClosed'] for g in graphs),
                   linkedGraphs=sum(g['finalLinked'] for g in graphs),
                   graphRuntimeVerified=report['objectGraph']['runtimeVerified'],
                   wholeSourceLinked=measured['wholeSourceLinked'], releaseAccepted=report['releaseAccepted'])
    require(not any(install.values()), 'unexpected installation or verification')
    return dict(phases={k: measured['phaseCounts'][k] for k in d.PHASES}, graphs=len(graphs),
                localPrograms=local, addedVsQ5=dict(root=[], object=sorted(new)),
                winnerControllerLines=[w['controllerLine'] for w in winners],
                rangeControllerLines=[c['line'] for c in ranges], install=install)


def blockers(label, report):
    gaps = report['gaps']
    first = next(g for g in gaps if g['field'] == 'dependency')
    result = dict(firstDependency=dict(owner=first['state'], line=first['line'], reason=d.diagnostic(first)))
    focus = {'Terry98': 187, 'CloneZero2000': 9000, 'Rugal2002': 20000}.get(label)
    if focus:
        group, = [g for g in report['objectComponents']['components'] if focus in g['states']]
        creators = []
        for index in group['unloweredCreationSites']:
            c = group['creators'][index]
            owner, line = c['ownerState'], c['site']['line']
            # Creator diagnostics carry a physical source site, not an owner-state field.
            gap, = [g for g in gaps if g['field'] in ('ownpal', 'id')
                    and all(g[k] == c['site'][k] for k in ('file', 'line', 'sourceSha256'))]
            reason = ('dynamic-id' if gap['field'] == 'id' and gap['reason'] == 'dynamic source ID is unresolved'
                      else d.diagnostic(gap))
            creators.append(dict(owner=owner, target=c['entryState'], line=line, reason=reason))
        result.update(component=group['states'], unloweredCreators=creators,
                      incompletePrograms=group['incompletePrograms'],
                      incompleteSpriteReferences=group['incompleteSpriteReferences'])
    if label == 'CloneZero2000':
        transfers = [t for t in report['targetStateTransfers'] if t['issuerState'] == 1000]
        require([t['dispatch']['state'] for t in transfers] == [1005, 1006, 1007]
                and all(t['status'] == 'unresolved' and t['issues'] and not t['pairLinked']
                        for t in transfers), 'revisit CloneZero transfer boundary')
        result['targetStateFrom1000'] = [dict(target=t['dispatch']['state'], line=t['line'],
                                              status=t['status'], pairLinked=t['pairLinked'],
                                              receiverRequirements=t['receiverRequirements'],
                                              issues=len(t['issues'])) for t in transfers]
        result['routeGaps'] = [dict(state=g['state'], line=g['line'], reason=d.diagnostic(g)) for g in gaps
                               if (g.get('state') in (1005, 1006, 1007) and g['field'] == 'anim')
                               or (g.get('state') == 9001 and g['field'] == 'entry')]
    return result


def replay(paths):
    for name in ('batch_blocker_matrix.py', 'global_literal_audit.py'):
        frozen('tools/R19E/' + name)
    matrix = frozen('docs/r19-batch-blocker-matrix/matrix.csv')
    sites = frozen('docs/r19-global-literal-changestate/sites.csv')
    baseline = {(r['caseId'], r['mode']): r for r in csv.DictReader(matrix.decode('ascii').splitlines())}
    refs = d.references()
    archives = {d.batch.digest(p): p for p in paths}
    require(set(archives) == {p['archiveSha256'] for p in refs['standard'].values()}, 'ZIP set')
    rows, packages, literals = {mode: [] for mode in d.MODES}, {}, []
    for label in d.PROFILES:
        reserve()
        pin = refs['standard'][label]
        path = archives[pin['archiveSha256']]
        members = d.verify_zip(path, label, pin)
        sources, air, missing, provenance = d.batch.archive_inputs(path)
        ir = d.build_ir(sources, air)
        zeros = sum(s['number'] == 0 for s in ir['states'])
        package = packages[label] = dict(archiveSha256=pin['archiveSha256'], members=members,
                                         state0=zeros, gaps={})
        for mode in d.MODES:
            if mode == 'neutral' and zeros != 1:
                continue
            expected = refs[mode][label]
            domain = d.domain_for(mode)
            require(provenance['zipSha256'] == expected['archiveSha256'] == expected['expectedArchiveSha256']
                    and provenance['definitionSha256'] == expected['definitionSha256']
                    and d.config_sha(domain) == expected['sourceDomainSha256'], 'input drift')
            f, b, report = d.batch.compile_character(sources, air, d.policy_for(label, current=True),
                                                     label, label.lower(), source_domain=domain)
            d.batch.apply_archive_gaps(f, b, report, missing)
            measured = d.batch.measure(report)
            require(all(expected[k] == v for k, v in measured.items()), 'E20 measurement drift')
            row = d.project(mode, label, members, ir, missing, f, report, measured)
            rows[mode].append(row)
            package['gaps'][mode] = row['gaps']
            summary = products(report, f, b, measured, baseline[label, mode])
            edges = literal.register(ir, report)
            ids = {k: report['phaseCoverage'][k] for k in d.PHASES}
            if mode == 'standard':
                standard = (summary, edges, ids)
                literals.extend(dict(caseId=label, **s) for s in edges)
                package.update(summary, archiveMissing=row['archiveMissing'], standardBlockers=blockers(label, report))
            else:
                require((summary, edges, ids) == standard, 'different state IDs, products or sites by mode')
        print(label, package['gaps'], flush=True)
    flat = [r for group in rows.values() for r in group]
    actual = literal.as_csv(flat).encode('ascii')
    observed = literal.as_csv(literals).encode('ascii')
    require(actual == matrix and observed == sites, 'Q5 matrix or global site drift')
    receipt = dict(base=Q5, matrixSha256=d.sha(actual), sitesSha256=d.sha(observed),
                   rows=len(flat), globalSites=len(literals), packages=packages)
    return {'matrix.csv': actual, 'sites.csv': observed,
            'matrix.json': (json.dumps(receipt, indent=2) + '\n').encode('ascii')}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archives', type=Path, nargs=5, required=True)
    parser.add_argument('--output', type=Path, help='new directory for redacted results')
    args = parser.parse_args()
    try:
        reserve()
        results = replay(args.archives)
        reserve()
        require(RECEIPT.read_bytes().replace(b'\r\n', b'\n') == results['matrix.json'], 'Q6 receipt drift')
        if args.output:
            args.output.mkdir()
            for name, data in results.items():
                (args.output / name).write_bytes(data)
    except Exception as exc:
        # Converter exceptions can contain private archive text.
        parser.exit(1, f'No Q6 matrix receipt ({type(exc).__name__}).\n')
    print('Verified Q5 matrix, global sites and Q6 installation boundary.')


if __name__ == '__main__':
    main()
