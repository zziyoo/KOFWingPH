"""Check the Q7 private run and recompute every Q6 compatibility gate."""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
import re
import sys

from importer_suite import verify as suite
from matrix import BASE, ROOT, d, frozen
from verify import fingerprint, guard, launches, read, require, write
from observe import CASES as BIRTH
from common_probe import CASES as COMMON
from remaining_probe import CASES as REMAINING

sys.path.insert(0, str(ROOT / 'tools/Q6'))
import compat as q6
from compat import outcomes, sha

DOC = ROOT / 'docs/integration-q7'
PRIOR = json.loads(frozen('docs/integration-q6/results.json'))


def scope(revision):
    git = q6.q5.git
    require(git('merge-base', BASE, 'HEAD') == BASE and not git('rev-list', '--merges', BASE+'..HEAD')
            and git('merge-base', BASE, revision) == BASE and git('merge-base', revision, 'HEAD') == revision,
            'expected linear Q6 ancestry with a committed replay revision')
    core = {'core/BattleCore/Combat/Source' + name + '.cs' for name in
            ('ObjectCombat', 'ObjectPlan', 'ControllerProgram', 'CommonStateProgram', 'BirthClock')}
    core.add('core/BattleCore/Data/SourceObjectPlanLoader.cs')
    importer = {'tools/MugenImporter/mugen_importer/' + name + '.py' for name in
                ('act_selection', 'combat', 'common_states', 'component_assets',
                 'palette_birth', 'source_objects', 'whole_registry')}
    allowed = core | importer | {'scripts/MugenSpriteVisual.cs', 'scripts/SourceObjectVisualLayer.cs',
        'tools/R19E/batch_blocker_matrix.py', 'tools/Q6/Matrix/replay.py'}
    delta = set(git('diff', '--name-only', BASE, 'HEAD').splitlines())
    require(allowed <= delta and all(
            p in allowed or p.startswith('tools/Q7/') and Path(p).suffix in
            ('.cs', '.ps1', '.py', '.tscn', '.targets', '.in') or p.startswith('docs/integration-q7/')
            and Path(p).suffix in ('.json', '.csv', '.md') for p in delta), 'unreviewed files')
    paths = ('core', 'tests', 'scripts', 'data', 'scenes', 'NewKOF.csproj', 'tools/MugenImporter',
             'tools/Q6', 'tools/R19E', 'tools/O2Replay', 'tools/CloneZero')
    require(not git('status', '--porcelain', '--', *paths) and not git('diff', '--name-only', revision, 'HEAD', '--',
            *paths) and not git('diff', '--name-only', BASE, 'HEAD', '--', 'data', 'tests', 'scenes',
            'NewKOF.csproj', 'tools/CloneZero', 'tools/O2Replay'), 'dirty or changed replay inputs')
    d.verify_compilers()
    return dict(base=BASE, replayRevision=revision, coreTree=git('rev-parse', 'HEAD:core/BattleCore'),
                importerTree=git('rev-parse', 'HEAD:tools/MugenImporter/mugen_importer'),
                testsTree=git('rev-parse', 'HEAD:tests/BattleCore.Tests'), unchangedRoster=True)


def history(work):
    # The Q6 scope gate applies to a Q5 -> Q6 port. Q7 has its own, narrower
    # file allowlist above. Consume the same Q6 readers, checksums and TRXs.
    logs = work / 'logs'
    core = q6.inventory(work / 'parts')
    require(core['passed'] == 7107 and all(core[k] == v for k, v in PRIOR['core'].items() if k != 'runs'),
            'Q6 test names or outcomes changed')
    o2 = q6.replay(work / 'o2')
    require(o2 == {**PRIOR['o2'], 'revision': o2['revision']}, 'Q6 O2 bytes changed')
    checked = q6.probes(work, logs)
    require(checked['optIn'] == PRIOR['d13'] and read(logs / 'source.json') ==
            read(ROOT / 'docs/r19-root-command-first-hit/source.json'), 'D13 source or opt-in')
    names = Counter(f'NewKOF.BattleCore.Tests.R19CommandBranchTests.FirstOutcome(seat: {seat}, name: "{case}")'
                    for seat in (0, 1) for case in ('near', 'nearGuard', 'control', 'pause', 'super', 'miss',
                                                     'nearWall', 'nearGuardWall'))
    for lane in checked['optIn']:
        rows = outcomes(work / 'pair-checked' / lane / 'pair.trx')
        require(Counter(n for n, _ in rows.elements()) == names, 'D13 cases ' + lane)
    grid = q6.matrix(logs / 'matrix.csv')
    with (logs / 'matrix.csv').open(encoding='ascii', newline='') as stream:
        grid['cases'] = [[r['mode'], r['caseId'], int(r['gaps'])] for r in csv.DictReader(stream)]
    gates = dict(matrix=grid, f9=q6.throws(logs), trajectory=q6.trajectory(logs / 'trajectory.json'),
                 rendering=q6.rendering(work), rollback=q6.rollback(logs / 'rollback.log'),
                 checkpoint=q6.checkpoint(work / 'checked', logs), d13=checked['optIn'])
    require(all(PRIOR[k] == v for k, v in gates.items()), 'Q6 compatibility evidence changed')
    evidence = q6.evidence(work)
    for key in ('nativeSHA256', 'generatedSHA256', 'productReceiptSHA256', 'controls', 'readerCopies'):
        require(evidence[key] == PRIOR['evidence'][key], 'Q6 E5, controls or product gate changed')
    core.pop('addedNames')
    return dict(**gates, core=core, o2=o2, evidence=evidence, scope=scope(o2['revision']),
                logSHA256=checked['logSHA256'])


