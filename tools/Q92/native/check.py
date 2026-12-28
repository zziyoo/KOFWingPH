"""Observe reversible single-normal probes on the fixed native Ikemen package."""
from argparse import ArgumentParser
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
from pathlib import Path
import json
import os
import runpy
import subprocess
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
Q86 = runpy.run_path(str(HERE.parents[1] / 'Q86' / 'native' / 'check.py'))


def probe_source(observe=True):
    code = Q86['Q80'].read_text(encoding='utf-8')
    if sha256(code.encode()).hexdigest() != Q86['Q80_DIGEST']:
        raise ValueError('Unexpected Q80 harness')

    def section(start, end, replacement):
        nonlocal code
        left = code.index(start)
        right = code.index(end, left)
        code = code[:left] + replacement + code[right:]

    code = code.replace('"testing"', '"testing"\n    "strconv"')
    section('func TestQ80(', 'cfg, err := loadConfig', '''func TestQ92(t *testing.T) {
        const jump, exchange, air = false, false, true
        ''')
    section('gap := 70', 'for i, def :=', '''gap,err := strconv.Atoi(os.Getenv("Q92GAP"))
        if err!=nil || gap<32 || gap>160 {t.Fatal("invalid initial gap")}
        ''')
    sounds = '''q92Observe = func(c *Char, p *PlaySndParams) {
        owner := "A"
        if c.playerNo==d.playerNo {owner="D"}
        if cues!="" {cues+="/"}
        cues+=fmt.Sprintf("%s:%s:%d:%d:%d:%d",owner,p.ffx,p.group,p.number,p.channel,p.volume)
    }
    ''' if observe else ''
    code = code.replace('step := func(ka, kd InputBits) {', 'cues := ""\n' + sounds +
                        'step := func(ka, kd InputBits) {\n cues = ""')
    code = code.replace('pre := a.ss.no', 'pre, pred := a.ss.no,d.ss.no')
    section('var attack string', 'sys.globalCollision()', '''actor, target := a,d
        if os.Getenv("Q92ACTOR")=="kriz" {actor,target=d,a}
        attack := q92Collision(actor,target)
        ''')
    code = code.replace('attack, d.inguarddist)', 'attack, target.inguarddist)')
    code = code.replace('fmt.Println()', 'fmt.Printf(" pred=%d snd=%s\\n",pred,cues)')
    code = code[:code.index('closeGap := func()')] + 'q92Action(t,a,d,step)\n}\n'
    return code + (HERE / 'probe.go.txt').read_text(encoding='utf-8')


def build(out, engine, archives, observe=True):
    out.mkdir(mode=0o700)
    Q86['SOURCES']['copy_engine'](engine, out)
    source = out / 'src' / 'q92_test.go'
    source.write_text(probe_source(observe), encoding='utf-8')
    subprocess.run(['gofmt', '-w', str(source)], cwd=out, check=True)
    args = ['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-o', 'Q92Native.test']
    if observe:
        native = out / 'src' / 'char.go'
        marker = 'func (c *Char) playSound(params *PlaySndParams) {'
        original = native.read_text()
        if original.count(marker) != 1:
            raise ValueError('Unverified native sound entry')
        observer = out / 'sound-observer.go'
        observer.write_text(original.replace(marker, 'var q92Observe func(*Char,*PlaySndParams)\n\n' + marker +
                                              '\n if q92Observe!=nil {q92Observe(c,params)}'))
        (out / 'overlay.json').write_text(json.dumps({'Replace': {str(native): str(observer)}}))
        args.append('-overlay=overlay.json')
    subprocess.run([*args, './src'], cwd=out, check=True)
    Q86['SOURCES']['copy_owners'](archives, out)


def launch(out, profile, actor, seat, move, gap, guard='none'):
    folder = out / profile
    folder.mkdir(exist_ok=True)
    log = folder / f'{actor}-{seat}-{move}-{gap}-{guard}.log'
    env = dict(os.environ, SWAP=str(1 - seat), NOEXTRA=str(int(profile == 'noextra')), Q92ACTOR=actor,
               Q92GAP=str(gap), Q92MOVE=move, Q92GUARD=guard)
    # loadConfig saves the generated INI in its working directory.
    # Isolate each launch so concurrent cases never share mutable files.
    env['GOMAXPROCS'] = '1'
    with TemporaryDirectory(dir=out) as cwd, log.open('xb') as stream:
        for part in ('data', 'chars'):
            (Path(cwd) / part).symlink_to(out / part, target_is_directory=True)
        subprocess.run([str(out / 'Q92Native.test'), '-test.run', '^TestQ92$', '-test.v'],
                       cwd=cwd, env=env, check=True, stdout=stream, stderr=subprocess.STDOUT)
    return log


MOVES = {'a': 16, 'y': 256, 'b': 32, 'dx': 128, 'da': 16, 'dy': 256}
# Guards start in the standing posture. Back changes to down-back on tick 2
# for a low attempt. Resolution (including a hit through guard) is native.
GUARD_GAPS = {
    'zero': dict(a=52, y=40, b=52, dx=70, da=70, dy=70),
    'kriz': dict(a=52, y=50, b=50, dx=70, da=70, dy=70),
}
EDGE_GAPS = {
    'zero': dict(a=(56,57,135,136), y=(50,51,79,80), b=(60,61), dx=(95,96), da=(95,96), dy=(81,82)),
    'kriz': dict(a=(140,141), y=(51,52), b=(51,52), dx=(99,100), da=(103,104), dy=(126,127)),
}


