"""Native K 230 to 1010 cancel in hitpause. This path needs target-owned states.

Use the Q92 private Linux environment from README.md and a fresh output directory:
python3 tools/Q92/native/cancel.py --engine "$CLEAN_IKEMEN" --archives "$AUTHORIZED_ZIPS" --out "$CANCEL"
python3 tools/Q92/native/cancel.py --verify --out "$CANCEL"

Seat numbers identify Zero (A). Krizalid (D) presses a at t209, then down,
down-forward, forward and a on t219..222. The command is read after action,
before/contact sample D's MoveContact before action and after collision.
At t223 D cancels a non-controllable 230 into 1010. Its first HitDef takes
D to 1012 and A to 1013. The later 7050 Explod in 1010 is not reached here.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from unittest.mock import patch

import check

EXPECTED = 'cfcca5aebc7bd589824b59518888cc4ea7dec98695178eb3c0d845e5ea5ee5bf'
LENGTH = 420
EDGE = 222

PROBE_SOURCE = check.probe_source
CANCEL = '''
    if a.ss.no!=5900 || d.ss.no!=5900 || a.life!=1500 || d.life!=1200 {t.Fatal("invalid start")}
    edge,err:=strconv.Atoi(os.Getenv("Q92MOVE"))
    if err!=nil || edge<12 || edge>16 {t.Fatal("unexpected command timing")}
    for sys.roundState()!=2 || !a.ctrl() || !d.ctrl() {step(0,0)}
    for i:=0;i<4;i++ {step(0,0)}
    for i:=0;i<350;i++ {
        var keys InputBits
        front:=IB_PR
        if d.facing<0 {front=IB_PL}
        switch i {
        case 0,edge: keys=IB_A
        case edge-3: keys=IB_PD
        case edge-2: keys=IB_PD | InputBits(front)
        case edge-1: keys=InputBits(front)
        }
        step(0,keys)
        if tick>=420 && a.ctrl() && d.ctrl() && a.ss.no==0 && d.ss.no==0 {return}
    }
    t.Fatal("incomplete recovery")
}
'''


def cancel_source(observe=True):
    setup, tail = PROBE_SOURCE(observe).split('q92Action(t,a,d,step)')
    setup = setup.replace('pre, pred := a.ss.no,d.ss.no','pre, pred := a.ss.no,d.ss.no\n before:=d.moveContact()')
    setup = setup.replace('sys.charList.action()', 'sys.charList.action()\n hado:=d.commandByName("hado_a")')
    setup = setup.replace('fmt.Printf(" pred=', '''anim7050:=0
        for _,e:=range sys.explods[d.playerNo] {
            if e.animNo==7050 {anim7050++}
        }
        fmt.Printf(" before=%d contact=%d hado=%t var20=%d anim7050=%d",before,d.moveContact(),hado,d.cnsvar[20],anim7050)
        fmt.Printf(" pred=''')
    helper = tail[tail.index('// Q92 additions'):tail.index('func q92Action(')]
    return setup + CANCEL + helper


def build(out, engine, archives):
    with patch.object(check, 'probe_source', cancel_source):
        check.build(out, engine, archives)


def run(out, profile, seat):
    path = check.launch(out, profile, 'kriz', seat, str(EDGE - 209), 70)
    return path.rename(out / profile / f'cancel-{seat}.log')


def observations(path, seat):
    lines = path.read_bytes().splitlines()
    rows = [line for line in lines if line.startswith(b'Q80 ')]
    if len(rows) != LENGTH or lines[-1] != b'PASS':
        raise ValueError(f'{path.name} incomplete native run')
    draws = 0
    forward = 4 if seat == 0 else 8
    buttons = {209: 16, EDGE - 3: 2, EDGE - 2: forward | 2, EDGE - 1: forward, EDGE: 16}
    command, special, fx = [], [], []
    for tick, line in enumerate(rows):
        if not line.startswith(f'Q80 {tick} r=1 t={tick} '.encode()):
            raise ValueError(f'{path.name} inconsistent clock at {tick}')
        fields = dict(pair.split('=', 1) for pair in line.decode().split()[2:])
        if fields['input'] != f'0/{buttons.get(tick, 0)}' or fields['var20'] != '0':
            raise ValueError(f'{path.name} unexpected input or AI at {tick}')
        a, d = fields['A'].split('/'), fields['D'].split('/')
        if tick == 0 and (fields['pre'], fields['pred'], int(a[5]), int(d[5])) != (
                '5900', '5900', 70 * seat - 35, 35 - 70 * seat):
            raise ValueError(f'{path.name} incorrect start')
        if tick in (204, 208, LENGTH - 1) and any(
                root[0] != '0' or root[3] != 'true' for root in (a, d)):
            raise ValueError(f'{path.name} unexpected control at {tick}')
        if tick == 213 and (d[:2] != ['230', '5'] or a[:2] != ['5000', '0']):
            raise ValueError(f'{path.name} missing normal contact')
        if 213 <= tick < 223 and (fields['pause'] != f'0/{222-tick}' or
                                  d[:4] != ['230', '5', '230', 'false']):
            raise ValueError(f'{path.name} inconsistent attack pause at {tick}')
        if fields['hado'] == 'true':
            command.append(tick)
        if d[0] == '1010':
            if not special and (fields['pred'] != '230' or fields['before'] == '0'
                                or d[1:4] != ['1', '1010', 'false']):
                raise ValueError(f'{path.name} unexpected special entry')
            special.append(tick)
        if fields['anim7050'] != '0':
            fx.append(tick)
        draws += int(fields['calls'])
        if int(fields['seed']) != pow(16807, draws, 2147483647):
            raise ValueError(f'{path.name} invalid RNG at {tick}')
        if tick == 224 and (a[:2] != ['1013', '0'] or d[:2] != ['1012', '0']):
            raise ValueError(f'{path.name} missing paired state transfer')
        if tick in (214, 313) and fields['life'] != '1465/1200':
            raise ValueError(f'{path.name} wrong first payment')
        if tick == 314 and (fields['life'] != '1370/1200' or a[0] != '5100'):
            raise ValueError(f'{path.name} missing target life change or landing')
    if command != [222, 223, 224] or special != [223] or fx:
        raise ValueError(f'{path.name} unexpected command, cancel or 7050 effect')
    print(path.name, 'ticks', len(rows), 'command', command, '1010 entry', special[0],
          '7050 ticks', len(fx), 'draws', draws, 'life', fields['life'], 'power', fields['pow'])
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
            path = out / profile / f'cancel-{seat}.log' if args.verify else run(out, profile, seat)
            digest.update(observations(path, seat))
        print(profile, digest.hexdigest(), flush=True)
        if digest.hexdigest() != EXPECTED:
            raise ValueError(f'{profile} unexpected native observations')


if __name__ == '__main__':
    main()
