"""Physical guard input changes in the pinned VM, with private outputs only."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q177'))
from native_low import build, sample, play, require, walk, punch


def observe(out,code):
    code=sample(out,code)
    path=out/'src/char.go'
    source=path.read_text()
    marker='for _,name:=range []string{"x","Orochinagi","fwd_x","back_x"}'
    require(source.count(marker)==1,'negative input observation site')
    site=source.rindex('if c.id<=57 && c.cmd!=nil',0,source.index(marker))
    path.write_text(source[:site]+r'''if q133Tick>=590 && q133Tick<640 && c.id<=57 {
            fmt.Printf("KEYS %d %d/%t/%t/%t/%t\n",q133Tick,c.id,
                c.commandByName("holdback"),c.commandByName("holddown"),
                c.commandByName("BB"),c.commandByName("x"))
        }
        '''+source[site:])
    return code


# Both directions are initially held. Subsequent segments are half-open.
# C = down-back, D = down, B = back, . = no direction.
CASES={
    'keep-down':[(598,621,'D')],
    'keep-back':[(598,608,'B')],
    'shake-toggle':[(598,603,'B'),(603,609,'C')],
    'slide-toggle':[(598,605,'B'),(605,621,'C')],
    'switch':[(598,604,'B'),(604,621,'D')],
    'slide-down':[(605,609,'D')],
    'slide-back':[(605,609,'B')],
    'renew':[(594,607,'.'),(607,621,'C')],
    'renew-back':[(594,608,'D'),(608,621,'C')],
    'at-return':[(603,610,'B'),(610,621,'C')],
    'off-return':[(598,605,'B'),(605,610,'C')],
    'brake':[(598,611,'B')],
    'retreat':[(598,615,'B')],
    'long-retreat':[(605,619,'B')],
    'short':[(596,600,'D'),(600,607,'C')],
}
CONTROLS={'locked':[(609,610,'X')], 'cancel':[(610,611,'X')]}


def probe(out,defs):
    for name,segments in (CASES|CONTROLS).items():
        steps=15+max(0,segments[-1][1]-611) if segments[-1][2]=='B' else 15
        rest=[walk(589,1,1,'D'),walk(645,steps),punch(680),punch(735,1)]
        rest.extend(walk(start,end-start,key=key) for start,end,key in segments if key!='.')
        for seat in (0,1):
            play(out,defs,name,seat,segments[0][0]-591,rest=rest)


def verify(out):
    require(sha256((out/'data/system.zss').read_bytes()).hexdigest()==
            '50c1264c0cf5f4e0fb86860b5fef9c3e60c614de0004e7cdc701557d294d56a5','reversal code drift')
    digest=sha256()
    for name in CASES|CONTROLS:
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==940
                    for k in (b'STEP ',b'FALL ',b'LEDGER ',b'LIFT ')),'incomplete native run')
            require(f'ORDER 592 touch/{57-seat}/{56+seat}/3/2'.encode() in rows,'expected crouching block')
            require(sum(r.startswith(b'KEYS ') for r in rows)==100,'missing input sample')
            if name in CONTROLS:
                tick=CONTROLS[name][0][0]
                require(f'READ {tick} {56+seat}/x'.encode() in rows and
                        f'POST 610 {56+seat}/140/130/0/140/true'.encode() in rows,'guard end timing')
                post=rows.index(f'POST 610 {56+seat}/140/130/0/140/true'.encode())
                end=next(i for i,r in enumerate(rows) if r.startswith(f'EXIT 610 {56+seat}/'.encode()))
                chosen=f'CHOICE 610 {56+seat}/200/23'.encode()
                require((chosen in rows[post+1:end])==(name=='cancel') and
                        (f'READ 610 {56+seat}/x'.encode() in rows[post+1:end])==(name=='cancel'),
                        'wrong command order at reversal')
                state='200/140/0/200' if name=='cancel' else '140/130/0/140'
                require(any(r.startswith(f'EXIT 610 {56+seat}/{state}/'.encode()) for r in rows)
                        and not any(r.startswith(b'ORDER ') and 594<=int(r.split()[1])<680 for r in rows),
                        'different late X control')
            for r in rows:
                if r.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',b'LIFT ',
                                 b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',
                                 b'CHOICE ',b'BODY ',b'AIR ',b'PUSH ',b'BRAKE ',b'NEG ',b'ENTER ',b'READ ',
                                 b'BUFFER ',b'PRE ',b'RUN ',b'POST ',b'EXIT ',b'LOW ',b'KEYS ')):
                    digest.update(r+b'\n')
    require(digest.hexdigest()=='aacf8c886d5f0d4bbe4690538dbc99e283d079c9251d129800ea9a9251676db7','observation drift')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,observe)
    probe(out,defs)
    verify(out)
