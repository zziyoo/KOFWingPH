"""Run a private, fixed-seed first-to-two match with the pinned Ikemen package."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import os
import runpy
import subprocess

HERE = Path(__file__).resolve().parent
# Reuse only the pinned input selection. Do not run the Q74 test suite.
SOURCES = runpy.run_path(str(HERE.parents[1] / 'Q74' / 'native' / 'check.py'))
EXPECTED = '0a87352327bae919711438e25e8da2d5cede2197cca4f34a95f6fdf6b57eb22a'
JUMP_EXPECTED = '30f927f26ca11b57bd3d9c93daa562e3237149622c3e4a7149447d401b328474'
EXCHANGE_EXPECTED = '5da1ee381c84031ea0e249304f5e1f90d8fdeb58349ba17216f6b530b8cbb903'
AIR_EXPECTED = 'f446d9bc7ce1ac4fd012c2631f846d7af4e2931cf80df744b139559d0d1bef27'
TRANSITIONS = [
    b'next r=2 intro=5 state=5900/5900 life=1500/1200 power=1364/440 seed=1545585992 end=false',
    b'next r=2 intro=-256 state=182/5150 life=1500/0 power=2728/880 seed=2033084186 end=true',
]
JUMP_TRANSITIONS = [
    b'next r=2 intro=5 state=5900/5900 life=1500/1200 power=1364/440 seed=2073910912 end=false',
    b'next r=2 intro=-256 state=181/5150 life=1500/0 power=2728/880 seed=1812650839 end=true',
]
EXCHANGE_TRANSITIONS = [
    b'next r=2 intro=5 state=5900/5900 life=1500/1200 power=1453/491 seed=727423627 end=false',
    b'next r=2 intro=-256 state=181/5150 life=1470/0 power=2906/982 seed=1506958492 end=true',
]
AIR_TRANSITIONS = [
    b'next r=2 intro=5 state=5900/5900 life=1500/1200 power=1364/440 seed=1801191786 end=false',
    b'next r=2 intro=-256 state=181/5150 life=1500/0 power=2728/880 seed=56133237 end=true',
]


def observations(log, jump=False, exchange=False, air=False):
    lines = log.read_bytes().splitlines()
    if air:
        transitions, split, total = AIR_TRANSITIONS, 1508, 2816
    elif exchange:
        transitions, split, total = EXCHANGE_TRANSITIONS, 1639, 3078
    elif jump:
        transitions, split, total = JUMP_TRANSITIONS, 1499, 2798
    else:
        transitions, split, total = TRANSITIONS, 1418, 2636
    if [line for line in lines if line.startswith(b'next ')] != transitions:
        raise ValueError(f'Unexpected native round transition in {log.name}')
    rows = [line for line in lines if line.startswith(b'Q80 ')]
    if len(rows) != total:
        raise ValueError(f'Unexpected native frame count in {log.name}')
    for tick, row in enumerate(rows):
        r, local = (1, tick) if tick < split else (2, tick - split)
        if not row.startswith(f'Q80 {tick} r={r} t={local} '.encode()):
            raise ValueError(f'Unexpected clock in {log.name} at frame {tick}')
    return b''.join(line + b'\n' for line in rows)


def run_match(out, profile, jump=False, exchange=False, air=False):
    digest = sha256()
    ticks = 0
    for seat in (0, 1):
        log = out / f'{profile}-{seat}.log'
        env = dict(os.environ, SWAP=str(1 - seat), NOEXTRA=str(int(profile == 'noextra')),
                   Q80JUMP=str(int(jump)), Q80EXCHANGE=str(int(exchange)), Q80AIR=str(int(air)))
        with log.open('xb') as stream:
            subprocess.run([str(out / 'Q80Native.test'), '-test.run', '^TestQ80$', '-test.v'],
                           cwd=out, env=env, check=True, stdout=stream, stderr=subprocess.STDOUT)
        rows = observations(log, jump, exchange, air)
        digest.update(rows)
        ticks += rows.count(b'\n')
    print(profile, f'2 matches, {ticks} logical ticks', digest.hexdigest(), flush=True)
    if air:
        expected = AIR_EXPECTED
    elif exchange:
        expected = EXCHANGE_EXPECTED
    elif jump:
        expected = JUMP_EXPECTED
    else:
        expected = EXPECTED
    if digest.hexdigest() != expected:
        raise ValueError(f'Unexpected native observations in {profile}')


def main():
    parser = ArgumentParser(description=__doc__)
    for key in ('engine', 'archives', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    opening = parser.add_mutually_exclusive_group()
    opening.add_argument('--jump', action='store_true',
                         help='Insert one Up tick and 80 neutral ticks before the first punch in each round')
    opening.add_argument('--exchange', action='store_true',
                         help='Open each round with a full jump, a hit on Zero and a block by each player')
    opening.add_argument('--air', action='store_true',
                         help='Start 90 apart and whiff an airborne punch before closing to 70 each round')
    args = parser.parse_args()
    out = args.out.resolve()
    if any(out.is_relative_to(root) for root in (HERE.parents[2], args.engine.resolve(), args.archives.resolve())):
        raise ValueError('A fresh private output directory outside all inputs is required')
    out.mkdir(mode=0o700)
    SOURCES['copy_engine'](args.engine.resolve(), out)
    (out / 'src' / 'q80_test.go').write_bytes((HERE / 'q80_test.go').read_bytes())
    subprocess.run(['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-o', 'Q80Native.test', './src'],
                   cwd=out, check=True)
    SOURCES['copy_owners'](args.archives.resolve(), out)
    for profile in ('full', 'noextra'):
        run_match(out, profile, args.jump, args.exchange, args.air)


if __name__ == '__main__':
    main()
