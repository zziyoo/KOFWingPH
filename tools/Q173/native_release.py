"""Observe the physical X edge, native braking, negative pass and buffered entry."""
from argparse import ArgumentParser
from pathlib import Path
from hashlib import sha256
import os
import subprocess
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q172'))
from native_reselect import build,observe,require,walk,punch,block


def instrument(out,code):
    code=observe(out,code)

    def append(file,marker,extra):
        path=out/'src'/file
        body=path.read_text()
        require(body.count(marker)==1,'ambiguous action phase')
        path.write_text(body.replace(marker,marker+'\n'+extra))

    def sample(name):
        return r'''        if c.id<=57 && c.cmd!=nil && c.cmd[0].Buffer.xb==1 {
            fmt.Printf("'''+name+r''' %d %d/%d/%d/%d/%08x/%08x/%v/%v\n",q133Tick,c.id,
                c.ss.no,c.ss.prevno,c.ss.time,math.Float32bits(c.pos[0]),math.Float32bits(c.vel[0]),
                c.cmd[0].Buffer.Fb>0,c.cmd[0].Buffer.Bb>0)
        }'''

    append('char.go','(c.cmd[0].Buffer.Bb > 0) == (c.cmd[0].Buffer.Fb > 0) {',sample('BRAKE'))
    append('char.go','// Run state -1\n\t\tc.minus = -1',sample('NEG')+r'''
        if c.id<=57 && c.cmd!=nil && c.cmd[0].Buffer.xb==1 {
            for _,name:=range []string{"x","Orochinagi","fwd_x","back_x"} {
                if index,ok:=c.cmd[c.playerNo].Names[name];ok {
                    for _,cmd:=range c.cmd[c.playerNo].At(index) {
                        if cmd.curbuftime>0 {fmt.Printf("BUFFER %d %d/%s\n",q133Tick,c.id,name);break}
                    }
                }
            }
        }''')
    append('char.go','// Change into buffered state\n\t\tc.stateChange2()',sample('ENTER'))
    append('bytecode.go','ok = found && c.command(pno, cmdPos)',r'''                if c.id<=57 && c.minus == -1 && ok && c.cmd[0].Buffer.xb==1 {
                    switch cmdName.ToS() {
                    case "x", "fwd_x", "back_x", "Orochinagi":
                        fmt.Printf("READ %d %d/%s\n",q133Tick,c.id,cmdName.ToS())
                    }
                }''')
    return code


# Step counts end immediately before X unless a neutral gap is specified.
def edge(t,n,delay=0,role=0):
    return [walk(t-delay-abs(n),abs(n),role,'F' if n>0 else 'B'),punch(t,role)]


def series(*steps):
    return sum((edge(t,*params) for t,params in zip((538,580,622,664),steps,strict=True)),[])


ROUTES={
    'outside':(54,65,series((7,),(9,),(9,),(9,))),
    'inside':(53,66,series((7,),(9,),(9,),(9,))),
    'coast':(54,65,series((7,1),(7,2),(5,3),(5,4))),
    'stop':(54,65,series((5,5),(8,6),(-2,1),(11,))),
    'push':(54,65,series((15,),(12,),(11,),(12,))),
    'retreat':(54,65,series((-4,),(13,),(8,),(7,))),
    'guard':(54,65,series((8,),(6,),(9,),(7,))+[block(t) for t in (538,580,622,664)]),
    'counter':(54,65,series((3,1,1),(11,),(9,),(9,))),
    'reverse':(54,65,series((-3,0,1),(14,),(10,),(9,))+[block(538,0)]),
    'blend':(54,65,edge(528,6)+[punch(565)]+edge(614,15)+edge(657,10)),
    'unlinked':(54,65,edge(538,3,0,1))
}


def verify(out):
    digest=sha256()
    for name in ROUTES:
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==700 for k in
                    (b'STEP ',b'LEDGER ',b'FALL ',b'AUX ')),'partial native run')
            require(all(sum(r.startswith(k) for r in rows)==1 for k in (b'ALLOC ',b'RETIRE ')),
                    'unexpected child lifetime')
            for tick in (t for role,t,n,key in ROUTES[name][2] if key=='X'):
                actor=57-seat if tick==538 and name in ('counter','reverse','unlinked') else 56+seat
                tags=[r.split()[0] for r in rows if r.startswith((b'BRAKE ',b'NEG ',b'ENTER ',b'CHOICE ')) and
                      r.split()[1]==str(tick).encode()]
                require(tags in ([b'BRAKE',b'NEG',b'CHOICE',b'ENTER'],[b'NEG',b'CHOICE',b'ENTER']),
                        f'action order {name} {tick} {tags}')
                require(f'BUFFER {tick} {actor}/x'.encode() in rows,'owner command list')
                if name=='unlinked':
                    require(f'CHOICE {tick} {actor}/202/163'.encode() in rows and
                            f'READ {tick} {actor}/fwd_x'.encode() in rows,'unverified opposing selection')
            for row in rows:
                if row.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',
                                   b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',
                                   b'CHOICE ',b'BODY ',b'AIR ',b'PUSH ',b'BRAKE ',b'NEG ',b'ENTER ',b'READ ',b'BUFFER ')):
                    digest.update(row+b'\n')
    require(digest.hexdigest()=='28e79727ac920f4ac6d1a899fdf20ac0852e6e6ffdb0fff1f69bface72eefdb3',
            'native release evidence drift')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for name in ('archives','engine','out'):
        parser.add_argument('--'+name,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    subject,peer=build(a.engine,a.archives,out,instrument)
    for name,(steps,other,plan) in ROUTES.items():
        keys=[['.']*700 for _ in range(2)]
        before=[walk(386,steps),walk(493-other,other,1),walk(480,1),walk(481,12,key='B'),walk(493,1),punch(494)]
        for role,t,n,key in before+plan:
            require(keys[role][t:t+n]==['.']*n,'overlapping physical inputs')
            keys[role][t:t+n]=[key]*n
        for seat in (0,1):
            env=dict(os.environ,SUBJECT=subject,CONTROL=peer,SLOT='1',SEAT=str(seat),GAP='120',
                     TURN='197',POWER='1000',HOLD='1',NOEXTRA='0',
                     AFTER_A=''.join(keys[0]),AFTER_D=''.join(keys[1]))
            with (out/f'{name}-{seat}.log').open('xb') as stream:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],
                               cwd=out,stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
    verify(out)
