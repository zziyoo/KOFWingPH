"""Private low-meter command selection, both seats, stock set at round start."""
from argparse import ArgumentParser
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/'Q169'))
from native_recast import build, observe, require


def observe_choice(out, code):
    code = observe(out, code)
    # Read the already evaluated ChangeState value without evaluating any
    # triggers again or modifying the input, state, RNG or character power.
    path = out/'src/bytecode.go'
    text = path.read_text()
    call = 'crun.changeState(v, a, ctrl, ffx)'
    require(text.count(call)==1, 'unexpected ChangeState implementation')
    path.write_text(text.replace(call, r'''if crun.minus == -1 {
        fmt.Printf("CHOICE %d %d/%d/%d\n", q133Tick, crun.id, v, crun.power)
    }
    '''+call))
    return code


def cases():
    repeat = [(0,480,1,'F'),(0,481,12,'B'),(0,493,1,'F'),(0,494,1,'X')]
    near = [(0,386,50,'F'),(1,431,62,'F')]+repeat
    reply = [(1,554,1,'X'),(1,583,10,'F'),(0,640,1,'X')]
    trade = near+[(1,519,8,'F')]+reply
    control = [(0,386,44,'F'),(1,386,42,'F')]+repeat
    return {
        'dry': (1000,repeat+[(0,533,50,'F'),(1,533,62,'F'),(0,640,1,'X')]),
        'strike': (1000,trade),
        'defend': (1000,near+[(1,495,14,'B'),(1,518,8,'F')]+reply),
        'outside': (1000,[(0,386,50,'F'),(1,432,61,'F')]+repeat+[(1,554,1,'X')]),
        'edge': (1999,trade),
        'short': (1999,control),
        'stock': (2000,control)
    }


def verify(out):
    digest = sha256()
    for name,(power,_) in cases().items():
        for seat in (0,1):
            rows = (out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==700
                for k in (b'STEP ',b'LEDGER ',b'FALL ',b'AUX ')), 'partial session')
            for tag in (b'ALLOC ',b'RETIRE '):
                require(sum(r.startswith(tag) for r in rows)==(2 if power==2000 else 1),'lifetime')
            for t,state,charge in [(198,2000,power),(494,2000 if power==2000 else 200,power-1000)]:
                require(f'CHOICE {t} {56+seat}/{state}/{charge}'.encode() in rows, 'source selection')
                aux, = [r for r in rows if r.startswith(f'AUX {t} '.encode())]
                require(aux.split()[3]==b'true/false/true', 'missing command or X')
            for row in rows:
                if row.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',
                                   b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',b'CHOICE ')):
                    digest.update(row+b'\n')
    print('native',digest.hexdigest())
    require(digest.hexdigest()=='72ec7b26bfc2fd4ee2bd92f46fb4c1890aa5637dfde04b07303516d7d80b01f0','native drift')


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('archives','engine','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    args=parser.parse_args()
    out=args.out.resolve()
    subject,peer=build(args.engine,args.archives,out,observe_choice)
    for name,(power,events) in cases().items():
        keys=[['.']*700 for _ in range(2)]
        for role,t,n,key in events:
            require(t>198 and t+n<=700 and keys[role][t:t+n]==['.']*n,'overlapping keys')
            keys[role][t:t+n]=[key]*n
        for seat in (0,1):
            env=dict(os.environ,SUBJECT=subject,CONTROL=peer,SLOT='1',SEAT=str(seat),GAP='120',
                     TURN='197',POWER=str(power),HOLD='1',NOEXTRA='0',
                     AFTER_A=''.join(keys[0]),AFTER_D=''.join(keys[1]))
            with (out/f'{name}-{seat}.log').open('xb') as stream:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],
                               cwd=out,stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
    verify(out)
