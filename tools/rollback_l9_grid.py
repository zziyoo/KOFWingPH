"""Run the paired L7 / candidate Linux loopback regression serially, alternating order."""
import argparse
import json
from pathlib import Path
import subprocess
import sys

from rollback_l3_summary import require
from rollback_l8_pair import assemblies
from rollback_l9_summary import GRID, audit, summarize


def run(a):
    a.out.mkdir(parents=True, exist_ok=a.resume)
    projects = {2: a.baseline, 3: a.candidate}
    builds = {version: assemblies(path) for version, path in projects.items()}
    require(builds[2] != builds[3], 'Select distinct builds')
    driver = Path(__file__).with_name('rollback_l8_pair.py')
    runs = []
    for i, (delay, profile, matches) in enumerate(GRID):
        for version in ((3, 2) if i % 2 else (2, 3)):
            name = f'v{version}-d{delay}-{profile}-m{matches}'
            folder = a.out/name
            print(name, flush=True)
            if not (a.resume and folder.exists()):
                cmd = [sys.executable, '-B', driver, a.godot, projects[version], folder, '--delay', str(delay),
                       '--matches', str(matches), '--profile', profile, '--sample-ms', str(a.sample_ms)]
                if a.virtual_display:
                    cmd.append('--virtual-display')
                subprocess.run(cmd, check=True)
            _, info = audit(folder)
            load = info['load']
            require(info['wireVersion'] == version and load['assemblies'] == builds[version] and
                    (load.get('observer') or {}).get('intervalMs', 0) == a.sample_ms and
                    load['display'] == ('x11' if a.virtual_display else 'headless') and
                    (info['delay'], load['profile'], info['matches']) == (delay, profile, matches),
                    f'{name}: different build or configuration')
            runs.append(folder)
            print(json.dumps({s: {'first': x['firstStep']['updateMs'], 'jit': x['firstStep']['jitMs'],
                                  'update': x['updatesMs'], 'guards': len(x['hashGuards'])}
                              for s, x in info['seats'].items()}), flush=True)
    summarize(a.out/'summary', runs, grid=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('godot', type=Path)
    parser.add_argument('baseline', type=Path)
    parser.add_argument('candidate', type=Path)
    parser.add_argument('out', type=Path)
    parser.add_argument('--virtual-display', action='store_true')
    parser.add_argument('--sample-ms', type=int, default=0, choices=range(21), metavar='0..20')
    parser.add_argument('--resume', action='store_true', help='Re-audit existing folders, refuse invalid or changed data')
    run(parser.parse_args())