def cases():
    for actor in ('zero', 'kriz'):
        for move in MOVES:
            focus = GUARD_GAPS[actor][move]
            for gap in dict.fromkeys((focus, 40, 70, 118, *EDGE_GAPS[actor][move])):
                # At 50 the owned defender can move first and shift Krizalid
                # to his far attack. Keep a stable close guard pair as well.
                guarded = gap == focus or (actor == 'kriz' and move in ('y', 'b') and gap == 40)
                for guard in ('none', 'high', 'low') if guarded else ('none',):
                    for seat in (0, 1):
                        yield actor, seat, move, gap, guard


# SHA256 of Q80-prefixed rows only, LF terminated, in cases() order.
DIGEST = 'ca881f89805d6ae9d37479ab9f0fa0af0e8937b9579708e4041f8668258fe611'
PLAIN = '3b215d1fd9e5b98c2dccf7b0fc7f32054481cdd1f3eaa591c567d23e4d12125a'


def observations(log, actor, seat, move, gap, guard):
    lines = log.read_bytes().splitlines()
    rows = [line for line in lines if line.startswith(b'Q80 ')]
    if len(rows) != 320 or lines[-1] != b'PASS':
        raise ValueError(f'{log.name} incomplete native run ({len(rows)} ticks)')
    down = move.startswith('d')
    edge = 217 if down else 209
    attack, target = ('A', 'D') if actor == 'zero' else ('D', 'A')
    back = 8 if (seat == 0) == (actor == 'zero') else 4
    draws = 0
    first_control = None
    action = None
    contacts = []
    for tick, line in enumerate(rows):
        if not line.startswith(f'Q80 {tick} r=1 t={tick} '.encode()):
            raise ValueError(f'{log.name} unexpected clock at {tick}')
        data = dict(pair.split('=', 1) for pair in line.decode().split()[2:])
        roots = {k: data[k].split('/') for k in ('A', 'D')}
        if tick == 0:
            if (data['pre'], data['pred'], data['life'], data['pow']) != ('5900', '5900', '1500/1200', '0/0'):
                raise ValueError(f'{log.name} invalid initial state')
            for i, key in ((seat, 'A'), (1 - seat, 'D')):
                if float(roots[key][5]) != i * gap - gap // 2 or int(roots[key][9]) != 1 - 2 * i:
                    raise ValueError(f'{log.name} invalid seat or gap')
        controlled = data['round'] == '2' and all(row[3] == 'true' for row in roots.values())
        if first_control is None and controlled:
            first_control = tick
        if tick == 319 and not (controlled and all(row[0] == '0' for row in roots.values())):
            raise ValueError(f'{log.name} did not recover')
        key = MOVES[move] if tick == edge else 0
        if down and 209 <= tick <= edge + 32:
            key |= 2
        defense = 0
        if guard != 'none' and edge <= tick < edge + 24:
            defense = back | (2 if guard == 'low' and tick > edge else 0)
        expected = f'{key}/{defense}' if attack == 'A' else f'{defense}/{key}'
        if data['input'] != expected:
            raise ValueError(f'{log.name} input {tick} observed {data["input"]} expected {expected}')
        if tick == edge:
            action = int(roots[attack][0])
        if roots[target][1] == '0' and roots[target][0] in ('150', '152', '231', '5000', '5010'):
            contacts.append(f'{tick}/{roots[target][0]}')
        draws += int(data['calls'])
        if int(data['seed']) != pow(16807, draws, 2147483647):
            raise ValueError(f'{log.name} invalid RNG progression at {tick}')
    if first_control != 204 or not 200 <= action <= 499:
        raise ValueError(f'{log.name} control at {first_control}, action {action}')
    return rows, (log.name, action, ','.join(contacts) or '-', data['life'], data['pow'], draws)


def verify(out, profile, observe):
    digest = sha256()
    plain = sha256()
    summary = ['file\taction\treceiver_entries\tlife\tpower\tdraws']
    ticks = 0
    for case in cases():
        log = out / profile / ('-'.join(map(str, case)) + '.log')
        rows, values = observations(log, *case)
        ticks += len(rows)
        summary.append('\t'.join(map(str, values)))
        for row in rows:
            digest.update(row + b'\n')
            plain.update(row.partition(b' snd=')[0] + b' snd=\n')
    if digest.hexdigest() != (DIGEST if observe else PLAIN) or plain.hexdigest() != PLAIN:
        raise ValueError(f'{profile} unexpected observations {digest.hexdigest()} stripped {plain.hexdigest()}')
    print(f'{profile} {len(summary) - 1} cases, {ticks} ticks, SHA256 {digest.hexdigest()}', flush=True)
    return '\n'.join(summary) + '\n'


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--jobs', type=int, choices=(1, 2), default=1)
    parser.add_argument('--plain', action='store_true', help='compile without the sound observer')
    parser.add_argument('--verify', action='store_true', help='only read and check previously generated logs')
    args = parser.parse_args()
    out = args.out.resolve()
    if out.is_relative_to(HERE.parents[2]):
        parser.error('private output must remain outside the repository')
    if not args.verify:
        if not args.engine or not args.archives:
            parser.error('provide --engine and --archives for a native run')
        engine, archives = args.engine.resolve(), args.archives.resolve()
        if out.is_relative_to(engine) or out.is_relative_to(archives):
            parser.error('a new output directory outside all inputs is required')
        build(out, engine, archives, not args.plain)
    for profile in ('full', 'noextra'):
        if not args.verify:
            with ThreadPoolExecutor(max_workers=args.jobs) as workers:
                list(workers.map(lambda case: launch(out, profile, *case), cases()))
        summary = verify(out, profile, not args.plain)
        if not args.verify:
            (out / f'{profile}.tsv').write_text(summary, encoding='utf-8')


if __name__ == '__main__':
    main()
