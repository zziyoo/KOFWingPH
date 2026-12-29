"""Observe continuous standing selections after the paid Helper in the pinned engine."""
from argparse import ArgumentParser
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q171'))
from native_close import build,observe,require,PLANS


def walk(t,n,role=0,key='F'):
    return role,t,n,key


def punch(t,role=0):
    return role,t,1,'X'


def block(t,role=1):
    return role,t+1,14,'B'


# Only human input, independent of the C# sampler. The last column is checked
# after completion. It never enters the engine.
ROUTES={
    'nearfar':('inside',[walk(525,3),punch(560),walk(590,13,1),punch(635)],(205,200,205)),
    'farnear':('outside',[walk(527,10,1),punch(560),punch(635)],(200,205,200)),
    'twoblocks':('guard',[walk(525,3),punch(560),block(560),walk(599,16),punch(635)],(205,200,205)),
    'evade':('inside',[walk(525,6,key='B'),punch(560),walk(590,15,1),punch(635),punch(672)],(205,200,205,200)),
    'press':('outside',[walk(525,11),walk(525,10,1),punch(560),block(560),punch(635)],(200,205,200)),
    'answer':('inside',[punch(554,1),walk(589,9),walk(589,5,1),punch(635)],(205,200,200)),
    'reverse':('outside',[walk(527,10,1),punch(560),punch(632,1),block(632,0)],(200,205,200)),
    'recover':('miss',[walk(521,14,1),punch(558),walk(590,4,1,'B'),punch(630)],(200,205,200)),
    'charged':('pressed',[punch(560),walk(590,10,1),punch(635)],(205,200,205))
}


def verify(out):
    digest=sha256()
    for name,(_,_,choices) in ROUTES.items():
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(line.startswith(tag) for line in rows)==700 for tag in
                    (b'STEP ',b'LEDGER ',b'FALL ',b'AUX ')),'incomplete native session')
            require(all(sum(line.startswith(tag) for line in rows)==1 for tag in
                    (b'ALLOC ',b'RETIRE ')),'unexpected child lifetime')
            actual=tuple(int(line.split()[2].split(b'/')[1]) for line in rows if line.startswith(b'CHOICE '))
            require(actual==(2000,*choices),f'{name} seat {seat} selection {actual}')
            for line in rows:
                if line.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',
                                    b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',
                                    b'CHOICE ',b'BODY ',b'AIR ',b'PUSH ')):
                    digest.update(line+b'\n')
    require(digest.hexdigest()=='1f6e57e3840a6442dda6c74ed3d27e66602cddc1d315d129690f90d5de360a88',
            'native selection evidence drift')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('archives','engine','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    args=parser.parse_args()
    out=args.out.resolve()
    subject,peer=build(args.engine,args.archives,out,observe)
    for name,(start,extra,_) in ROUTES.items():
        a,b,stop,power,guard,_=PLANS[start]
        keys=[['.']*700 for _ in range(2)]
        before=[walk(386,a),walk(stop-b,b,1),walk(480,1),walk(481,12,key='B'),walk(493,1),punch(494)]
        for role,t,n,key in before+([block(494)] if guard else [])+extra:
            require(keys[role][t:t+n]==['.']*n,'overlapping keys')
            keys[role][t:t+n]=[key]*n
        for seat in (0,1):
            env=dict(os.environ,SUBJECT=subject,CONTROL=peer,SLOT='1',SEAT=str(seat),GAP='120',
                     TURN='197',POWER=str(power),HOLD='1',NOEXTRA='0',
                     AFTER_A=''.join(keys[0]),AFTER_D=''.join(keys[1]))
            with (out/f'{name}-{seat}.log').open('xb') as stream:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],
                               cwd=out,stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
    verify(out)
