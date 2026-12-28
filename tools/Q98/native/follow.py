"""Test physical movement and a new attack after the Q98 throw recovers.

Use the Q98 private Linux environment with an independent new output directory:
python3 tools/Q98/native/follow.py --engine "$CLEAN_IKEMEN" --archives "$AUTHORIZED_ZIPS" --out "$FOLLOW"
python3 tools/Q98/native/follow.py --verify --out "$FOLLOW"

The four full/kriz-{seat}-{direct,cancel}-70-none.log traces use the same
Q98 observations. After t395 Krizalid walks forward in the new direction
for four ticks, rests for two and presses X once. Every trial ends at t460.
"""
from argparse import ArgumentParser
from hashlib import sha256
from unittest.mock import patch
from pathlib import Path
import os

import probe


def source(observe=True):
    code = probe.source(observe)
    if code.count('for tick<420 {') != 1 or code.count('step(left,right)') != 1:
        raise ValueError('Unexpected Q98 harness')
    return code.replace('for tick<420 {', 'for tick<461 {').replace('step(left,right)', '''
        if tick==396 && (a.ss.no!=0 || d.ss.no!=0 || !a.ctrl() || !d.ctrl()) {
            t.Fatal("both players must have recovered before the follow-up")
        }
        if tick>=396 && tick<400 {
            right=IB_PR
            if d.facing<0 { right=IB_PL }
        }
        if tick==402 {right=IB_X}
        step(left,right)
    ''')


def build(out, engine, archives):
    with patch.object(probe.check, 'probe_source', source):
        probe.check.build(out, engine, archives)


def run(out, mode, seat):
    return probe.check.launch(out, 'full', 'kriz', seat, mode, 70)


# The first 396 rows must still agree with the independent Q98 direct and
# cancellation probes. They are never read to construct the test inputs.
EXPECTED = 'd7cd2ee37c28b3b650acbbd8f75be84768afdd2693e4f2ab4bc376273ad40af6'
PREFIX = '12bf5e2fa75077998cddac2d6ed2983390ef1120f0a1bde3404ce53e21470811'


def observations(path, mode, seat):
    lines = path.read_bytes().splitlines()
    rows = [line for line in lines if line.startswith(b'Q80 ')]
    if len(rows) != 461 or lines[-1] != b'PASS':
        raise ValueError(f'{path.name} incomplete native run')
    draws = 0
    for tick, row in enumerate(rows):
        if not row.startswith(f'Q80 {tick} r=1 t={tick} '.encode()):
            raise ValueError(f'{path.name} unexpected clock at {tick}')
        data = dict(word.split('=', 1) for word in row.decode().split()[2:])
        expected = probe.inputs(mode, 'none', seat, tick)
        if 396 <= tick < 400:
            expected = '0/8' if seat == 0 else '0/4'
        if tick == 402:
            expected = '0/128'
        if data['input'] != expected:
            raise ValueError(f'{path.name} unexpected physical input at {tick}')
        draws += int(data['calls'])
        if int(data['seed']) != pow(16807, draws, 2147483647):
            raise ValueError(f'{path.name} RNG drift at {tick}')
        if tick < 395:
            continue
        a, d = data['A'].split('/'), data['D'].split('/')
        if a[0] != '0' or a[3] != 'true' or int(d[9]) != 1 - 2*seat:
            raise ValueError(f'{path.name} unexpected receiver or facing at {tick}')
        if tick in (395, 400, 401, 412, 460) and (d[0] != '0' or d[3] != 'true'):
            raise ValueError(f'{path.name} incomplete control recovery at {tick}')
        if 396 <= tick < 400 and (d[0] != '20' or d[2] != '20'):
            raise ValueError(f'{path.name} wrong post-throw direction at {tick}')
        if tick == 402 and d[:4] != ['200', '1', '200', 'false']:
            raise ValueError(f'{path.name} missing post-throw standing punch')
        life, zero, kriz = probe.CASES[f'{mode}-70-none']
        if data['life'] != f'{life}/1200' or data['pow'] != f'{zero}/{kriz}':
            raise ValueError(f'{path.name} unexpected post-throw contact at {tick}')
    print(path.name, len(rows), 'ticks', draws, 'draws', data['life'], data['pow'])
    return rows


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--verify', action='store_true')
    args = parser.parse_args()
    out = args.out.resolve()
    if out.is_relative_to(probe.HERE.parents[2]):
        parser.error('keep all private outputs outside the repository')
    if not args.verify:
        if not args.engine or not args.archives:
            parser.error('provide --engine and --archives to build')
        engine, archives = args.engine.resolve(), args.archives.resolve()
        if out.is_relative_to(engine) or out.is_relative_to(archives):
            parser.error('use a fresh output directory outside all inputs')
        os.environ['GOMAXPROCS'] = '1'
        os.environ['GOFLAGS'] = (os.environ.get('GOFLAGS', '') + ' -p=1').strip()
        build(out, engine, archives)
    digest, prefix = sha256(), sha256()
    for mode in ('direct', 'cancel'):
        for seat in (0, 1):
            path = out / 'full' / f'kriz-{seat}-{mode}-70-none.log'
            if not args.verify:
                run(out, mode, seat)
            rows = observations(path, mode, seat)
            digest.update(b''.join(line + b'\n' for line in rows))
            prefix.update(b''.join(line + b'\n' for line in rows[:396]))
    print('full', '4 trials, 1844 ticks', digest.hexdigest())
    if digest.hexdigest() != EXPECTED or prefix.hexdigest() != PREFIX:
        raise ValueError('Unexpected native observations or opening prefix')


if __name__ == '__main__':
    main()
