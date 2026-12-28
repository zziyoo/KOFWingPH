"""Private supers probe. Configure match power before the native first round."""
from pathlib import Path
import argparse
from hashlib import sha256
import os
import subprocess
import sys

HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Q129'))
from mixed_probe import build,require


def customize(out,code):
    # Copy the exact pause clock from the verified local source tree. The
    # old headless loop was limited to a match without a global pause.
    system=(out/'src/system.go').read_text()
    block=system[system.index('if s.envcol_time > 0 {',system.index('//s.bgPalFX.step()')):]
    block=block[:block.index('// Run the main character logic')]
    require('s.supertime = s.supertimebuffer' in block,'unexpected engine clock')
    code=code.replace('sys.specialFlag = 0','s:=&sys\n'+block)
    code=code.replace('sys.SetupCharRoundStart()', '''power,_:=strconv.Atoi(os.Getenv("POWER"))
    sys.sel.gameParams.ensureOverride(p0,0).power=int32(power)
    sys.SetupCharRoundStart()''')
    bytecode=out/'src/bytecode.go'
    blob=bytecode.read_text()
    marker='crun.setBindTime(time)'
    start=blob.index('func (sc bindToParent) Run(')
    end=blob.index('type bindToRoot',start)
    require(blob[start:end].count(marker)==1,'bind observer')
    observe=marker+r'''
    fmt.Printf("BIND %d %d/%d/%d/%d/%g/%g/%g\n",q133Tick,crun.id,p.id,crun.ss.time,time,x,y,z)'''
    bytecode.write_text(blob[:start]+blob[start:end].replace(marker,observe)+blob[end:]+'\nvar q133Tick int\n')
    code=code.replace('sys.charList.action()', 'q133Tick=tick\n        sys.charList.action()')
    return code[:code.index('        tick++')] + (HERE/'keys.go.in').read_text() + code[code.index('var q127Sounds'):]


def run(out,subject,peer,cases):
    digest=sha256()
    for gap,power,turn,held in cases:
        for seat in (0,1):
            env=dict(os.environ,SUBJECT=subject,CONTROL=peer,SLOT='1',SEAT=str(seat),GAP=str(gap),
                     TURN=str(turn),POWER=str(power),HOLD=str(held),NOEXTRA='0')
            path=out/f'{gap}-{power}-{turn}-{held}-{seat}.log'
            with path.open('xb') as stream:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],cwd=out,
                               stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
            rows=[r for r in path.read_bytes().splitlines() if r.startswith((b'STEP ',b'BIRTH ',b'RESET ',b'AUX '))]
            require(len(rows)==804,'native length '+path.name)
            digest.update(b'\n'.join(rows)+b'\n')
            print(path.name,flush=True)
    return digest.hexdigest()


if __name__=='__main__':
    p=argparse.ArgumentParser()
    for k in ('out','engine','archives'):
        p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args()
    out=a.out.resolve()
    paths=build(a.engine,a.archives,out,customize)
    for cases,pin in (
            ([(300,1000,197,1),(120,1000,197,1),(120,0,197,1)],
             "3466a3b949398c75ef622b9b995c930d34da58d5186c70dc8511e217e569f724"),
            ([(300,1000,199,38),(120,1000,199,38)],
             "5c37f2a8a851e7213c1ed6781658257de196ea214573f7893551e18ac3e0e2d7")):
        observed=run(out,*paths,cases)
        print(observed)
        require(observed==pin,"parent cast native drift")
    ledger=sha256()
    for path in sorted(out.glob('*.log')):
        for row in path.read_bytes().splitlines():
            if row.startswith((b'HIT ',b'BIND ')):
                ledger.update(row+b'\n')
    print('bindings and targets',ledger.hexdigest())
    require(ledger.hexdigest()=='8b5fc47edb7a727c866967b276f4c34e294397fa98ab8834cadf539013f7b4c5',
            'native parent binding or target drift')
