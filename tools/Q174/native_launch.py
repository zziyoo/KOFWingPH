"""Record release-X, owner HitDefs and the other root's actual fall in the pinned VM."""
from argparse import ArgumentParser
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q173'))
from native_release import build,instrument,require,walk,punch,edge

LENGTH=760
CASES={'launch':(538,3),'later':(549,5)}


def sample(out,code):
    code=instrument(out,code)
    marker='        tick++'
    require(code.count(marker)==1,'native action marker')
    return code.replace(marker,r'''        fmt.Printf("LIFT %d %d/%d/%d/%d/%t/%t/%d/%d/%d/%d/%d/%d/%08x/%08x/%08x %d/%d/%d/%d/%g/%g/%g/%g/%d/%d\n",
            tick,a.ghv.hitshaketime,a.ghv.hittime,a.ghv.fall_time,a.ghv.fallcount,a.ghv.fallflag,a.canRecover(),
            a.ghv.down_recovertime,a.sysVarGet(1).ToI(),a.hitby[0].time,a.hitby[0].flag,a.hitby[1].time,a.hitby[1].flag,
            math.Float32bits(a.ghv.yaccel),math.Float32bits(a.ghv.xvel),math.Float32bits(a.ghv.yvel),
            d.hitdef.hitdamage,d.hitdef.hitgetpower,d.hitdef.hitgivepower,d.hitdef.priority,
            d.attackMul[0],a.finalDefense,d.widthPlayer[0],a.widthPlayer[0],a.ghv.animtype,a.ghv._type)
        tick++''')


def verify(out):
    h=sha256()
    for name,(press,_) in CASES.items():
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==LENGTH
                    for k in (b'STEP ',b'FALL ',b'LEDGER ',b'LIFT ')),'missing root sample')
            require(f'READ {press} {57-seat}/fwd_x'.encode() in rows,'missing actual directional X')
            for r in rows:
                if r.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',b'LIFT ',
                                 b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',
                                 b'CHOICE ',b'BODY ',b'AIR ',b'PUSH ',b'BRAKE ',b'NEG ',b'ENTER ',b'READ ',b'BUFFER ')):
                    h.update(r+b'\n')
    require(h.hexdigest()=='cc408044aab7241c6cfd8d7904ed7b54777efeed04657b999277cfce3f724b7c','native evidence drift')
    print('native',h.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    subject,peer=build(a.engine,a.archives,out,sample)
    for name,(press,steps) in CASES.items():
        keys=[['.']*LENGTH for _ in range(2)]
        before=[walk(386,54),walk(428,65,1),walk(480,1),walk(481,12,key='B'),walk(493,1),punch(494)]
        for role,t,n,key in before+edge(press,steps,0,1):
            require(keys[role][t:t+n]==['.']*n,'overlapping keys')
            keys[role][t:t+n]=[key]*n
        for seat in (0,1):
            env=dict(os.environ,SUBJECT=subject,CONTROL=peer,SLOT='1',SEAT=str(seat),GAP='120',
                     TURN='197',POWER='1000',HOLD='1',NOEXTRA='0',
                     AFTER_A=''.join(keys[0]),AFTER_D=''.join(keys[1]))
            with (out/f'{name}-{seat}.log').open('xb') as f:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],cwd=out,
                               stdout=f,stderr=subprocess.STDOUT,check=True,env=env)
    verify(out)
