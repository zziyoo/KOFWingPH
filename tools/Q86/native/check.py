"""Check the active airborne punch boundary in two native rounds per seat."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from typing import NamedTuple
import os
import runpy
import subprocess

HERE = Path(__file__).resolve().parent
Q80 = HERE.parents[1] / 'Q80' / 'native' / 'q80_test.go'
Q80_DIGEST = 'b8dd235ed0e4691449a8458773bdd5a718b197476dd69fd067ef8425dba8ba2c'
SOURCES = runpy.run_path(str(HERE.parents[1] / 'Q74' / 'native' / 'check.py'))


class Case(NamedTuple):
    split: int
    total: int
    first_ground: int
    victory: int
    seeds: tuple
    digest: str


CASES = {
    70: Case(1474, 2748, 302, 181, (1785389596, 1873556584),
             'ad318b976a6f4a9c0263dc1a1125ef0ea776dda0e8e2c5596e7ad21275ff4512'),
    75: Case(1476, 2752, 304, 182, (1589468237, 844091565),
             '12f6ee2943c02b24fec984f46b5d220ef114e3a08f80ce9ce36a2dd97646071b'),
    76: Case(1503, 2806, 294, 181, (1198794757, 1143889958),
             'ece59987f3a9ec177a7d6552264e6e4bb9ef2d083e780a662f854df1703f6832'),
}


def probe_source():
    """Specialize only the pinned test harness inside the private build."""
    code = Q80.read_text(encoding='utf-8')
    if sha256(code.encode()).hexdigest() != Q80_DIGEST:
        raise ValueError('Review Q80 harness changes before deriving the Q86 probe')

    # Keep the original character loading, ordered engine steps, observations
    # and physical input scheduling. The same Q80 row format feeds MatchCheck.
    def replace_section(start, end, new):
        nonlocal code
        left = code.index(start)
        right = code.index(end, left)
        code = code[:left] + new + code[right:]

    replace_section('func TestQ80(', 'cfg, err := loadConfig', '''func TestQ86(t *testing.T) {
    const jump, exchange, air = false, false, true
    ''')
    replace_section('gap := 70', 'for i, def :=', '''gap := map[string]int{"70": 70, "75": 75, "76": 76}[os.Getenv("Q86GAP")]
    if gap == 0 { t.Fatal("unexpected initial distance") }
    ''')
    replace_section('if jump {', 'punches := 0', '''q86Opening(step)
    closeGap()
    ''')
    # Both 21 ground hits plus an aerial hit and 22 ground hits after a
    # whiff are possible. Check exact counts on the emitted rows below.
    replace_section('life, ap, dp, victory :=', 'sys.mainThreadTask =', '''if sys.wins[p0] != r || sys.winTeam != p0 ||
        (punches != 21 && punches != 22) || a.life != 1500 || d.life != 0 ||
        a.power != 1364*r || d.power != 440*r || sys.intro != -256 || d.ss.no != 5150 {
        t.Fatal("unexpected round result")
    }
    ''')
    # Share the original six Up, fifteen neutral, X, fifty-nine neutral
    # sequence. Replace the Q80 whiff-only expectations with per-gap checks.
    replace_section('expected := 2636', 'for i := 0; i < 81; i++ {', '''if !sys.matchOver() || !sys.fightLoopEnd {
        t.Fatal("missing second win")
    }
}

func q86Opening(step func(InputBits, InputBits)) {
    ''')
    return code[:code.index('step(key, 0)')] + 'step(key, 0)\n}\n}\n'


def observations(log, gap, seat):
    """Verify contact and payment before hashing all native fields."""
    case = CASES[gap]
    lines = log.read_bytes().splitlines()
    expected = [
        f'next r=2 intro=5 state=5900/5900 life=1500/1200 power=1364/440 seed={case.seeds[0]} end=false',
        f'next r=2 intro=-256 state={case.victory}/5150 life=1500/0 power=2728/880 seed={case.seeds[1]} end=true',
    ]
    label = f'gap{gap}/{log.name}'
    if [line.decode() for line in lines if line.startswith(b'next ')] != expected:
        raise ValueError(f'Unexpected round transitions in {label}')
    rows = [line for line in lines if line.startswith(b'Q80 ')]
    if len(rows) != case.total:
        raise ValueError(f'Unexpected tick count in {label}, got {len(rows)}')
    for tick, line in enumerate(rows):
        r, local = (1, tick) if tick < case.split else (2, tick - case.split)
        if not line.startswith(f'Q80 {tick} r={r} t={local} '.encode()):
            raise ValueError(f'Unexpected clock in {label} at tick {tick}')

    def fields(i):
        return dict(pair.split('=', 1) for pair in rows[i].decode().split()[2:])

    def check(i, **wanted):
        actual = fields(i)
        for key, value in wanted.items():
            if actual.get(key) != value:
                raise ValueError(f'{label} tick {i} {key}={actual.get(key)} expected {value}')

    hit = gap in (70, 75)
    for prior, start, end in ((0, 209, case.split), (1, case.split + 9, case.total)):
        base_a, base_d = prior * 1364, prior * 440
        first_ground = start + case.first_ground - 209
        for offset in range(81):
            keys = '1/0' if offset < 6 else '128/0' if offset == 21 else '0/0'
            paid = int(hit and offset >= 34)
            check(start + offset, input=keys, jump='0/0/0', helpers='1',
                  life=f'1500/{1200 - 69 * paid}', pow=f'{base_a + 62 * paid}/{base_d + 20 * paid}')
        for i in range(start + 81, first_ground - 1):
            check(i, input='0/4' if seat == 0 else '0/8')
        check(first_ground - 1, input='0/0')
        check(first_ground, input='128/0')
        punches = sum(b' input=128/0 ' in line for line in rows[first_ground:end])
        if punches != (21 if hit else 22):
            raise ValueError(f'Unexpected ground punch count {punches} in {label} round {prior + 1}')

        contact = start + 33
        check(contact, hitdef='600/68/1/2/69/0/23/1', activebox='1/3', guarddist='150/true',
              pause='10/0' if hit else '0/0', shake='11' if hit else '0', hit='10' if hit else '-1')
        if hit:
            check(contact + 1, calls='3' if prior == 0 else '2')
            for offset in range(11):
                check(contact + offset, A=fields(contact)['A'], pause=f'{10-offset}/0', shake=str(11-offset))
            check(contact + 11, shake='0', hit='9')
        land = contact + (14 if hit else 4)
        check(land - 1, guarddist='0/false')
        if not fields(land)['A'].startswith('52/1/47/false/') or not fields(land + 5)['A'].startswith('0/1/0/true/'):
            raise ValueError(f'Unexpected landing in {label} at tick {land}')
    return b''.join(line + b'\n' for line in rows)


def check_matches(out, gap, profile):
    digest = sha256()
    for seat in (0, 1):
        log = out / f'gap{gap}' / f'{profile}-{seat}.log'
        env = dict(os.environ, SWAP=str(1 - seat), NOEXTRA=str(int(profile == 'noextra')), Q86GAP=str(gap))
        with log.open('xb') as stream:
            subprocess.run([str(out / 'Q86Native.test'), '-test.run', '^TestQ86$', '-test.v'],
                           cwd=out, env=env, check=True, stdout=stream, stderr=subprocess.STDOUT)
        digest.update(observations(log, gap, seat))
    print(f'gap{gap}', profile, f'2 matches, {2 * CASES[gap].total} logical ticks', digest.hexdigest(), flush=True)
    if digest.hexdigest() != CASES[gap].digest:
        raise ValueError(f'Unexpected native observations in gap{gap}/{profile}')


def main():
    parser = ArgumentParser(description=__doc__)
    for key in ('engine', 'archives', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    args = parser.parse_args()
    out = args.out.resolve()
    if any(out.is_relative_to(root) for root in (HERE.parents[2], args.engine.resolve(), args.archives.resolve())):
        raise ValueError('A fresh private output directory outside all inputs is required')
    code = probe_source()
    out.mkdir(mode=0o700)
    SOURCES['copy_engine'](args.engine.resolve(), out)
    source = out / 'src' / 'q86_test.go'
    source.write_text(code, encoding='utf-8')
    subprocess.run(['gofmt', '-w', str(source)], cwd=out, check=True)
    subprocess.run(['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-o', 'Q86Native.test', './src'],
                   cwd=out, check=True)
    SOURCES['copy_owners'](args.archives.resolve(), out)
    for gap in CASES:
        (out / f'gap{gap}').mkdir()
        for profile in ('full', 'noextra'):
            check_matches(out, gap, profile)


if __name__ == '__main__':
    main()
