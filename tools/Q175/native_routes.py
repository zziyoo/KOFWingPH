"""Real opening and physical keys. Raw observations stay in a private folder."""
from argparse import ArgumentParser
from pathlib import Path
from hashlib import sha256
import os
import sys
import subprocess

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q174'))
from native_launch import build,sample,require,walk,punch,edge


def observe(out,code):
    code=sample(out,code)
    path=out/'src/char.go'
    text=path.read_text()
    for phase,site in [('PRE','// Run state -3'),('RUN','// Run current state'),('POST','// Guarding instructions')]:
        require(text.count(site)==1,'unknown action phase')
        text=text.replace(site,site+'\n        if q133Tick>=520 && c.id<=57 {fmt.Printf("'+phase+
                          ' %d %d/%d/%d/%d/%d/%t\\n",q133Tick,c.id,c.ss.no,c.ss.prevno,c.ss.time,c.animNo,c.ctrl())}')
    path.write_text(text)
    marker="case 'X': return IB_X"
    require(code.count(marker)==1,'physical mapping')
    return code.replace(marker,marker+"\n            case 'C': return b | IB_PD")


def run(out,defs,name,seat,n=0,guard='',hold=0,extra=(),length=940,press=590):
    keys=[['.']*length for _ in range(2)]
    plan=[walk(386,54),walk(428,65,1),walk(480,1),walk(481,12,key='B'),walk(493,1),punch(494)]
    if n:
        plan.append(walk(535,n,1,'B'))
    if guard:
        plan.append(walk(press+1,hold,0,guard))
    for role,t,count,key in plan+edge(press,3,0,1)+list(extra):
        require(keys[role][t:t+count]==['.']*count,'overlapping keys')
        keys[role][t:t+count]=[key]*count
    env=dict(os.environ,SUBJECT=defs[0],CONTROL=defs[1],SLOT='1',SEAT=str(seat),GAP='120',
             TURN='197',POWER='1000',HOLD='1',NOEXTRA='0',AFTER_A=''.join(keys[0]),AFTER_D=''.join(keys[1]))
    with (out/f'{name}-{seat}.log').open('xb') as f:
        subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],cwd=out,
                       stdout=f,stderr=subprocess.STDOUT,check=True,env=env)

# Retreat steps, initial guard and subsequent approach lengths (Kyo, Krizalid).
CASES={
    'both': (0,'',33,31),
    'second': (13,'',35,33),
    'late': (28,'',42,40),
    'outside': (32,'',7,0),
    'stand': (0,'B',4,0),
    'cover': (18,'B',10,0),
    'low': (28,'C',6,0),
    'near': (0,'C',0,0),
    'raise': (0,'C',4,0),
}


def play(out,defs,name,seat):
    n,key,k,d=CASES[name]
    more=[punch(835),punch(888,1)]
    if k:
        more.append(walk(835-k,k))
    if d:
        more.append(walk(834-d,d,1))
    hold=40
    if key=='C':
        hold=11 if name=='raise' else 22
        more.append(walk(591+hold,29 if name=='raise' else 5,0,'B'))
    run(out,defs,name,seat,n,key,hold,more)


def verify(out):
    digest=sha256()
    for name in CASES:
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==940
                    for k in (b'STEP ',b'FALL ',b'LEDGER ',b'LIFT ')),'missing full native run')
            require(f'READ 590 {57-seat}/fwd_x'.encode() in rows,'unobserved fwd_x')
            for r in rows:
                if r.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',b'LIFT ',
                                 b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',
                                 b'CHOICE ',b'BODY ',b'AIR ',b'PUSH ',b'BRAKE ',b'NEG ',b'ENTER ',b'READ ',
                                 b'BUFFER ',b'PRE ',b'RUN ',b'POST ')):
                    digest.update(r+b'\n')

    require(digest.hexdigest()=='1f12fae824d13663b51dc66038353fb5ced21ce4af50213eaf1a915cc3f3822e','native drift')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,observe)
    for name in CASES:
        for seat in (0,1):
            play(out,defs,name,seat)
    verify(out)
