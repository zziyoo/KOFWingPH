"""Probe the two adjacent 1500 distances and the peer seen in each action slot."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import os
import runpy
import subprocess

HERE = Path(__file__).resolve().parent
PROBE = runpy.run_path(str(HERE / 'probe.py'))
BASE = PROBE['BASE']

ACTIONS = '''
    if a.ss.no!=5900 || d.ss.no!=5900 || a.life!=1500 || d.life!=1200 {t.Fatal("invalid start")}
    for sys.roundState()!=2 || !a.ctrl() || !d.ctrl() {step(0,0)}
    for i:=0;i<4;i++ {step(0,0)}
    if tick!=209 {t.Fatal("unexpected control window")}
    back:=InputBits(IB_PL)
    if a.facing<0 {back=IB_PR}
    for _,key:=range []InputBits{IB_PD,IB_PD|back,back,IB_A} {step(key,0)}
    neutral:=func() bool {
        return a.ss.no==0 && d.ss.no==0 && a.ctrl() && d.ctrl() && a.ss.time>=4 && d.ss.time>=4
    }
    for tick<720 {
        step(0,0)
        if tick>=320 && neutral() {break}
    }
    if !neutral() {t.Fatal("incomplete throw recovery")}
    if os.Getenv("Q92MOVE")=="repeat" {
        for i:=0;i<4;i++ {step(back,0)}
        step(0,0);step(0,0)
        for i:=0;i<2;i++ {
            if !a.ctrl() || !d.ctrl() {t.Fatal("lost control before jab")}
            step(IB_X,0)
            for n:=0;n<24;n++ {step(0,0)}
        }
        if !neutral() {t.Fatal("incomplete jab recovery")}
    }
'''

SLOTS = '''
    order,seenA,seenD:="","",""
    peer:=func(c *Char) string {
        return fmt.Sprintf("%d/%d/%d/%d/%d/%d",c.ss.no,c.ss.time,c.animNo,c.animTime(),c.hitby[0].time,c.hitby[1].time)
    }
    q105Before=func(c *Char) {
        if c==a {order+="A";seenA=peer(d)}
        if c==d {order+="D";seenD=peer(a)}
    }
'''

DETAILS = '''
    fmt.Printf(" hbA=%d/%d hbD=%d/%d order=%s seenA=%s seenD=%s",
        a.hitby[0].time,a.hitby[1].time,d.hitby[0].time,d.hitby[1].time,order,seenA,seenD)
'''


def replace(code, before, after):
    if code.count(before) != 1:
        raise ValueError(f'Unexpected source near {before[:40]}')
    return code.replace(before, after)


def build(out, engine):
    out.mkdir(mode=0o700)
    BASE.Q86['SOURCES']['copy_engine'](engine, out)
    code = replace(PROBE['source'](engine, True), PROBE['ACTION'], ACTIONS)
    code = replace(code, 'step := func(ka, kd InputBits) {', SLOTS +
                   'step := func(ka, kd InputBits) {\n order,seenA,seenD="","",""')
    code = replace(code, 'fmt.Printf(" pred=', DETAILS + 'fmt.Printf(" pred=')
    test = out / 'src' / 'q92_test.go'
    test.write_text(code, encoding='utf-8')
    subprocess.run(['gofmt', '-w', str(test)], cwd=out, check=True)

    # The overlay only reads the two roots at the actual dispatch site.
    native = out / 'src' / 'char.go'
    sound = 'func (c *Char) playSound(params *PlaySndParams) {'
    code = replace(native.read_text(encoding='utf-8'), sound,
                   'var q92Observe func(*Char,*PlaySndParams)\nvar q105Before func(*Char)\n' +
                   sound + '\n if q92Observe!=nil {q92Observe(c,params)}')
    code = replace(code, 'c.actionRun()', 'if q105Before!=nil {q105Before(c)}\n c.actionRun()')
    observer = out / 'observer.go'
    observer.write_text(code, encoding='utf-8')
    (out / 'overlay.json').write_text(json.dumps({'Replace': {str(native): str(observer)}}))
    subprocess.run(['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-p=1', '-o', 'Q92Native.test',
                    '-overlay=overlay.json', './src'], cwd=out, check=True)

# Four direct probes observed before the character-dispatch observer was added.
DIRECT = 'e8e82b9a7722bedd6f64e2de8839ed50fceb7d1496e45e9d5a9083a43a5a5845'
OBSERVED = 'a0a38abe63892156f75066d3ac947ef4ae3eff3c0da66b036b7f094a0462bc84'


def verify_wake(rows, seat):
    # Each character increments state time in actionRun. Animation advances
    # later, in Char.tick, so both seats observe AnimTime -1 at t520.
    expected = (
        ('5120/15/5120/-2/0/0', '5120/16/5120/-2/1/0', '0/0', '1/0'),
        ('5120/16/5120/-1/0/0', '5120/17/5120/-1/1/0', '13/0', '1/0'),
        ('5120/17/5120/0/0/0', '0/1/0/-164/12/3', '12/0', '12/3'),
        ('0/1/0/-163/11/2', '0/2/0/-163/11/2', '11/0', '11/2'),
    )
    for t, (first, second, ha, hd) in enumerate(expected, 519):
        actual = tuple(rows[t][k] for k in ('order', 'seenA', 'hbA', 'hbD'))
        if actual != (('AD', 'DA')[seat], (first, second)[seat], ha, hd):
            raise ValueError(f'Zero seat {seat} wake-up timing at {t} {actual}')


def verify_pair(folder, seat, gap, digest, direct):
    def trace(mode):
        path = folder / f'zero-{seat}-{mode}-{gap}-none.log'
        log = path.read_bytes().splitlines()
        lines = [line for line in log if line.startswith(b'Q80 ')]
        if not lines or log[-1] != b'PASS':
            raise ValueError(f'Incomplete native test {path.name}')
        digest.update(b''.join(line+b'\n' for line in lines))
        return lines

    hit = gap == 102
    end = 525 if hit else 320
    base, repeat = trace('direct'), trace('repeat')
    label = f'Zero seat {seat} gap {gap}'
    if len(base) != end or len(repeat) != end+56 or repeat[:end] != base:
        raise ValueError(f'{label} inconsistent direct and extended runs')
    for line in base:
        direct.update(line.split(b' hbA=')[0]+b' pred='+line.split(b' pred=')[1]+b'\n')
    back = 4 if seat == 0 else 8
    buttons = {209: 2, 210: 2|back, 211: back, 212: 16, end+6: 128, end+31: 128}
    buttons.update({end+i: back for i in range(4)})
    rows = []
    calls = base_calls = 0
    for t, line in enumerate(repeat):
        if not line.startswith(f'Q80 {t} r=1 t={t} '.encode()):
            raise ValueError(f'{label} clock at {t}')
        row = dict(s.split('=', 1) for s in line.decode().split()[2:])
        calls += int(row['calls'])
        if t == end-1:
            base_calls = calls
        if row['input'] != f'{buttons.get(t, 0)}/0' or int(row['seed']) != pow(16807, calls, 2147483647):
            raise ValueError(f'{label} buttons or RNG at {t}')
        if row['order'] not in ('AD', 'DA') or any(
                len(row[field].split('/')) != n for field, n in
                [('seenA', 6), ('seenD', 6), ('hbA', 2), ('hbD', 2)]):
            raise ValueError(f'{label} incomplete action observer at {t}')
        rows.append(row)
    if (rows[0]['pre'], rows[0]['pred']) != ('5900', '5900') or not rows[212]['A'].startswith('1500/1/'):
        raise ValueError(f'{label} incorrect entry')
    if hit:
        if (not rows[252]['A'].startswith('1501/0/') or not rows[252]['D'].startswith('1502/0/') or
                rows[252]['contact'] != '1' or rows[354]['life'] != '1500/979'):
            raise ValueError(f'{label} expected throw contact and payment')
        verify_wake(rows, seat)
    elif any(rows[t]['contact'] != '0' or not rows[t]['A'].startswith('1500/') for t in range(252, 255)):
        raise ValueError(f'{label} unexpected throw contact')
    for t in (end+6, end+31):
        if not rows[t]['A'].startswith('200/1/'):
            raise ValueError(f'{label} missed jab at {t}')
    if any(row['contact'] != '0' or row['life'] != rows[end-1]['life'] for row in rows[end:]):
        raise ValueError(f'{label} unexpected follow-up contact')
    if not all(rows[-1][key].startswith('0/') and rows[-1][key].split('/')[3] == 'true' for key in ('A', 'D')):
        raise ValueError(f'{label} incomplete recovery')
    return len(base)+len(repeat), base_calls+calls


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--verify', action='store_true')
    parser.add_argument('--profile', choices=('full', 'noextra'))
    args = parser.parse_args()
    out = args.out.resolve()
    if out.is_relative_to(HERE.parents[2]):
        parser.error('Use a private output directory outside the repository')
    if not args.verify:
        if not args.engine or not args.archives:
            parser.error('A native run requires --engine and --archives')
        engine, archives = args.engine.resolve(), args.archives.resolve()
        if out.is_relative_to(engine) or out.is_relative_to(archives):
            parser.error('Use a fresh output directory outside the inputs')
        os.environ['GOMAXPROCS'] = '1'
        build(out, engine)
        BASE.Q86['SOURCES']['copy_owners'](archives, out)
    for profile in ([args.profile] if args.profile else ['full', 'noextra']):
        digest, direct = sha256(), sha256()
        ticks = calls = 0
        for seat in (0, 1):
            for gap in (102, 103):
                if not args.verify:
                    for mode in ('direct', 'repeat'):
                        BASE.launch(out, profile, 'zero', seat, mode, gap)
                frames, draws = verify_pair(out / profile, seat, gap, digest, direct)
                ticks += frames
                calls += draws
        print(profile, '8 cases', ticks, 'ticks', calls, 'draws', digest.hexdigest(),
              'prior observations', direct.hexdigest(), flush=True)
        if direct.hexdigest() != DIRECT:
            raise ValueError('Action observer changed prior native fields')
        if digest.hexdigest() != OBSERVED:
            raise ValueError(f'{profile} boundary projection changed')


if __name__ == '__main__':
    main()
