"""Private dual-seat Ikemen checks for contact ordering and resumed movement."""
from argparse import ArgumentParser
from pathlib import Path
from hashlib import sha256
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q138'))
from native_session import build, customize, routes as previous, sample, require


def instrument(out,code):
    code=customize(out,code)
    char=out/'src/char.go'
    body=char.read_text()
    # Observe the existing positive branches, before the corresponding write.
    # No trigger, collision or damage expression is evaluated a second time.
    for marker,record in [
        ('if hitResult := c.hitResultCheck(getter, nil); hitResult != 0 {',
         r'fmt.Printf("ORDER %d touch/%d/%d/%d/%d\n",q133Tick,c.id,getter.id,c.hitdef.priority,hitResult)'),
        ('if c.ghv.damage != 0 {',r'fmt.Printf("ORDER %d damage/%d/%d\n",q133Tick,c.id,c.ghv.damage)'),
        ('if c.ghv.power != 0 {',r'fmt.Printf("ORDER %d receive/%d/%d\n",q133Tick,c.id,c.ghv.power)'),
        ('if c.mhv.power != 0 {',r'fmt.Printf("ORDER %d attack/%d/%d\n",q133Tick,c.id,c.mhv.power)')]:
        require(body.count(marker)==1,'unverified action boundary')
        body=body.replace(marker,marker+'\n\t\t'+record)
    char.write_text(body)
    return code


def cases():
    p=previous()
    near=p['guard']
    wide=p['reverse']
    return {
        'blockcounter':near+[(1,498,8,'F'),(1,551,1,'X'),(0,553,1,'X')],
        'repeat':p['repeat'],
        'counter':p['counter'],
        'return':near+[(1,498,8,'F'),(1,551,1,'X')],
        'reverse':wide+[(0,504,11,'F'),(0,557,1,'X')],
        'empty':near+[(1,530,1,'X'),(0,550,1,'X')],
        'reblock':near+[(1,498,8,'F'),(1,551,1,'X'),(0,552,14,'B')],
        'hitblock':p['reply']+[(1,563,14,'B')],
        'whiffblock':p['whiff']+[(0,526,14,'B'),(0,561,1,'X')],
        'trade':p['trade']+[(0,505,5,'F'),(1,505,13,'F'),(0,560,1,'X')],
        'tradeback':p['trade']+[(0,510,8,'F'),(1,510,10,'F'),(1,560,1,'X')],
        'simultaneous':near[:2]+[(0,474,1,'X'),(1,474,1,'X')],
        'fartrade':wide[:2]+[(0,474,1,'X'),(1,476,1,'X')],
    }


def verify(out):
    digest=sha256()
    for name in cases():
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==600
                    for k in (b'STEP ',b'LEDGER ',b'FALL ',b'AUX ')),'incomplete native session')
            for r in rows:
                if r.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',
                                 b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ')):
                    digest.update(r+b'\n')
    print('native',digest.hexdigest())
    require(digest.hexdigest()=='618ebae8ef866c98f195b0939979fb302cbb07cc81044e5deb37d017fb85eaea','native drift')


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('archives','engine','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    args=parser.parse_args()
    out=args.out.resolve()
    defs=build(args.engine,args.archives,out,instrument)
    for name,events in cases().items():
        for seat in (0,1):
            sample(out,defs,name,seat,events)
    verify(out)
