"""Record real button sequences after a parent-bound Helper's retirement."""
from argparse import ArgumentParser
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys

HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Q137'))
from native_fall import build,observe,require


def customize(out,code):
    code=observe(out,code)
    # Observe only evaluated controller requests, without a second trigger/operand read.
    bytecode=out/'src/bytecode.go'
    text=bytecode.read_text()
    for anchor,extra in (
        ('crun.aimg.setup(crun)',r'fmt.Printf("REQUEST %d %d/afterimage/%d\n",q133Tick,crun.playerNo,crun.aimg.time)'),
        ('if crun.controller >= 0 && sys.inputRemap[crun.controller] < len(sys.ffbparams) {',
         r'fmt.Printf("REQUEST %d %d/forcefeedback/%d\n",q133Tick,crun.playerNo,time)')):
        require(text.count(anchor)==1,'native request observer')
        text=text.replace(anchor,extra+'\n\t'+anchor)
    bytecode.write_text(text)
    start=code.index('    last:=400')
    end=code.index('var q127Sounds', start)
    code=code[:start]+r'''    one,two:=os.Getenv("AFTER_A"),os.Getenv("AFTER_D")
    if len(one)!=len(two) || len(one)<386 {t.Fatal("incomplete physical keys")}
    key:=func(ch byte, f,b InputBits) InputBits {
        switch ch {
            case '.': return 0
            case 'F': return f
            case 'B': return b
            case 'X': return IB_X
        }
        t.Fatal("unknown key")
        return 0
    }
    for tick<len(one) {
        ka,kd:=key(one[tick],forward,back),key(two[tick],back,forward)
        switch {
        case tick==184 || tick==turn: ka=forward
        case tick>184 && tick<turn: ka=back
        case tick>turn && tick<=turn+held: ka=IB_X
        }
        step(ka,kd)
    }
}
'''+code[end:]
    marker='        tick++'
    require(code.count(marker)==1,'unknown clock')
    return code.replace(marker,r'''        fmt.Printf("LEDGER %d",tick)
        for _,c:=range []*Char{a,d} {
            target,by:=int32(-1),int32(-1)
            if len(c.targets)>0 {target=c.targets[0]}
            if len(c.ghv.targetedBy)>0 {by=c.ghv.targetedBy[0][0]}
            fmt.Printf(" %d/%d/%d/%d/%t/%t/%d/%d/%d/%d/%d/%d/%d/%d/%d/%d/%d",
                c.moveHit(),c.moveContact(),c.moveGuarded(),c.moveCountered(),c.inguarddist,c.ghv.guarded,
                len(c.targets),target,len(c.ghv.targetedBy),by,c.ghv.damage,c.ghv.hitcount,c.ghv.hitshaketime,
                c.ghv.hittime,c.ss.stateType,c.ss.moveType,c.sysVarGet(1).ToI())
        }
        fmt.Println()
        tick++''')


def sample(out,defs,name,seat,events,turn=197,held=1,total=600):
    keys=[['.']*total for _ in range(2)]
    for role,t,n,button in events:
        require(t>=turn+held+1 and t+n<=total and keys[role][t:t+n]==['.']*n,'overlapping input')
        keys[role][t:t+n]=[button]*n
    env=dict(os.environ,SUBJECT=defs[0],CONTROL=defs[1],SLOT='1',SEAT=str(seat),GAP='120',
             TURN=str(turn),POWER='1000',HOLD=str(held),NOEXTRA='0',AFTER_A=''.join(keys[0]),AFTER_D=''.join(keys[1]))
    path=out/f'{name}-{seat}.log'
    with path.open('xb') as stream:
        subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],cwd=out,
                       stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
    return path

# Role 0 is the parent. Each tuple gives a physical press, never a state.
# No engine outcome is fed back to the input plan.
def routes():
    close=[(0,386,44,'F'),(1,386,59,'F')]
    wide=[(0,386,51,'F'),(1,386,52,'F')]
    return {
        'lead':close+[(0,474,1,'X'),(1,515,8,'F'),(1,565,1,'X')],
        'reply':wide+[(1,474,1,'X'),(1,510,10,'F'),(0,562,1,'X')],
        'repeat':wide+[(1,474,1,'X'),(1,510,8,'F'),(1,562,1,'X')],
        'whiff':wide+[(0,474,1,'X'),(1,525,1,'X')],
        'counter':wide+[(1,474,1,'X'),(0,476,1,'X'),(1,510,10,'F'),(0,562,1,'X')],
        'guard':close+[(0,474,1,'X'),(1,475,14,'B')],
        'reverse':wide+[(1,474,1,'X'),(0,475,14,'B')],
        'trade':close+[(0,474,1,'X'),(1,476,1,'X')],
    }


def verify(out):
    digest=sha256()
    requests=sha256()
    for route in routes():
        for seat in (0,1):
            rows=(out/f'{route}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and sum(r.startswith(b'STEP ') for r in rows)==600 and
                    sum(r.startswith(b'LEDGER ') for r in rows)==600,'incomplete native session')
            for row in rows:
                if row.startswith(b"REQUEST "):requests.update(row+b"\n")
                if row.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',
                                   b'BANK ',b'OPERAND ',b'AUX ')):
                    digest.update(row+b'\n')
    print('native',digest.hexdigest(),'requests',requests.hexdigest())
    require(digest.hexdigest()=='799aff86ca9fad09cb9444cce1b33ac7a5ad246538058b7c7cb71272cb31fbf4','native session drift')
    require(requests.hexdigest()=='a6f55abf9721fd03cc0051d679a38b3c89ef33c33b6c293f7901c531d8bb1abb','request drift')


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('archives','engine','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    args=parser.parse_args()
    out=args.out.resolve()
    defs=build(args.engine,args.archives,out,customize)
    for route,events in routes().items():
        for seat in (0,1):
            sample(out,defs,route,seat,events)
    verify(out)
