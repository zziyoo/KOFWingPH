"""Check E5's parent and immutable Q2/F8 receipts using only local Git objects."""
import argparse
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
E4 = 'fcd3c28f5d8f5d2018f42b3ab91da32ece9c28b4'
Q2 = 'e45d74d6ea9ecec22373f71546d50af9dbc39eda'
Q2_CODE = '2933ab84541df9d9cf28b76e64b5562323ae223e'
Q2_CORE = '58789f03271cfdb5f113f3ad560bbc74d3df92ea'
F8 = '2c73f41c8a70a90a782658a65069aad4775c351e'


def git(repo, *args):
    return subprocess.check_output([
        'git', '--no-replace-objects', '--no-lazy-fetch', '--no-optional-locks',
        '-C', str(repo), *args
    ]).decode('utf8').strip()


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def receipt(repo, commit, path, blob):
    ref = f'{commit}:{path}'
    require(git(repo, 'rev-parse', '--verify', ref) == blob, ref)
    return json.loads(git(repo, 'cat-file', 'blob', blob))


def check_q2(repo):
    require(git(repo, 'rev-parse', Q2 + '^') == Q2_CODE, 'Q2 receipt parent')
    for commit in (Q2_CODE, Q2):
        require(git(repo, 'rev-parse', commit + ':core/BattleCore') == Q2_CORE, 'Q2 Core tree')
    exact = receipt(repo, Q2, 'docs/integration-q2/exact.json', '7583bc8df3329078cd01798125abbf2fe8ccc3be')
    reg = receipt(repo, Q2, 'docs/integration-q2/regression.json', 'bf1dd90957d59294a98b303b2ccc0c8790d4700d')
    require(reg['candidate'] == exact['head'] == Q2_CODE and exact['success'] and exact['logsEqualControl'],
            'Q2 replay result')
    history = receipt(repo, exact['control'], 'docs/feature-o-stage-lighting/results/replay.json',
                      'bc684ca2c4adf6307d7602506bcdc61b2ce3f7a3')['defaultMultiplierComparison']
    n2 = history['N2']
    require(exact['fixtures'] == n2['offlineTestFixturesSHA256'], 'N2 offline fixtures')
    files = exact['files']
    groups = (history['N'], n2, n2['checkpoints'], n2['poses'], history['roster'])
    expected = {name: group for group in groups for name in group['matchedFiles']}
    require(len(files) == 7 and files.keys() == expected.keys(), 'O2 replay file set')
    for name, entry in files.items():
        old = expected[name]
        # CompareOffline uses each N2 mode's own reference. O2 publishes a
        # common byte count and digest for both in the N2 matchedFiles group.
        reference = name if old is n2 else old['historicalFile']
        require(entry['byteEqualHistorical'] and entry['byteEqualControl'] and entry['historical'] == reference and
                (entry['bytes'], entry['sha256']) == (old['bytes'], old['sha256']), name)
    core, wire, dispatch = reg['core'], reg['wire'], reg['dispatch']
    require(core['prior'] == {'Passed': 6747} and core['actual'] == {'Passed': 6752} and
            core['priorMissingNameOrOutcome'] == 0, 'Q2 Core suite')
    require((wire['D10'], wire['F7'], wire['hashesEqual'], wire['pairedRestoresStepsAndRecaptures'])
            == (32, 20, 156, 240), 'Q2 restore receipts')
    require((dispatch['E20Frames'], dispatch['A2Frames']) == (64, 111), 'Q2 dispatch receipts')


def check_f8(repo):
    require(git(repo, 'rev-parse', F8 + ':core/BattleCore') == 'bc240a22a26cf0ced99229c556e2c59524564f6b',
            'F8 Core tree')
    gates = receipt(repo, F8, 'docs/r19-root-throw-real/gates8.json', '8ec47dc5fcf63cc5e699e89ab78f5a2361cb66c7')
    require(gates['base'] == 'ae5f12f0718ee05d8f3e398becb83dd914bf4e8f', 'F8 baseline')
    require(gates['core']['passed'] == 6277 and gates['core']['failed'] == 0 and
            gates['history']['f7Walk']['checkpointMismatches'] == 0, 'F8 regression receipt')


def check_entry():
    require(git(ROOT, 'merge-base', '--all', E4, 'HEAD') == E4, 'E4 ancestry')
    paths = ('--', 'data', 'scripts', 'scenes')
    # Cover committed, staged and unstaged changes separately, plus new package files.
    for options in [('HEAD',), ('--cached',), ()]:
        require(not git(ROOT, 'diff', '--no-ext-diff', '--name-only', E4, *options, *paths),
                'production files differ from E4')
    require(not git(ROOT, 'ls-files', '--others', '--exclude-standard', *paths), 'untracked production files')
    roster = json.loads((ROOT/'data/roster.json').read_text(encoding='utf8'))
    zero, = (c for c in roster['characters'] if c['fighterId'] == 'CloneZero2000')
    require(zero['hidden'] is True, 'Clone Zero must remain hidden')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--q2', type=Path, required=True)
    parser.add_argument('--f8', type=Path, required=True)
    args = parser.parse_args()
    check_q2(args.q2)
    check_f8(args.f8)
    check_entry()
    print('Verified frozen Q2 and F8 receipts, E4 ancestry and unchanged hidden roster/package.')
