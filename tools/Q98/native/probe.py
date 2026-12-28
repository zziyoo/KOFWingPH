"""Observe Krizalid's direct and cancelled quarter-circle kick in the pinned native engine."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from unittest.mock import patch
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / 'Q92' / 'native'))
import cancel
import check

# Input is relative to each player's starting direction. No state, meter or
# movement is forced. Q92's observation and process isolation remain unchanged.
ACTION = '''
    if a.ss.no!=5900 || d.ss.no!=5900 || a.life!=1500 || d.life!=1200 {t.Fatal("invalid start")}
    mode:=os.Getenv("Q92MOVE")
    cancel:=mode!="direct"
    edge:=3
    if cancel {edge=13}
    if mode=="early" {edge=10}
    if mode=="late" {edge=14}
    front:=InputBits(IB_PR)
    if d.facing<0 {front=IB_PL}
    stance:=os.Getenv("Q92GUARD")
    guardFrom,guardLength:=edge,0
    if cancel {guardFrom=0}
    if stance!="none" {
        length,err:=strconv.Atoi(stance[1:])
        if err!=nil || length<1 || length>120 {t.Fatal("invalid guard")}
        guardLength=length
    }
    for sys.roundState()!=2 || !a.ctrl() || !d.ctrl() {step(0,0)}
    for i:=0;i<4;i++ {step(0,0)}
    for tick<420 {
        var right,left InputBits
        i:=tick-209
        if i==0 && cancel {right=IB_A}
        switch i {
        case edge-3: right=IB_PD
        case edge-2: right=IB_PD|front
        case edge-1: right=front
        case edge: if mode!="dir" {right=IB_A}
        }
        if i>=guardFrom && i<guardFrom+guardLength {
            left=front
            if stance[0]=='l' && i>guardFrom {left|=IB_PD}
        }
        step(left,right)
    }
}
'''

DETAILS = '''
        for j, c := range []*Char{a,d} {
            other:=d
            if j==1 {other=a}
            label:=[]string{"A","D"}[j]
            fmt.Printf(" owner%s=%d/%d/%d",label,c.ss.sb.playerNo,c.animPN,c.spritePN)
            fmt.Printf(" bind%s=%d/%t/%g/%g/%g/%d/%d",label,c.bindTime,c.bindToId==other.id,c.bindPos[0],c.bindPos[1],c.bindFacing,len(c.targets),len(c.ghv.targetedBy))
            fmt.Printf(" angle%s=%g/%t/%g/%g",label,c.rot.angle,c.csf(CSF_angledraw),c.angleDrawScale[0],c.angleDrawScale[1])
            fmt.Printf(" clock%s=%d/%d/%d",label,c.anim.curtime,c.anim.curelemtime,c.animTime())
            fmt.Printf(" fxanim%s=",label)
            for k,e:=range sys.explods[c.playerNo] {
                if k>0 {fmt.Print("/")}
                fmt.Print(e.animNo)
            }
        }
'''


def source(observe=True):
    code = cancel.cancel_source(observe)
    if code.count(cancel.CANCEL) != 1 or code.count('anim7050:=0') != 1:
        raise ValueError('Unexpected Q92 test harness')
    return code.replace(cancel.CANCEL, ACTION).replace('anim7050:=0', DETAILS + 'anim7050:=0')


def build(out, engine, archives, observe=True):
    with patch.object(check, 'probe_source', source):
        check.build(out, engine, archives, observe)


# Every row specifies a physical trial and the final Zero life / both meters.
# The last two cases observe an additional receiver path outside the Core gate.
CASES = {
    'direct-70-none': (1405, 0, 150),
    'cancel-70-none': (1370, 21, 174),
    'direct-125-none': (1500, 0, 100),
    'direct-50-h48': (1482, 10, 112),
    'direct-70-h48': (1484, 20, 124),
    'cancel-70-h48': (1500, 10, 112),
    'cancel-70-l48': (1500, 10, 112),
    'early-70-none': (1370, 21, 174),
    'late-70-none': (1370, 21, 174),
    'dir-70-none': (1465, 21, 24),
    'direct-100-none': (1430, 42, 148),
    'direct-70-l48': (1430, 42, 148),
}
DIGEST = 'afc0379bc828fea4c9a0256775d99b90c21f7c75a1c8f3cd67cdd7a06d336aa9'
PLAIN = 'b42f612b4217f9a8cf12ac70a520fe381972f0e5910e2054f8f189d558143c4e'


def inputs(mode, guard, seat, tick):
    forward = 4 if seat == 0 else 8
    press = {'direct': 212, 'early': 219, 'cancel': 222, 'dir': 222, 'late': 223}[mode]
    buttons = {press-3: 2, press-2: forward | 2, press-1: forward}
    if mode != 'dir':
        buttons[press] = 16
    if mode != 'direct':
        buttons[209] = 16
    start = 212 if mode == 'direct' else 209
    defense = 0
    if guard != 'none' and start <= tick < start + 48:
        defense = forward | (2 if guard == 'l48' and tick > start else 0)
    return f'{defense}/{buttons.get(tick, 0)}'


def observations(path, seat, case):
    mode, gap, guard = case.split('-')
    gap = int(gap)
    lines = path.read_bytes().splitlines()
    rows = [line for line in lines if line.startswith(b'Q80 ')]
    if len(rows) != 420 or lines[-1] != b'PASS':
        raise ValueError(f'{path.name} incomplete native run')
    draws = 0
    commands = []
    bindings = []
    effects = []
    entries = []
    for tick, line in enumerate(rows):
        if not line.startswith(f'Q80 {tick} r=1 t={tick} '.encode()):
            raise ValueError(f'{path.name} discontinuous clock at {tick}')
        data = dict(pair.split('=', 1) for pair in line.decode().split()[2:])
        if data['input'] != inputs(mode, guard, seat, tick) or data['var20'] != '0':
            raise ValueError(f'{path.name} unexpected input or AI at {tick}')
        a, d = data['A'].split('/'), data['D'].split('/')
        if tick == 0 and (data['pre'], data['pred'], int(a[5]), int(d[5])) != (
                '5900', '5900', gap * seat - gap // 2, gap * (1-seat) - gap // 2):
            raise ValueError(f'{path.name} invalid opening')
        if tick in (204, 208, 419) and any(root[0] != '0' or root[3] != 'true' for root in (a, d)):
            raise ValueError(f'{path.name} unexpected control at {tick}')
        if data['hado'] == 'true':
            commands.append(tick)
        if d[:2] == ['1010', '1']:
            entries.append(tick)
        if data['bindA'].split('/')[1] == 'true':
            bindings.append(tick)
        if data['anim7050'] != '0':
            effects.append(tick)
        if data['angleA'] != '0/false/1/1' or data['angleD'] != '0/false/1/1':
            raise ValueError(f'{path.name} unexpected rotation or scale at {tick}')
        if a[0] == '1013':
            state, air, sprite = map(int, data['ownerA'].split('/'))
            if (state, air, sprite) != (1-seat, seat if a[1] == '0' else 1-seat, seat):
                raise ValueError(f'{path.name} inconsistent ownership at {tick}')
        draws += int(data['calls'])
        if int(data['seed']) != pow(16807, draws, 2147483647):
            raise ValueError(f'{path.name} RNG discontinuity at {tick}')
    window = {'direct': [212], 'early': list(range(219, 225)), 'cancel': [222, 223, 224],
              'dir': [], 'late': [223]}
    if commands != window[mode] or entries != ([] if mode == 'dir' else [212 if mode == 'direct' else 223]):
        raise ValueError(f'{path.name} unexpected command visibility or transfer')
    grabbed = guard == 'none' and gap == 70 and mode != 'dir'
    if len(bindings) != (14 if grabbed else 0):
        raise ValueError(f'{path.name} unexpected TargetBind count')
    boundary = case in ('direct-100-none', 'direct-70-l48')
    if effects != (list(range(272, 295)) if boundary else []):
        raise ValueError(f'{path.name} unexpected 7050 interval')
    life, own, peer = CASES[case]
    if data['life'] != f'{life}/1200' or data['pow'] != f'{own}/{peer}':
        raise ValueError(f'{path.name} unexpected payment')
    return rows, draws


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--plain', action='store_true', help='omit the Q92 sound observer')
    parser.add_argument('--verify', action='store_true', help='verify only the existing native traces')
    args = parser.parse_args()
    out = args.out.resolve()
    if out.is_relative_to(HERE.parents[2]):
        parser.error('keep all private outputs outside the repository')
    if not args.verify:
        if not args.engine or not args.archives:
            parser.error('provide --engine and --archives to build')
        engine, archives = args.engine.resolve(), args.archives.resolve()
        if out.is_relative_to(engine) or out.is_relative_to(archives):
            parser.error('a new output directory outside all inputs is required')
        build(out, engine, archives, not args.plain)
    for profile in ('full', 'noextra'):
        digest = sha256()
        plain = sha256()
        ticks = calls = 0
        for case in CASES:
            mode, gap, guard = case.split('-')
            for seat in (0, 1):
                path = out / profile / f'kriz-{seat}-{case}.log'
                if not args.verify:
                    check.launch(out, profile, 'kriz', seat, mode, int(gap), guard)
                rows, draws = observations(path, seat, case)
                ticks += len(rows)
                calls += draws
                for row in rows:
                    digest.update(row + b'\n')
                    plain.update(row.partition(b' snd=')[0] + b' snd=\n')
        print(profile, f'{len(CASES)*2} trials, {ticks} ticks, {calls} draws', digest.hexdigest(), flush=True)
        if digest.hexdigest() != (PLAIN if args.plain else DIGEST) or plain.hexdigest() != PLAIN:
            raise ValueError(f'{profile} unexpected native observations')


if __name__ == '__main__':
    main()
