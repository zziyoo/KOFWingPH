"""Observe source distance triggers, player push, and actual AIR overlaps."""
from argparse import ArgumentParser
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q170'))
from native_fallback import build, observe_choice, require


def observe(out, code):
    code=observe_choice(out,code)

    def patch(file,old,new):
        path=out/'src'/file
        text=path.read_text()
        start,end=0,len(text)
        if file=='char.go' and 'overlap' in old:
            start=text.index('func (c *Char) clsnCheckSingle(')
            end=text.index('func (c *Char) hitByAttrTrigger(',start)
        require(text.count(old,start,end)==1,'unknown engine expression '+old)
        path.write_text(text[:start]+text[start:end].replace(old,new)+text[end:])

    patch('bytecode.go','sys.bcStack.Push(c.p2BodyDistX(oc))',r'''value := c.p2BodyDistX(oc)
        if c.minus == -1 {fmt.Printf("BODY %d %d/%g\n",q133Tick,c.id,value.ToF())}
        sys.bcStack.Push(value)''')
    patch('char.go','overlap, _, _ := sys.clsnOverlap(\n\t\tboxes1,',
          'overlap, dx, dy := sys.clsnOverlap(\n\t\tboxes1,')
    patch('char.go','\treturn overlap\n}',r'''    if fromHitdef && charbox==1 && c.id<=57 && overlap {
        fmt.Printf("AIR %d %d/%d/%08x/%08x\n",q133Tick,c.id,getter.id,math.Float32bits(dx),math.Float32bits(dy))
    }
    return overlap
}''')
    marker='// Update position interpolation\n\t\t\tc.setPosX(c.pos[0], true)'
    patch('char.go',marker,r'''fmt.Printf("PUSH %d %d/%d/%08x/%08x/%08x/%08x/%08x/%g/%g/%d/%d\n",q133Tick,
                c.id,getter.id,math.Float32bits(cOldPos),math.Float32bits(gOldPos),math.Float32bits(overlapX),
                math.Float32bits(c.pos[0]),math.Float32bits(getter.pos[0]),cFactor,gFactor,c.size.weight,getter.size.weight)
            '''+marker)
    return code


# Owner steps, peer steps, peer release, starting stock, block, expected state.
PLANS={
    'inside':(54,65,493,1000,False,205),
    'outside':(55,64,493,1000,False,200),
    'guard':(54,65,493,1000,True,205),
    'touch':(50,76,493,1000,False,205),
    'pressed':(50,78,493,1999,True,205),
    'release':(50,72,458,1000,False,200),
    'miss':(50,61,493,1000,False,200)
}


def verify(out):
    digest=sha256()
    for name,(_,_,_,power,_,state) in PLANS.items():
        for seat in (0,1):
            lines=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in lines and all(sum(r.startswith(k) for r in lines)==600 for k in
                    (b'STEP ',b'AUX ',b'LEDGER ',b'FALL ')),'incomplete native session')
            require(f'CHOICE 494 {56+seat}/{state}/{power-1000}'.encode() in lines,'second command selection')
            require(any(r.startswith(b'PUSH ') for r in lines)==(name in ('touch','pressed','release')),
                    'unexpected player push')
            for r in lines:
                if r.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',
                                 b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',
                                 b'CHOICE ',b'BODY ',b'AIR ',b'PUSH ')):
                    digest.update(r+b'\n')
    require(digest.hexdigest()=='c56a35c7f7b8d7d510a412f7c4dcf9fe29820ce671ac9fdedeb3bc13d28afcce',
            'native close evidence drift')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('archives','engine','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    args=parser.parse_args()
    out=args.out.resolve()
    subject,peer=build(args.engine,args.archives,out,observe)
    for name,(a,b,stop,power,guard,_) in PLANS.items():
        keys=[['.']*600 for _ in range(2)]
        for role,t,n,key in [(0,386,a,'F'),(1,stop-b,b,'F'),(0,480,1,'F'),(0,481,12,'B'),
                             (0,493,1,'F'),(0,494,1,'X'),(1,495,14 if guard else 0,'B'),(1,554,1,'X')]:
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
