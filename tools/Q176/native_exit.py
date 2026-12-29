"""Observe actual key releases on the pinned first-round engine."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q175'))
from native_routes import build,observe,run,walk,punch,require


def observe_exit(out,code):
    code=observe(out,code)
    path=out/'src/char.go'
    source=path.read_text()
    update='\t\t\tc.posUpdate()'
    require(source.count(update)==1,'unexpected motion phase')
    record=r'''            if q133Tick>=590 && c.id<=57 {
                fmt.Printf("EXIT %d %d/%d/%d/%d/%d/%d/%d/%d/%t/%t\n",
                    q133Tick,c.id,c.ss.no,c.ss.prevno,c.ss.time,c.animNo,c.animTime(),c.ss.stateType,c.ss.physics,c.ctrl(),c.inguarddist)
            }
'''
    path.write_text(source.replace(update,record+update))
    marker="case 'C': return b | IB_PD"
    require(code.count(marker)==1,'missing held chord mapping')
    return code.replace(marker,marker+"\n            case 'D': return IB_PD")


# First release, remaining direction and duration, standing X.
CASES={
    'hold': (693,None,0,720),
    'together': (644,None,0,695),
    'back-up': (644,'D',30,681),
    'down-up': (644,'B',4,705),
    'during': (638,'D',18,663),
    'early-both': (638,None,0,693),
    'long': (747,'B',9,835),
}


def verify(out):
    digest=sha256()
    for name in CASES:
        for seat in (0,1):
            rows=(out/f'{name}-{seat}.log').read_bytes().splitlines()
            require(b'PASS' in rows and all(sum(r.startswith(k) for r in rows)==940
                    for k in (b'STEP ',b'FALL ',b'LEDGER ',b'LIFT ')),'missing full native run')
            require(f'READ 590 {57-seat}/fwd_x'.encode() in rows,'missing command')
            for r in rows:
                if r.startswith((b'RESET ',b'BIRTH ',b'STEP ',b'LEDGER ',b'FALL ',b'BIND ',b'HIT ',b'LIFT ',
                                 b'BANK ',b'OPERAND ',b'AUX ',b'REQUEST ',b'ORDER ',b'ALLOC ',b'RETIRE ',
                                 b'CHOICE ',b'BODY ',b'AIR ',b'PUSH ',b'BRAKE ',b'NEG ',b'ENTER ',b'READ ',
                                 b'BUFFER ',b'PRE ',b'RUN ',b'POST ',b'EXIT ')):
                    digest.update(r+b'\n')
    require(digest.hexdigest()=='e9ee246a54f2abbebfc67eb694e5f37f3355f66ba64091d5f20837c1df329bc2','native drift')
    print('native',digest.hexdigest())


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for k in ('engine','archives','out'):
        parser.add_argument('--'+k,type=Path,required=True)
    a=parser.parse_args()
    out=a.out.resolve()
    defs=build(a.engine,a.archives,out,observe_exit)
    for name,(release,held,count,x) in CASES.items():
        for seat in (0,1):
            rest=[punch(x),punch(888,1)]
            if held:
                rest.append(walk(release,count,0,held))
            run(out,defs,name,seat,0,'C',release-591,rest)
    verify(out)
