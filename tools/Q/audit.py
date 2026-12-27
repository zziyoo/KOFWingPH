"""Print a reproducible ancestry and patch audit. Requires the five original Git tips."""
from itertools import combinations
import json
import subprocess


def git(*args, data=None):
    return subprocess.check_output(['git', *args], input=data).decode('utf8').strip()


def patch(commit):
    data = subprocess.check_output(['git', 'show', '--no-ext-diff', commit])
    return git('patch-id', '--stable', data=data).split()[0]


def audit():
    revisions = dict(main='eefc11b4f28fbb568abe7f22532ec3ec2baa989e',
                     C='5bc102c386b900cfa2777f630bafb5b89cc414d2',
                     D10='5d3a30836529da271ac2731bc7729cf41654d6f0',
                     F7='ae5f12f0718ee05d8f3e398becb83dd914bf4e8f',
                     G2='6f874f15f597fa29faf2531cf6574aa18a3082ec')
    pairs = []
    for left, right in combinations(revisions, 2):
        a, b = revisions[left], revisions[right]
        bases = git('merge-base', '--all', a, b).splitlines()
        if len(bases) != 1:
            raise ValueError('Review multiple merge bases before deriving a delta')
        span = a + '...' + b
        counts = git('rev-list', '--left-right', '--count', '--cherry-mark', span)
        l, r, eq = map(int, counts.split())
        same_paths = set(git('diff', '--name-only', bases[0], a).splitlines()).intersection(
            git('diff', '--name-only', bases[0], b).splitlines())
        pairs.append(dict(left=left, right=right, base=bases[0], leftOnly=l, rightOnly=r,
                          equivalent=eq, overlap=sorted(same_paths)))
    duplicates = []
    for source, main in [('26c50dfb', '11dbb904'), ('583d2b24', 'd346685f')]:
        digest = patch(source)
        if patch(main) != digest:
            raise ValueError('Recheck K2 equivalence')
        duplicates.append(dict(source=git('rev-parse', source), main=git('rev-parse', main), patchId=digest))
    return dict(revisions=revisions, allBase=git('merge-base', '--octopus', *revisions.values()),
                branchBase=git('merge-base', '--octopus', *list(revisions.values())[1:]),
                pairs=pairs, duplicateK2=duplicates)


if __name__ == '__main__':
    print(json.dumps(audit(), indent=2))
