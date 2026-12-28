"""Zero's quarter-circle-back throw and the receiver's native global pauses.

Use the Q98 private environment and a fresh output directory:
python3 tools/Q98/native/zero.py --engine "$CLEAN_IKEMEN" --archives "$AUTHORIZED_ZIPS" --out "$ZERO"
python3 tools/Q98/native/zero.py --verify --out "$ZERO"

Each profile runs both Zero seats at gaps 70 and 125. From t209 through
t212, give Zero down, down-back, back, then light kick. Output stays in
private {full,noextra}/zero-{seat}-{probe,legacy}-{gap}-none.log files.
A is Zero. D is the target. gp reports the input pause buffer, live timer,
next buffer, pause owner, background pause and both movement allowances.
The 70-unit throw runs to t524. The 125-unit whiff runs to t319.

The legacy control is a separate test process. It preserves the earlier
guard against unhandled global pauses and must reject the request at t405.
The primary test executes the timer and action code from the verified
System.action body. It never clears Pause to advance the test. As before,
the test does not run the graphical frontend or audio playback.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from unittest.mock import patch
import os
import subprocess

import probe

BASE = probe.check
ACTION = '''
    if a.ss.no!=5900 || d.ss.no!=5900 || a.life!=1500 || d.life!=1200 {t.Fatal("invalid start")}
    for sys.roundState()!=2 || !a.ctrl() || !d.ctrl() {step(0,0)}
    for i:=0;i<4;i++ {step(0,0)}
    back:=InputBits(IB_PL)
    if a.facing<0 {back=IB_PR}
    for _,keys:=range []InputBits{IB_PD,IB_PD|back,back,IB_A} {step(keys,0)}
    for tick<720 {
        step(0,0)
        if tick>=320 && a.ss.no==0 && d.ss.no==0 && a.ctrl() && d.ctrl() && a.ss.time>=4 && d.ss.time>=4 {
            return
        }
    }
    t.Fatal("incomplete recovery")
'''


def source(engine, observe):
    # Extract the entire uninterrupted engine action block between the
    # stage bounds and charUpdate. copy_engine authenticates system.go first.
    system = (engine / 'src' / 'system.go').read_text(encoding='utf-8')
    method = system.split('func (s *System) action() {', 1)[1]
    begin = method.index('if s.envcol_time > 0 {')
    end = method.index('\n\t}', method.index('s.nomusic =', begin))
    body = method[begin:end]
    if body.count('s.charList.action()') != 1 or 's.pausetime--' not in body or 's.pausetime = s.pausetimebuffer' not in body:
        raise ValueError('Unexpected native action block')
    setup, tail = BASE_PROBE(observe).split('q92Action(t,a,d,step)')
    start = setup.index('if sys.supertime != 0 ||')
    finish = setup.index('sys.charUpdate()', start)
    # Keep the former rejection as an independent negative control. The
    # actual test executes the pinned engine timers, flags and actor queue.
    setup = setup[:start] + '''
        pending:=sys.pausetimebuffer
        gameTime:=sys.gameTime()
        if os.Getenv("Q92MOVE")=="legacy" {
        ''' + setup[start:finish] + '''
        } else {
            if !sys.tickFrame() {t.Fatal("expected a logical frame")}
            s:=&sys
            ''' + body + '''
        }
        ''' + setup[finish:]
    setup = setup.replace('fmt.Printf(" pred=', probe.DETAILS + '''
        fmt.Printf(" game=%d gp=%d/%d/%d/%d/%t/%d/%d",gameTime,pending,sys.pausetime,sys.pausetimebuffer,sys.pauseplayerno,sys.pausebg,a.pauseMovetime,d.pauseMovetime)
        fmt.Printf(" bonus=%d/%g/%d contact=%d envcolor=%d",a.cnsvar[5],a.cnsfvar[1],a.cnsvar[59],a.moveContact(),sys.envcol_time)
        fmt.Printf(" pred=''')
    helper = tail[tail.index('// Q92 additions'):tail.index('func q92Action(')]
    return setup + ACTION + '}\n' + helper


BASE_PROBE = BASE.probe_source


def build(out, engine, archives, observe=True):
    with patch.object(BASE, 'probe_source', lambda flag: source(engine, flag)):
        BASE.build(out, engine, archives, observe)


def launch(out, profile, seat, gap, mode):
    path = out / profile / f'zero-{seat}-{mode}-{gap}-none.log'
    try:
        BASE.launch(out, profile, 'zero', seat, mode, gap)
    except subprocess.CalledProcessError:
        # Never resume a failed run. Only the independent guard test can
        # fail, and only for the documented pending native pause request.
        if mode != 'legacy' or gap != 70 or not path.is_file() or not legacy_stop(path):
            raise
    return path


def legacy_stop(log):
    data = log.read_bytes()
    return b'unexpected global pause in the logical-step probe' in data and b'--- FAIL: TestQ92' in data


def parse(log, seat, gap):
    lines = log.read_bytes().splitlines()
    raw = [line for line in lines if line.startswith(b'Q80 ')]
    if not raw or not (lines[-1] == b'PASS' or legacy_stop(log)):
        raise ValueError(f'{log.name} incomplete trace')
    rows = []
    calls = 0
    back = 4 if seat == 0 else 8
    keys = {209: 2, 210: 2 | back, 211: back, 212: 16}
    for tick, row in enumerate(raw):
        if not row.startswith(f'Q80 {tick} r=1 t={tick} '.encode()):
            raise ValueError(f'{log.name} discontinuous clock at {tick}')
        data = dict(pair.split('=', 1) for pair in row.decode().split()[2:])
        if data['input'] != f'{keys.get(tick, 0)}/0' or data['bonus'].split('/')[2] != '0':
            raise ValueError(f'{log.name} wrong physical command or AI at {tick}')
        calls += int(data['calls'])
        if int(data['seed']) != pow(16807, calls, 2147483647):
            raise ValueError(f'{log.name} RNG discontinuity at {tick}')
        if tick == 0:
            left = int(data['A'].split('/')[5])
            right = int(data['D'].split('/')[5])
            if (data['pre'], data['pred'], left, right) != (
                    '5900', '5900', gap * seat - gap // 2, gap * (1-seat) - gap // 2):
                raise ValueError(f'{log.name} wrong starting distance')
        rows.append(data)
    return rows, b''.join(row + b'\n' for row in raw)


DIGEST = '86eb43f353a59d4a9dddcb8328d576cc443e6888a02db290d41e1d990587010b'
CONTROL = '252c09ed8711d2d5e654ee6ee15a7870a3e2fd1e87aa44bfc2f8ce236895892a'


def verify(rows, control, seat, gap):
    hit = gap == 70
    if len(rows) != (525 if hit else 320) or len(control) != (405 if hit else 320):
        raise ValueError('Unexpected native or control trace length')
    # The old harness did not decrement EnvColor. Its one-tick request
    # remains visible only in the guard run until the expected failure.
    for t, row in enumerate(control):
        expected = dict(rows[t])
        if hit and t >= 354:
            expected['envcolor'] = '1'
        if row != expected:
            raise ValueError(f'Control diverged before pause at {t}')
    for t, row in enumerate(rows):
        if int(row['game']) != t or int(row['match']) != t + 1:
            raise ValueError(f'Clock discontinuity at {t}')
        if row['envcolor'] != str(int(hit and t == 353)):
            raise ValueError(f'EnvColor drift at {t}')
    if not rows[212]['A'].startswith('1500/1/1500/') or rows[212]['pow'] != '208/0':
        raise ValueError('Missing 1500 entry or initial power')
    if not all(rows[-1][root].startswith('0/') and rows[-1][root].split('/')[3] == 'true'
               for root in ('A', 'D')):
        raise ValueError('Missing return to controlled idle')
    requests = [t for t, row in enumerate(rows) if int(row['gp'].split('/')[2]) < 0]
    paused = [t for t, row in enumerate(rows) if int(row['gp'].split('/')[1]) > 0]
    if not hit:
        if requests or paused or rows[-1]['life'] != '1500/1200' or not rows[290]['A'].startswith('0/1/'):
            raise ValueError('Unexpected contact or pause on a whiff')
        return
    if requests != list(range(404, 425, 4)) or paused != [t+i for t in requests for i in (1, 2)]:
        raise ValueError('Expected six native two-tick pauses')
    for t in paused:
        if rows[t]['calls'] != '0' or any(rows[t][k] != rows[t-1][k] for k in
                                         ('A', 'D', 'clockA', 'clockD', 'life', 'seed')):
            raise ValueError(f'Unexpected root or RNG change during Pause at {t}')
        helpers = [v for k, v in rows[t].items() if k.startswith('h') and k[1:].isdigit()]
        if helpers != [f'8000/8000/{t}/8500']:
            raise ValueError(f'Meter did not advance during Pause at {t}')
    if (rows[252]['A'].split('/')[:2] != ['1501', '0'] or
            rows[252]['D'].split('/')[:2] != ['1502', '0'] or
            rows[253]['ownerD'] != f'{seat}/{seat}/{1-seat}' or
            rows[253]['bindD'].split('/')[1:4] != ['true', '85', '0'] or
            rows[353]['life'] != '1500/1200' or rows[354]['life'] != '1500/979' or
            rows[404]['ownerD'] != f'{seat}/{1-seat}/{1-seat}' or
            rows[450]['ownerD'] != '/'.join([str(1-seat)]*3)):
        raise ValueError('Wrong target ownership, binding or payment')
    for tick, state in ((404, 1406), (450, 5100), (453, 5101), (474, 5110), (504, 5120), (521, 0)):
        if not rows[tick]['D'].startswith(f'{state}/1/'):
            raise ValueError(f'Wrong receiver transfer at {tick}')


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--verify', action='store_true')
    args = parser.parse_args()
    out = args.out.resolve()
    if out.is_relative_to(probe.HERE.parents[2]):
        parser.error('use private output outside the repository')
    if not args.verify:
        if not args.engine or not args.archives:
            parser.error('a native run requires --engine and --archives')
        engine, archives = args.engine.resolve(), args.archives.resolve()
        if out.is_relative_to(engine) or out.is_relative_to(archives):
            parser.error('use a fresh output directory outside all inputs')
        os.environ['GOMAXPROCS'] = '1'
        os.environ['GOFLAGS'] = (os.environ.get('GOFLAGS', '') + ' -p=1').strip()
        build(out, engine, archives)
    for profile in ('full', 'noextra'):
        primary, legacy = sha256(), sha256()
        for seat in (0, 1):
            for gap in (70, 125):
                traces = []
                for mode, digest in (('probe', primary), ('legacy', legacy)):
                    path = out / profile / f'zero-{seat}-{mode}-{gap}-none.log'
                    if not args.verify:
                        launch(out, profile, seat, gap, mode)
                    if legacy_stop(path) != (mode == 'legacy' and gap == 70):
                        raise ValueError(f'{path.name} unexpected guard status')
                    rows, payload = parse(path, seat, gap)
                    digest.update(payload)
                    traces.append(rows)
                verify(*traces, seat, gap)
        print(profile, 'native 1690 ticks', primary.hexdigest(), 'guard control', legacy.hexdigest(), flush=True)
        if (primary.hexdigest(), legacy.hexdigest()) != (DIGEST, CONTROL):
            raise ValueError('Unexpected native throw or original guard trace')


if __name__ == '__main__':
    main()
