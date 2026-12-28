"""Check the exact Q65 wire products across fresh Python hash seeds.

The default gate requires all three real inputs. The named-owner mode is
explicitly a partial check. Never learn or replace a digest from a live run.
"""
import argparse
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

from owned_root import PACKS, ROOT, archive_inputs, compile_owned, encode, require

Q65 = {
    'Terry98': '8163d9a00cff010c3a34383b9a7f575b9e61783b5022f15fd67d84fbe0510509',
    'CloneZero2000': '923b50bad8ee0109aa17b8f3c6d9e54019a94a8f96319bbedd9713a2fb426ca4',
    'Rugal2002': '931eb626e759487fea3afb00f3d747e090c682181af054dbf91627379aad3e34',
}


def worker(archives, engine, out, names):
    for name in names:
        source, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == PACKS[name]]
        sources, air, missing, prov = archive_inputs(source)
        require(not missing, 'missing DEF input')
        raw = encode(compile_owned(sources, air, prov, engine))
        actual = sha256(raw).hexdigest()
        require(actual == Q65[name], f'{name} requires separate wire version review: {actual}, Q65 {Q65[name]}')
        (out / (name + '.json')).write_bytes(raw)


def check(archives, engine, out, names):
    require(not out.resolve().is_relative_to(ROOT) and not out.exists(), 'new private directory required')
    hashes = [sha256(p.read_bytes()).hexdigest() for p in archives.glob('*.zip')]
    unavailable = [n for n in names if hashes.count(PACKS[n]) != 1]
    require(not unavailable, 'require one exact original per owner: ' + ', '.join(unavailable))
    seeds = (0, 1, 123)
    baseline = {}
    with TemporaryDirectory() as tmp:
        for seed in seeds:
            target = Path(tmp) / str(seed)
            target.mkdir()
            cmd = [sys.executable, '-B', __file__, '--archives', str(archives), '--engine', str(engine),
                   '--out', str(target), '--worker']
            for name in names:
                cmd.extend(('--owner', name))
            subprocess.run(cmd, check=True, env=dict(os.environ, PYTHONHASHSEED=str(seed)))
            products = {name: (target / (name + '.json')).read_bytes() for name in names}
            require(not baseline or products == baseline, 'seed-dependent motion product bytes')
            baseline = products
    out.mkdir(parents=True)
    for name, raw in baseline.items():
        (out / (name + '.json')).write_bytes(raw)
    print('Q65 full' if set(names) == set(PACKS) else 'PARTIAL ONLY', names, 'matched across seeds', seeds)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    for option in ('archives', 'engine', 'out'):
        parser.add_argument('--' + option, type=Path, required=True)
    parser.add_argument('--owner', choices=sorted(Q65), action='append')
    parser.add_argument('--worker', action='store_true', help=argparse.SUPPRESS)
    args = parser.parse_args()
    selected = args.owner or list(Q65)
    require(len(set(selected)) == len(selected), 'repeated owner')
    require(not args.out.resolve().is_relative_to(ROOT), 'use a private directory outside this repository')
    (worker if args.worker else check)(args.archives, args.engine, args.out, selected)
