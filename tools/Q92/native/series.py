"""Run four alternating normals in one unbroken Q92 round per seat.

Use the private environment from README.md, with a separate new output path:
python3 tools/Q92/native/series.py --engine "$CLEAN_IKEMEN" --archives "$AUTHORIZED_ZIPS" --out "$SERIES"
python3 tools/Q92/native/series.py --verify --out "$SERIES"

A is always Zero, D always Krizalid. The selected attacker for hitdef,
activebox and guarddist alternates at ticks 209, 281, 353 and 425.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from unittest.mock import patch

import check

EXPECTED = '0cbb4af3372865c5a713e272f19266f1cb34fe543c270ab08994b141de312d0b'
EXPECTED_CONTACTS = [(212, 225), (285, 230)]
END = ('1465/1144', '83/44')

PROBE_SOURCE = check.probe_source
# Keep the same start, native tick function and observations. Select the
# attacker's collision fields per turn without changing A/D identities.
SERIES = '''
    if a.ss.no!=5900 || d.ss.no!=5900 || a.life!=1500 || d.life!=1200 {
        t.Fatal("invalid round start")
    }
    for sys.roundState()!=2 || !a.ctrl() || !d.ctrl() {step(0,0)}
    for i:=0;i<4;i++ {step(0,0)}
    for turn, button := range []InputBits{IB_A,IB_A,IB_X,IB_A} {
        if !a.ctrl() || !d.ctrl() || a.ss.no!=0 || d.ss.no!=0 {t.Fatal("control not recovered",turn)}
        peer = turn%2 == 1
        edge:=0
        if turn>=2 {edge=8}
        for i:=0;i<72;i++ {
            var keys InputBits
            if edge!=0 && i<=edge+32 {keys=IB_PD}
            if i==edge {keys|=button}
            if peer {step(0,keys)} else {step(keys,0)}
        }
    }
    if !a.ctrl() || !d.ctrl() || a.ss.no!=0 || d.ss.no!=0 || a.life>=1500 || d.life>=1200 {
        t.Fatal("missing reciprocal hits or recovery")
    }
}
'''


def series_source(observe=True):
    body = PROBE_SOURCE(observe)
    setup, tail = body.split('q92Action(t,a,d,step)')
    helper = tail[tail.index('// Q92 additions'):tail.index('func q92Action(')]
    setup = setup.replace('cues := ""', 'peer := false\n cues := ""')
    setup = setup.replace('if os.Getenv("Q92ACTOR")=="kriz"', 'if peer')
    return setup + SERIES + helper


def build(out, engine, archives, observe=True):
    with patch.object(check, 'probe_source', series_source):
        check.build(out, engine, archives, observe)


def run(out, profile, seat):
    path = check.launch(out, profile, 'zero', seat, 'series', 40)
    return path.rename(out / profile / f'series-{seat}.log')


def inputs(tick):
    if tick == 209:
        return '16/0'
    if tick == 281:
        return '0/16'
    if 353 <= tick <= 393:
        return '130/0' if tick == 361 else '2/0'
    if 425 <= tick <= 465:
        return '0/18' if tick == 433 else '0/2'
    return '0/0'


def observations(path, seat):
    lines = path.read_bytes().splitlines()
    rows = [line for line in lines if line.startswith(b'Q80 ')]
    if len(rows) != 497 or lines[-1] != b'PASS':
        raise ValueError(f'{path.name} incomplete native run')
    draws = 0
    contacts = []
    for tick, line in enumerate(rows):
        if not line.startswith(f'Q80 {tick} r=1 t={tick} '.encode()):
            raise ValueError(f'{path.name} inconsistent clock at {tick}')
        fields = dict(pair.split('=', 1) for pair in line.decode().split()[2:])
        if fields['input'] != inputs(tick):
            raise ValueError(f'{path.name} wrong input at {tick}')
        a, d = fields['A'].split('/'), fields['D'].split('/')
        if tick == 0 and (fields['pre'], fields['pred'], int(a[5]), int(d[5])) != (
                '5900', '5900', 40 * seat - 20, 20 - 40 * seat):
            raise ValueError(f'{path.name} incorrect start')
        if tick in (204, 208, 280, 352, 424, 496) and any(
                root[0] != '0' or root[3] != 'true' for root in (a, d)):
            raise ValueError(f'{path.name} incomplete recovery at {tick}')
        if tick in (209, 281, 361, 433):
            selected = {209: (a, '225'), 281: (d, '230'), 361: (a, '400'), 433: (d, '430')}
            root, expected = selected[tick]
            if root[:2] != [expected, '1']:
                raise ValueError(f'{path.name} unexpected move at {tick}')
        if a[:2] == ['5000', '0'] or d[:2] == ['5000', '0']:
            contacts.append((tick, int(d[0]) if a[0] == '5000' else int(a[0])))
        draws += int(fields['calls'])
        if int(fields['seed']) != pow(16807, draws, 2147483647):
            raise ValueError(f'{path.name} invalid RNG at {tick}')
    if contacts != EXPECTED_CONTACTS or (fields['life'], fields['pow']) != END:
        raise ValueError(f'{path.name} unexpected contacts or payments')
    print(path.name, 'ticks', len(rows), 'contacts', contacts, 'draws', draws,
          'life', fields['life'], 'power', fields['pow'])
    return b''.join(line + b'\n' for line in rows)


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--verify', action='store_true', help='only read and check previously generated logs')
    args = parser.parse_args()
    out = args.out.resolve()
    if out.is_relative_to(check.HERE.parents[2]):
        parser.error('keep private outputs outside the repository')
    if not args.verify:
        if not args.engine or not args.archives:
            parser.error('provide --engine and --archives for a native run')
        engine, archives = args.engine.resolve(), args.archives.resolve()
        if out.is_relative_to(engine) or out.is_relative_to(archives):
            parser.error('a new directory outside all inputs is required')
        build(out, engine, archives)
    for profile in ('full', 'noextra'):
        digest = sha256()
        for seat in (0, 1):
            path = out / profile / f'series-{seat}.log' if args.verify else run(out, profile, seat)
            digest.update(observations(path, seat))
        print(profile, digest.hexdigest(), flush=True)
        if digest.hexdigest() != EXPECTED:
            raise ValueError(f'{profile} unexpected native observations')


if __name__ == '__main__':
    main()