def receipts(work):
    grid, logs = work / 'grid', work / 'logs'
    matrix = read(grid / 'matrix.json')
    require(matrix['base'] == BASE and matrix['rows'] == 14 and matrix['globalSites'] == 13 and
            matrix['matrixSha256'] == sha(grid / 'matrix.csv') and matrix['sitesSha256'] == sha(grid / 'sites.csv')
            and matrix['baselineSha256'] == sha(work / 'q6/packages/matrix.csv'), 'wrong Q7 matrix')
    for kind, cases in [('birth', BIRTH), ('common', COMMON), ('remaining', REMAINING)]:
        folder = work / (kind + '-native')
        launches(folder, read(folder / 'sources.json'), read(folder / 'build/probe/fingerprint.json'),
                 cases, right=-20 if kind == 'remaining' else 50)
    proof = work / 'proof'
    observed = read(proof / 'native.json')
    body = read(proof / 'core.json')
    drawn = read(proof / 'render.json')
    require(len(observed['cases']) == 13 and observed['nativeRestores'] == 27 and
            observed['draws'] == body['compared'] == drawn['frames'] == 4072 and body['replayed'] == 18322 and
            body['restores'] == 55 and body['mismatchesRejected'] == 44 and
            drawn['passes'] == drawn['mismatches'] == len(body['streams']) == 11 and
            drawn['gpuReads'] == 110 and drawn['combinations'] == 72, 'birth checks incomplete')
    for row in body['streams']:
        m, = [r for r in observed['cases'] if r['case'] == row['name']]
        require((m['slot'], m['seat']-1, m['landing'], m['draws']) ==
                (row['slot'], row['seat'], row['landing'], row['ticks']), 'birth case mismatch')
    for key in ('screens', 'screens-reset'):
        text = (logs / (key + '.log')).read_text(encoding='utf-8-sig')
        require('ERROR:' not in text and 'Exception:' not in text and
                ('Compatibility' in text if key == 'screens' else '0 Error(s)' in text), 'visual probe ' + key)
    atlas = {}
    for slot, hashes in observed['paletteSlots'].items():
        folder = proof / slot
        image = read(folder / 'atlas.json')
        sites = read(folder / 'import-report.json')['objectBirthProducts']
        require(image['checked'] == 11 and image['sprites'] == 2276 and image['unresolvedDiagnostics'] == 127 and
                image['imageDigest'] == fingerprint(read(folder / 'visual-check.json')) and
                int(slot) == image['slot'] and hashes['program'] == fingerprint(read(folder / 'unlinked.json')) and
                all(p['birthDependencyClosed'] and not p['finalLinked'] and
                    p['palette']['actSha256'] == hashes['act'] and p['palette']['slot'] == int(slot) for p in sites),
                'atlas or program receipt ' + slot)
        if slot == '4':
            linked = matrix['packages']['Terry98']['products']['sites']
            require([s['compiledSiteSha256'] for s in linked] == list(map(fingerprint, sites)),
                    'different sites used for the default and matrix')
        atlas[slot] = image
    require(len(atlas) == 4 and atlas['1']['imageDigest'] == atlas['4']['imageDigest'] and
            len({record['imageDigest'] for record in atlas.values()}) == 3, 'slot color coverage')
    native_common = read(work / 'common-observed/native-common.json')
    actors = read(work / 'common-products/common.json')
    runs = read(work / 'common-products/common-core.json')
    require(native_common['engine'] == observed['engine'] and len(native_common['cases']) == len(runs['cases']) == 16
            and (runs['calls'], runs['committed'], runs['landing'], runs['continued'], runs['entries'],
                 runs['roundControl'], runs['turns']) == (3480, 3474, 6, 3444, 24, 10, 2), 'common clocks')
    require({r['case']: r['executions'] for r in native_common['cases']} ==
            {r['name']: r['calls'] for r in runs['cases']}, 'common execution count drift')
    for label, product in actors.items():
        require(product['program'] == matrix['packages'][label]['products']['programSha256'], 'different ZSS bodies')
    remaining = read(work / 'remaining.json')
    require(remaining['engine'] == observed['engine'] and len(remaining['cases']) == len(REMAINING)
            and not remaining['linked'], 'refused boundaries changed')
    return dict(matrixSHA256=sha(grid / 'matrix.json'), standardTotals=matrix['standardTotals'],
                nativeSHA256=sha(proof / 'native.json'), nativeCommonSHA256=sha(work / 'common-observed/native-common.json'),
                remainingSHA256=sha(work / 'remaining.json'), birth=body, atlas=atlas, render=drawn,
                commonProducts=actors, commonExecution=runs)

