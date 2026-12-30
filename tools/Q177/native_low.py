"""Observe a physical crouching X on the two different source owners."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import os
import subprocess
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q176'))
from native_exit import build,observe_exit,require,walk,punch


def sample(out,code):
    code=observe_exit(out,code)
    read=out/'src/bytecode.go'
    src=read.read_text()
    marker='case "x", "fwd_x", "back_x", "Orochinagi":'
    require(src.count(marker)==1,'command observer drift')
    read.write_text(src.replace(marker,marker[:-1]+', "holddown":'))
    marker="case 'D': return IB_PD"
    require(code.count(marker)==1,'down key')
    code=code.replace(marker,marker+"\n            case 'P': return IB_PD | IB_X")
    marker='        tick++'
    require(code.count(marker)==1,'action clock')
    return code.replace(marker,r'''        if tick >= 570 {
            h:=d.hitdef
            fmt.Printf("LOW %d %d/%d/%d/%d/%d/%d/%d/%d/%d/%08x/%g/%g/%d/%d/%d/%d/%d\n",
                tick,h.guardflag,h.guarddamage,h.guardgetpower,h.guardgivepower,
                h.guard_pausetime[0],h.guard_pausetime[1],h.guard_hittime,h.guard_slidetime,h.guard_ctrltime,
                math.Float32bits(h.guard_velocity[0]),h.sparkxy[0],h.sparkxy[1],h.guard_sparkno,h.sparkno,
                h.ground_hittime,h.ground_slidetime,h.ground_type)
        }
        tick++''')


def play(out,defs,name,seat,guard=0,dist=0,first='P',rest=(),*,compressed=False,opening=None,power=1000):
    keys=[['.']*940 for _ in range(2)]
    plan=list(opening) if opening is not None else [
        walk(386,54),walk(428,65,1),walk(480,1),walk(481,12,key='B'),walk(493,1),punch(494),
        walk(590,1,1,first)]
    if guard:
        plan.append(walk(591,guard,0,'C'))
    if dist:
        plan.append(walk(535,dist,1,'B'))
    for role,t,count,key in plan+list(rest):
        require(keys[role][t:t+count]==['.']*count,'overlapping keys')
        keys[role][t:t+count]=[key]*count
    env=dict(os.environ,SUBJECT=defs[0],CONTROL=defs[1],SLOT='1',SEAT=str(seat),GAP='120',
             TURN='197',POWER=str(power),HOLD='1',NOEXTRA='0',AFTER_A=''.join(keys[0]),AFTER_D=''.join(keys[1]))
    command=[str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v']
    path=out/f'{name}-{seat}.log'
    if compressed:
        import gzip
        run=subprocess.run(command,cwd=out,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,env=env)
        with gzip.open(path.with_suffix('.log.gz'),'xb') as log:
            log.write(run.stdout)
        run.check_returncode()
    else:
        with path.open('xb') as log:
            subprocess.run(command,cwd=out,stdout=log,stderr=subprocess.STDOUT,check=True,env=env)


# Number of held down-back ticks, and initial retreat on the attacking side.
CASES={'shake':(7,0),'edge':(12,0),'first':(13,0),'slide':(16,0),'held':(30,0),
       'reach':(7,8),'hit':(0,0),'outside':(0,8)}


def verify(out):
    digest=sha256()
    for name,(guard,dist) in CASES.items():
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==940
                    for k in (b'STEP ',b'FALL ',b'LEDGER ',b'LIFT ')),'incomplete native run')
            for token in ('x','holddown'):
                require(f'READ 590 {57-seat}/{token}'.encode() in rows,'unobserved command')
            require(any(r.startswith(f'ENTER 590 {57-seat}/400/10/0/'.encode()) for r in rows),'wrong selection')
            if guard:
                require(f'ORDER 592 touch/{57-seat}/{56+seat}/3/2'.encode() in rows,'no actual crouching block')
            for r in rows:
                if r.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',b'LIFT ',
                                 b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',
                                 b'CHOICE ',b'BODY ',b'AIR ',b'PUSH ',b'BRAKE ',b'NEG ',b'ENTER ',b'READ ',
                                 b'BUFFER ',b'PRE ',b'RUN ',b'POST ',b'EXIT ',b'LOW ')):
                    digest.update(r+b'\n')
    require(digest.hexdigest()=='4217c9f35e8006e8684a354adb8c512c469cfe1dd1a187547070e17965c71ef1','native drift')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,sample)
    for seat in (0,1):
        for name,button in [('stand','X'),('chord','P')]:
            play(out,defs,name,seat,7,first=button)
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            state=200 if button=='X' else 10
            require(b'PASS' in rows and any(r.startswith(f'EXIT 590 {57-seat}/{state}/'.encode()) for r in rows)
                    and not any(r.startswith(b'ORDER ') and int(r.split()[1])>=590 for r in rows),
                    'standing or simultaneous key control changed')
        for name,(guard,dist) in CASES.items():
            follow=15+(dist if guard else 0)
            play(out,defs,name,seat,guard,dist,rest=[walk(589,1,1,'D'),walk(645,follow),punch(680),punch(735,1)])
    verify(out)
