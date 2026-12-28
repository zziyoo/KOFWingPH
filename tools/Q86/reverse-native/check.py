"""Private native two-round reverse KO test on the pinned Q80 engine and owners."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import os
import runpy
import subprocess

HERE = Path(__file__).resolve().parent
BASE = HERE.parents[1] / 'Q80' / 'native'
SOURCES = runpy.run_path(str(BASE / 'check.py'))['SOURCES']
BASE_DIGEST = 'b8dd235ed0e4691449a8458773bdd5a718b197476dd69fd067ef8425dba8ba2c'


EXPECTED = 'da1f13c8e7e1df3766d044be43f814c62e27cd27fe7ea2d536e89326de5a2b5d'
TRANSITIONS = [
    b'next r=2 intro=5 state=5900/5900 life=1500/1200 power=900/1050 seed=73784836 end=false',
    b'next r=2 intro=-256 state=5150/184 life=0/1200 power=1800/2100 seed=1877187408 end=true',
]


def observations(log):
    lines = log.read_bytes().splitlines()
    if [s for s in lines if s.startswith(b'next ')] != TRANSITIONS:
        raise ValueError(f'Unexpected native transition in {log.name}')
    rows = [s for s in lines if s.startswith(b'Q80 ')]
    if len(rows) != 5794:
        raise ValueError(f'Unexpected native duration in {log.name}')
    contacts = 0
    for tick, row in enumerate(rows):
        r, local = (1, tick) if tick < 2997 else (2, tick-2997)
        if not row.startswith(f'Q80 {tick} r={r} t={local} '.encode()):
            raise ValueError(f'Unexpected native clock in {log.name} at {tick}')
        if b' A=5000/0/' not in row:
            continue
        # Hit-only defence is delayed. At contact the standing target is
        # still taking full damage even after low-life multipliers arm.
        contacts += 1
        life = 1500 - (contacts - 50*(r-1))*30
        if (not row.endswith(b'/1/1/true') or b' D=200/3/' not in row or
                f' life={life+30}/1200 '.encode() not in row or
                f' life={life}/1200 pow={contacts*18}/{contacts*21} '.encode() not in rows[tick+1]):
            raise ValueError(f'Unexpected native hit in {log.name} at {tick}')
    if contacts != 100:
        raise ValueError(f'Unexpected native hit count in {log.name}')
    return b''.join(row+b'\n' for row in rows)


def harness():
    # Reuse Q80's load, native stepping, observation and round transition
    # verbatim. Only replace the input plan and its route-dependent checks.
    wire = (BASE / 'q80_test.go').read_bytes()
    if sha256(wire).hexdigest() != BASE_DIGEST:
        raise ValueError('Unreviewed native harness')
    text = wire.decode()
    start = text.index('\tcloseGap := func()')
    rounds = text.index('\tfor r := int32(1);', start)
    plan = text.index('\t\tif jump {', rounds)
    next_round = text.index('\t\tsys.mainThreadTask = ', plan)
    finish = text.index('\texpected := 2636', next_round)
    tail = text.index('\tif !sys.matchOver()', finish)
    end = text.index('\n}', tail)+2
    text = (text[:start] + text[rounds:plan] + '\t\treverseRound(t, a, d, step)\n' +
            text[next_round:finish] + text[tail:end].replace(' || tick != expected', ''))
    return (text.replace('pre := a.ss.no', 'pre, preD := a.ss.no, d.ss.no')
            .replace('fmt.Println()', 'reverseObservation(t, a, d, preD)\n\t\tfmt.Println()'))


def run_match(out, profile):
    digest = sha256()
    ticks = 0
    for seat in (0, 1):
        log = out / f'{profile}-{seat}.log'
        # EXCHANGE enables the A gethit fields in Q80's observation.
        env = dict(os.environ, SWAP=str(1-seat), NOEXTRA=str(int(profile == 'noextra')),
                   Q80JUMP='0', Q80EXCHANGE='1', Q80AIR='0')
        with log.open('xb') as stream:
            subprocess.run([str(out / 'Reverse.test'), '-test.run', '^TestQ80$', '-test.v'],
                           cwd=out, env=env, check=True, stdout=stream, stderr=subprocess.STDOUT)
        rows = observations(log)
        digest.update(rows)
        ticks += rows.count(b'\n')
    print(profile, f'2 matches, {ticks} logical ticks', digest.hexdigest(), flush=True)
    if digest.hexdigest() != EXPECTED:
        raise ValueError(f'Unexpected native observations in {profile}')


def main():
    parser = ArgumentParser(description=__doc__)
    for key in ('engine', 'archives', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    args = parser.parse_args()
    out = args.out.resolve()
    if any(out.is_relative_to(root) for root in (HERE.parents[2], args.engine.resolve(), args.archives.resolve())):
        raise ValueError('A fresh private output directory outside all inputs is required')
    out.mkdir(mode=0o700)
    SOURCES['copy_engine'](args.engine.resolve(), out)
    (out / 'src' / 'q80_test.go').write_text(harness())
    (out / 'src' / 'reverse_test.go').write_bytes((HERE / 'reverse_test.go').read_bytes())
    subprocess.run(['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-o', 'Reverse.test', './src'],
                   cwd=out, check=True)
    SOURCES['copy_owners'](args.archives.resolve(), out)
    for profile in ('full', 'noextra'):
        run_match(out, profile)


if __name__ == '__main__':
    main()
