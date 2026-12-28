"""Check the exact Q65 wire products across fresh Python hash seeds.

The default gate requires all three real inputs. The named-owner mode is
explicitly a partial check. Never learn or replace a digest from a live run.
"""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory

from owned_root import PACKS, ROOT, archive_inputs, compile_owned, require

from owned_motion import CANONICAL, Q65, q65_bytes


def legacy_bytes(name, raw):
    original = json.loads(raw)
    if Q65[name] != CANONICAL[name]:
        state, = [s for s in original['states'] if s['state'] == 0]
        edits = 0
        for c in state['controllers']:
            if c['kind'] == 'velset' and list(c['effect']) == ['x', 'y']:
                c['effect'] = dict(reversed(c['effect'].items()))
                edits += 1
        require(edits and original == json.loads(raw), 'unexpected v1 upgrade')
    return q65_bytes(name, original, legacy=True)


def check_pin(name, raw):
    """Catch accidental weakening of the v1 wire check to JSON equality."""
    product = json.loads(raw)
    require(raw == q65_bytes(name, product), 'v1 byte round trip')
    legacy_bytes(name, raw)
    for row in product['states']:
        for controller in row['controllers']:
            effect = controller['effect']
            require(list(effect) == sorted(effect), 'noncanonical effect field order')
    # Change ordering only, including for owners with no multi-key effects.
    changed = dict(reversed(product.items()))
    require(changed == product, 'expected semantically identical payload')
    try:
        q65_bytes(name, changed)
    except ValueError as exc:
        require('requires wire version review' in str(exc), 'unexpected drift rejection')
    else:
        raise ValueError('v1 accepted a byte-different product for ' + name)


def worker(archives, engine, out, names):
    for name in names:
        source, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == PACKS[name]]
        sources, air, missing, prov = archive_inputs(source)
        require(not missing, 'missing DEF input')
        raw = q65_bytes(name, compile_owned(sources, air, prov, engine))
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
            for name, raw in products.items():
                check_pin(name, raw)
            require(not baseline or products == baseline, 'seed-dependent motion product bytes')
            baseline = products
    out.mkdir(parents=True)
    (out / 'legacy').mkdir()
    for name, raw in baseline.items():
        (out / (name + '.json')).write_bytes(raw)
        (out / 'legacy' / (name + '.json')).write_bytes(legacy_bytes(name, raw))
    print('Q65 full' if set(names) == set(PACKS) else 'PARTIAL ONLY', names, 'matched across seeds', seeds,
          'wire drift rejects', len(names) * len(seeds))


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
