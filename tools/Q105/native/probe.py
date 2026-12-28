"""Observe Zero's native 1500 inputs, cancels, global pauses and recovery."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import os
import subprocess
import sys
from unittest.mock import patch

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / 'Q98' / 'native'))
import zero

BASE = zero.BASE

ACTION = '''
    if a.ss.no!=5900 || d.ss.no!=5900 || a.life!=1500 || d.life!=1200 {t.Fatal("invalid start")}
    for sys.roundState()!=2 || !a.ctrl() || !d.ctrl() {step(0,0)}
    for i:=0;i<4;i++ {step(0,0)}
    if tick!=209 {t.Fatal("unexpected control window")}
    back:=InputBits(IB_PL)
    if a.facing<0 {back=IB_PR}
    mode:=os.Getenv("Q92MOVE")
    special:=func(button InputBits) {
        for _,keys:=range []InputBits{IB_PD,IB_PD|back,back,button} {step(keys,0)}
    }
    minimum:=320
    switch mode {
    case "alias": special(IB_B)
    case "follow","busy":
        special(IB_A)
        if mode=="follow" {
            if gap==70 {minimum=525}
            for tick<minimum {step(0,0)}
            if a.ss.no!=0 || d.ss.no!=0 || !a.ctrl() || !d.ctrl() {t.Fatal("follow before recovery")}
            for i:=0;i<4;i++ {step(back,0)}
            step(0,0);step(0,0);step(IB_X,0)
            minimum+=65
        }
        if mode=="busy" {
            for tick<403 {step(0,0)}
            if d.facing!= -a.facing {t.Fatal("unexpected facing")}
            for _,key:=range []InputBits{IB_PD,IB_PD|back,back,IB_A} {step(key,key)}
        }
    case "x":
        step(IB_X,0)
        finish,err:=strconv.Atoi(os.Getenv("Q92GUARD"))
        if err!=nil || finish<213 || finish>216 {t.Fatal("invalid motion window")}
        for tick<finish-3 {step(0,0)}
        special(IB_A)
    default: t.Fatal("unexpected case")
    }
    for tick<720 {
        step(0,0)
        if tick>=minimum && a.ss.no==0 && d.ss.no==0 && a.ctrl() && d.ctrl() && a.ss.time>=4 && d.ss.time>=4 {
            return
        }
    }
    t.Fatal("incomplete recovery")
'''

INIT = r'''
    raw,err:=os.ReadFile("chars/zero/Zero2k0.cmd")
    if err!=nil {t.Fatal(err)}
    // Resolve the private command name from the verified CMD.
    name:=strings.Split(strings.Split(string(raw),"\n")[283],"\"")[1]
    if len(a.cmd[a.playerNo].Get(name))!=2 || len(d.cmd[d.playerNo].Get("hado_a"))==0 {
        t.Fatal("unexpected command table")
    }
'''

DETAILS = '''
    motions:=a.cmd[a.playerNo].Get(name)
    fmt.Printf(" motion=%t/%d/%d/%t/%d",a.commandByName(name),motions[0].curbuftime,motions[1].curbuftime,d.commandByName("hado_a"),a.cnsvar[2])
    fmt.Printf(" frozen=%t/%t",a.pauseBool,d.pauseBool)
    for _,h:=range sys.charList.runOrder {
        if h.helperIndex>0 {
            fmt.Printf(" hf%d=%t/%t/%d/%d/%d",h.id,h.pauseBool,h.cmd!=nil,h.prevPauseMovetime,h.pauseMovetime,h.superMovetime)
        }
    }
    projs,stopped:=0,0
    for _,list:=range sys.projs {
        for _,pr:=range list {
            if pr.id>=0 {
                projs++
                if pr.pauseStatus() {stopped++}
            }
        }
    }
    fmt.Printf(" proj=%d/%d",projs,stopped)
'''


def source(engine, observe):
    code = zero.source(engine, observe)
    for before, after in [
        ('"strconv"', '"strconv"\n "strings"'),
        ('cues := ""', INIT + 'cues := ""'),
        (zero.ACTION, ACTION),
        ('fmt.Printf(" pred=', DETAILS + 'fmt.Printf(" pred='),
    ]:
        if code.count(before) != 1:
            raise ValueError('Unexpected Q98 harness')
        code = code.replace(before, after)
    return code + PROJECTILE


def build(out, engine, archives, observe=True):
    with patch.object(BASE, 'probe_source', lambda flag: source(engine, flag)):
        BASE.build(out, engine, archives, observe)

# Invoked in its own process, without loading a character, archive or animation.
PROJECTILE = r'''
func TestQ105Projectile(t *testing.T) {
    sys.stage=&Stage{localscl:1}
    sys.chars[0]=[]*Char{{}}
    sys.xmin,sys.xmax=-160,160
    for _,allowance:=range []int32{0,1,-1,-2} {
        for _,hit:=range []int32{0,1,2} {
            p:=Projectile{
                id:1,playerno:0,localscl:1,status:ProjActive,stagebound:160,edgebound:40,
                facing:1,velocity:[3]float32{1,0,0},velmul:[3]float32{1,1,1},
                removetime:20,curmisstime:8,pausemovetime:allowance,hitpause:hit,
            }
            for step,live:=range []int32{2,1,0,0,0,0} {
                sys.oldTickCount=step-1
                sys.tickCount=step
                sys.tickCountF=float32(step)
                sys.nextAddTime=1
                sys.pausetime=live
                if !sys.tickFrame() || !sys.tickNextFrame() {t.Fatal("expected a full logical tick")}
                blocked:=p.pauseStatus()
                p.update()
                if p.pauseBool!=blocked || p.status!=ProjActive {t.Fatal("unexpected projectile state")}
                p.tick()
                fmt.Printf("Q105 P %d %d %d %d %t %d %d %d %d %d %g %t\n",allowance,hit,step,live,blocked,p.time,p.removetime,p.curmisstime,p.pausemovetime,p.hitpause,p.pos[0],p.freezeflag)
            }
        }
    }
}
'''

# (mode, gap, final key tick or "none", actual 1500 entry, total frames).
# The native command window is deliberately tested on both sides of t215.
CASES = (
    ('alias', 70, 'none', 212, 525), ('alias', 125, 'none', 212, 320),
    ('follow', 70, 'none', 212, 590), ('follow', 125, 'none', 212, 385),
    ('busy', 70, 'none', 212, 525),
    ('x', 40, '213', 213, 526), ('x', 70, '213', 213, 526),
    ('x', 125, '213', 213, 320), ('x', 70, '215', 215, 528),
    ('x', 70, '216', 223, 536), ('x', 125, '216', 219, 320),
)
DIGEST = '9ce361792f8ef490273bf75154f31e065f17b5a26afd92aa2feb830527d99455'


def inputs(seat, mode, gap, finish):
    back = 4 if seat == 0 else 8
    keys = {209: (128, 0)} if mode == 'x' else {}
    for i, key in enumerate((2, 2 | back, back, 32 if mode == 'alias' else 16)):
        keys[finish - 3 + i] = key, 0
        if mode == 'busy':
            keys[403 + i] = key, key
    if mode == 'follow':
        start = 525 if gap == 70 else 320
        for i in range(4):
            keys[start + i] = back, 0
        keys[start + 6] = 128, 0
    return {t: f'{a}/{d}' for t, (a, d) in keys.items()}


def verify(path, seat, mode, gap, tag, entry, length):
    lines = path.read_bytes().splitlines()
    raw = [line for line in lines if line.startswith(b'Q80 ')]
    if len(raw) != length or lines[-1] != b'PASS':
        raise ValueError(f'Incomplete native trace {path.name}')
    rows = []
    finish = int(tag) if mode == 'x' else 212
    keys = inputs(seat, mode, gap, finish)
    hit = gap != 125
    # State 1406 requests a pause starting on the first even GameTime.
    release = entry + 192
    start = release + (release % 2)
    requests = set(range(start, start + 24, 4)) if hit else set()
    calls = 0
    allowance = 99999999
    for t, line in enumerate(raw):
        prefix = f'{path.name} t{t}'
        if not line.startswith(f'Q80 {t} r=1 t={t} '.encode()):
            raise ValueError(f'{prefix} discontinuous trace')
        row = dict(v.split('=', 1) for v in line.decode().split()[2:])
        if row['input'] != keys.get(t, '0/0') or row['bonus'].split('/')[2] != '0':
            raise ValueError(f'{prefix} physical input or AI mismatch')
        calls += int(row['calls'])
        if (int(row['seed']) != pow(16807, calls, 2147483647) or
                int(row['game']) != t or int(row['match']) != t+1):
            raise ValueError(f'{prefix} wrong RNG or clock')
        end = 406 if mode == 'busy' and t >= 406 else finish
        buffer = 10 - (t-end) if end <= t < end+10 else 0
        ab, bb = (0, buffer) if mode == 'alias' else (buffer, 0)
        hado = mode == 'busy' and t == 406
        if row['motion'] != f'{str(bool(buffer)).lower()}/{ab}/{bb}/{str(hado).lower()}/0':
            raise ValueError(f'{prefix} command visibility {row["motion"]}')
        gp = row['gp'].split('/')
        live = 2 if t-1 in requests else 1 if t-2 in requests else 0
        if (int(gp[1]) != live or (int(gp[2]) < 0) != (t in requests) or
                gp[-2:] != ['0', '0'] or row['proj'] != '0/0' or
                row['frozen'] != ('true/true' if live else 'false/false')):
            raise ValueError(f'{prefix} unexpected actor eligibility')
        if live and (row['calls'] != '0' or any(row[k] != rows[-1][k] for k in
                      ('A', 'D', 'clockA', 'clockD', 'life', 'seed', 'pow'))):
            raise ValueError(f'{prefix} unexpected progress in global pause')
        before = allowance
        allowance -= int(live > 0)
        if t and (row['h58'] != f'8000/8000/{t}/8500' or
                  row['hf58'] != f'false/true/{before}/{allowance}/99999999'):
            raise ValueError(f'{prefix} meter clock or movement allowance')
        rows.append(row)
    if (not rows[entry]['A'].startswith('1500/1/1500/') or
            any(row['A'].startswith('1500/') for row in rows[:entry]) or
            not all(rows[-1][k].startswith('0/') and rows[-1][k].split('/')[3] == 'true'
                    for k in ('A', 'D'))):
        raise ValueError(f'{path.name} entry or return to neutral')
    if mode == 'x':
        if not rows[209]['A'].startswith('205/' if gap == 40 else '200/'):
            raise ValueError(f'{path.name} wrong opening normal')
        if hit and (rows[212]['contact'], rows[212]['shake'], rows[213]['life']) != ('1', '1', '1500/1144'):
            raise ValueError(f'{path.name} wrong normal impact')
        if tag == '216' and not rows[216]['A'].startswith('200/' if hit else '220/'):
            raise ValueError(f'{path.name} late input took wrong route')
    if hit:
        thrown = rows[entry+40]
        if (not thrown['A'].startswith('1501/0/1500/') or not thrown['D'].startswith('1502/0/') or
                thrown['A'].split('/')[10] != '19' or thrown['shake'] != '0' or thrown['pause'] != '0/0' or
                not rows[release]['D'].startswith('1406/1/5052/') or
                not rows[release+46]['D'].startswith('5100/1/') or
                rows[entry+142]['life'] != ('1500/923' if mode == 'x' else '1500/979')):
            raise ValueError(f'{path.name} throw impact, payment or landing')
    if mode == 'follow':
        at = 525 if hit else 320
        if not rows[at]['A'].startswith('20/') or not rows[at+6]['A'].startswith('200/'):
            raise ValueError(f'{path.name} missing follow-up walk or light punch')
    return raw, calls


def verify_frozen(profile, traces, q98):
    digest = sha256()
    for seat in (0, 1):
        for gap, length in ((70, 525), (125, 320)):
            follow = traces[f'zero-{seat}-follow-{gap}-none.log']
            # Keep every old field, including the physical buttons. The new
            # observations form one contiguous section before pred/snd.
            raw = b''.join(line.split(b' motion=', 1)[0] + b' pred=' +
                           line.split(b' pred=', 1)[1] + b'\n' for line in follow[:length])
            if q98:
                old = q98 / profile / f'zero-{seat}-probe-{gap}-none.log'
                if raw != zero.parse(old, seat, gap)[1]:
                    raise ValueError(f'{old.name} no longer matches follow prefix')
            digest.update(raw)
    if digest.hexdigest() != zero.DIGEST:
        raise ValueError('Frozen Q98 fields changed')


def projectile(out, verify_only):
    path = out / 'projectile.log'
    if not verify_only:
        with path.open('xb') as log:
            subprocess.run([str(out / 'Q92Native.test'), '-test.run', '^TestQ105Projectile$', '-test.v'],
                           cwd=out, stdout=log, stderr=subprocess.STDOUT, check=True)
    lines = path.read_bytes().splitlines()
    raw = [line for line in lines if line.startswith(b'Q105 P ')]
    digest = sha256(b''.join(line+b'\n' for line in raw)).hexdigest()
    if len(raw) != 72 or lines[-1] != b'PASS' or digest != (
            'e5c2882b7379ffacc5ea72fb847ef94a157e4b1e21276a65e48c2d815262da3a'):
        raise ValueError('Independent native projectile clocks changed')
    print('projectile', len(raw), 'steps', digest, flush=True)


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('--engine', type=Path)
    parser.add_argument('--archives', type=Path)
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--q98', type=Path, help='Also compare the four old direct logs per profile')
    parser.add_argument('--verify', action='store_true')
    args = parser.parse_args()
    out = args.out.resolve()
    if out.is_relative_to(HERE.parents[2]):
        parser.error('Use private output outside the repository')
    if not args.verify:
        if not args.engine or not args.archives:
            parser.error('A native run requires --engine and --archives')
        if any(out.is_relative_to(base.resolve()) for base in
               (args.engine, args.archives, args.q98) if base):
            parser.error('Use a fresh output directory outside all inputs')
        os.environ['GOMAXPROCS'] = '1'
        os.environ['GOFLAGS'] = (os.environ.get('GOFLAGS', '') + ' -p=1').strip()
        build(out, args.engine.resolve(), args.archives.resolve())
    projectile(out, args.verify)
    for profile in ('full', 'noextra'):
        traces = {}
        calls = 0
        for seat in (0, 1):
            for mode, gap, tag, entry, length in CASES:
                path = out / profile / f'zero-{seat}-{mode}-{gap}-{tag}.log'
                if not args.verify:
                    BASE.launch(out, profile, 'zero', seat, mode, gap, tag)
                traces[path.name], count = verify(path, seat, mode, gap, tag, entry, length)
                calls += count
        verify_frozen(profile, traces, args.q98)
        digest = sha256()
        for name in sorted(traces):
            for line in traces[name]:
                digest.update(line+b'\n')
        print(profile, len(traces), 'cases', sum(map(len, traces.values())), 'ticks',
              calls, 'draws', digest.hexdigest(), 'Q98', zero.DIGEST, flush=True)
        if digest.hexdigest() != DIGEST:
            raise ValueError(f'{profile} native projection changed')


if __name__ == '__main__':
    main()