def tests(work):
    logs = work / 'logs'
    trx = outcomes(logs / 'q7.trx')
    names = Counter(n.split('(')[0].split('.')[-2] for n, _ in trx.elements())
    require(trx.total() == len(trx) == 7 and names == {'Q7CommonTests': 3, 'Q7BirthTests': 4} and
            all(status == 'Passed' for _, status in trx), 'opt-in Core tests')
    focused = (logs / 'focused.log').read_text(encoding='utf-8-sig')
    require('Ran 17 tests' in focused and '\nOK\n' in focused and focused.count(' ... ok') == 17, 'specialized tests')
    gates = ['verify-birth', 'verify-common', 'compile-common', 'verify-remaining', 'bodies', 'focused', 'grid',
             'screens', 'screens-reset', 'screens-build', 'suite-inputs', 'suite']
    gates += ['suite-' + str(i) for i in range(9)] + ['atlas-' + slot for slot in ('4', '1', '2', '12')]
    for prefix, cases in [('birth', BIRTH), ('common', COMMON), ('remaining', REMAINING)]:
        gates.extend(prefix + '-native-' + case for case in ['build', *cases])
    minimum = []
    for gate in gates:
        text = (logs / (gate + '.log')).read_text(encoding='utf-8-sig')
        values = re.findall(r'minimum free (\d+)', text)
        require(values and 'Traceback (most recent call last)' not in text, 'missing gate ' + gate)
        minimum.append(int(values[-1]))
    require(min(minimum) >= 3 * 1024**3, 'D: reserve')
    return dict(core=trx.total(), coreInventory=q6.digest(trx), python=17, importer=suite(work / 'suite'),
                minimumFreeBytes=min(minimum), monitoredGates=len(gates))


def main(work, out):
    guard(work)
    guard(out)
    compatibility = history(work / 'q6')
    result = dict(base=BASE, compatibility=compatibility, tests=tests(work), products=receipts(work))
    for name, path in [('matrix.csv', 'grid/matrix.csv'), ('matrix.json', 'grid/matrix.json'),
                       ('sites.csv', 'grid/sites.csv'), ('native.json', 'proof/native.json'),
                       ('native-common.json', 'common-observed/native-common.json'), ('remaining.json', 'remaining.json')]:
        published = DOC / name
        if published.exists():
            require(published.read_bytes().replace(b'\r\n', b'\n') == (work / path).read_bytes(),
                    'published receipt mismatch ' + name)
    if (DOC / 'results.json').exists():
        old = read(DOC / 'results.json')
        # TRXs, runtime logs, DLL identities and disk headroom are per-run evidence.
        require(result['products'] == old['products'] and all(result['tests'][k] == v for k, v in old['tests'].items()
                if k != 'minimumFreeBytes'), 'published Q7 product or test outcome drift')
    write(out, result)
    print('Q6 Core', compatibility['core']['passed'], 'O2', compatibility['o2']['total'],
          'Q7 Core', result['tests']['core'], 'importer', result['tests']['importer']['count'],
          'whole ZIPs linked', result['products']['standardTotals']['wholeLinked'])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', required=True, type=Path)
    parser.add_argument('--out', required=True, type=Path)
    arguments = parser.parse_args()
    main(arguments.work.resolve(), arguments.out.resolve())
