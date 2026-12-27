"""Check exact inputs and immutable boundaries, including the separate F7 checkout."""
import argparse
import json
import subprocess
from pathlib import Path

import build_clone_zero as builder
from state9001 import convert

E3 = 'eda6ec2223374d5d9d3b69e457805a4c90d24ddf'
ROUTE = '631b44500281e88c70efa0ab0d52c1f3a1b5e78f'
BASE = '5254f61ce0a3a550a7dc87a6020ecd69c668a1a2'
F7 = 'ae5f12f0718ee05d8f3e398becb83dd914bf4e8f'
ROOT = builder.ROOT
FROZEN = {
    'core/BattleCore/Simulation/RootThrowContract.cs': '9001966dae649f73e9a73758ecb9d979e4a40887',
    'core/BattleCore/Simulation/RootBindSchedule.cs': '8cfebe3f6377fd6f383e9b7fed8535ddc46c6dcb',
    'docs/r19-root-throw-recovery-bind-schedule/windows.json': '4c076bf41f4de2ae421667aef176630c022ca103',
}


def git(folder, *args):
    return subprocess.check_output(['git', '-C', str(folder), *args]).decode('utf8').strip()


def check(f7):
    if git(ROOT, 'merge-base', '--all', E3, ROUTE) != BASE:
        raise ValueError('unexpected fork')
    if git(ROOT, 'diff', '--name-only', E3, '--', 'core', 'scripts', 'data', 'scenes'):
        raise ValueError('shared runtime or package changed')
    # Compare content, including files projected into the uncommitted candidate.
    for path in git(ROOT, 'diff', '--name-only', BASE, ROUTE).splitlines():
        if Path(path).suffix in {'.cs', '.csproj'} and '/State1000Route/' in path:
            continue
        if git(ROOT, 'hash-object', '--', path) != git(ROOT, 'rev-parse', ROUTE + ':' + path):
            raise ValueError(path)
    for path, blob in FROZEN.items():
        if git(f7, 'rev-parse', F7 + ':' + path) != blob:
            raise ValueError(path)
    receipt = json.loads(git(f7, 'show', F7 + ':docs/r19-root-throw-recovery-bind-schedule/windows.json'))
    if not receipt['native']['complete'] or receipt['native']['totals']['pairs'] != 136:
        raise ValueError('F7 acceptance')
    st, actions = convert.read_package()
    cfg = json.loads((ROOT/'tools/CloneZero/State1000Route/settlement.json').read_text(encoding='utf8'))
    action = actions[int(st[1000]['header']['anim'])]
    if [f['time'] for f in action['frames']] != cfg['action']['durations']:
        raise ValueError('parent AIR duration')
    for segment in cfg['segments']:
        tick = builder.elem_starts(action)[segment['element']-1] + segment['offset']
        if builder.frame_boxes(action)[tick][0] != [(24, 78, 29, 108)]:
            raise ValueError('unproven melee geometry')
    if any(boxes for _, boxes in builder.frame_boxes(actions[1005])):
        raise ValueError('borrowed hit action gained Clsn2')
    convert.build_probe(True)
    print('Verified fork, route input, frozen F7 blobs, package boundaries and AIR geometry')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--f7', type=Path, required=True)
    check(parser.parse_args().f7)
