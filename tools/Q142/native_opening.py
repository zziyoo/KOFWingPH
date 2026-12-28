"""Private genuine headless first-opening observation, with LifeSet and var59 trace hooks.

Uses the existing Q124 exact engine inventory and palette/birth harness.
The source copy has only observation-only hooks in lifeSet and varSet; no original
character file, source engine input, state body, clock, or controller is edited.
"""
import argparse,hashlib,os,subprocess,sys
from pathlib import Path
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Q124'))
from native import probe,copy_engine,install
sys.path.insert(0,str(HERE.parent/'MugenImporter'))
from mugen_importer.opening_product import PINS,digest

def instrument(out,life_only=False):
    text=Path(out,'src/char.go').read_text()
    assert digest(Path(out,'src/char.go').read_bytes())==PINS['src/char.go']
    needle='func (c *Char) lifeSet(life int32) {\n'
    assert text.count(needle)==1
    # Root-only readout at actual LifeSet entry and return. No controller or
    # runtime state is written by the hook, and the log stays private.
    hook='''  if c.helperIndex == 0 && c.playerNo >= 0 && c.playerNo < 2 {
        before, redBefore, winBefore, aliveBefore := c.life, c.redLife, sys.winType, c.alive()
        defer func() {
            fmt.Printf("Q142LIFE %d %d %d %d %d %d %d %d %d %t %t %v %v\\n", sys.tickCount, c.playerNo,
                c.ss.no, c.ss.time, life, before, c.life, redBefore, c.redLife,
                aliveBefore, c.alive(), winBefore, sys.winType)
        }()
    }
'''
    write='\tc.cnsvar[i] = v       // Create or update the key\n'
    assert text.count(write)==1
    var_hook='''    if i == 59 && c.playerNo >= 0 && c.playerNo < 2 {
        fmt.Printf("Q142VAR59 %d %d %d %d %d %d %d %d %d\\n", sys.tickCount, c.playerNo, c.id, c.helperId, c.parentId,
            c.ss.no, c.minus, c.cnsvar[i], v)
    }
'''
    instrumented=text.replace(needle,needle+hook)
    if not life_only:instrumented=instrumented.replace(write,var_hook+write)
    Path(out,'src/char.go').write_text(instrumented)
    return digest(Path(out,'src/char.go').read_bytes())

def make_probe(life_only=False):
    text=probe().replace('TestBirth','TestTerryOpening')
    text=text.replace('import (','import (\n\t"encoding/json"')
    needle='\t\tsys.charList.action()'
    assert text.count(needle)==1
    text=text.replace(needle, '\t\tq142Observe("pre",tick,p0,ka,kd)\n'+needle+'\n\t\tq142Observe("finish",tick,p0,ka,kd)')
    start=text[:text.index('        fmt.Printf("STEP ')]
    end=text[text.index('// Only the texture upload endpoint'):]
    new='''        q142Observe("tick",tick,p0,ka,kd)
        tick++
    }
    route := os.Getenv("ROUTE")
    firstReady := -1
    for tick < 420 {
        var ka InputBits
        if route == "start" {
            if tick == 4 { ka = IB_A }
            if tick == 7 { ka = IB_S }
        }
        if firstReady < 0 && a.ctrl() && a.ss.no == 0 && d.ctrl() && d.ss.no == 0 {
            firstReady = tick
        }
        if firstReady >= 0 && tick == firstReady + 1 && route == "start" { ka = IB_X }
        step(ka, 0)
    }
    fmt.Printf("Q142READY %d\\n",firstReady)
}
'''
    obs=(HERE/'observer.go.in').read_text()
    if life_only:
        i=obs.index('    queue:=[]any{}\n');j=obs.index('    for _,seat:=',i)
        obs=obs[:i]+obs[j:];obs=obs.replace(',"queue":queue','')
    return start+new+end+obs

def main():
    p=argparse.ArgumentParser()
    for k in ('engine','archives','out'):p.add_argument('--'+k,type=Path,required=True)
    p.add_argument('--life-only',action='store_true',help='independent common-projection control without queue or var59 hooks')
    args=p.parse_args();out=args.out.resolve()
    assert not any(out.is_relative_to(x.resolve()) for x in (args.engine,args.archives,HERE.parents[1]))
    out.mkdir(mode=0o700)
    d=install(args.archives,out,'CloneZero2000');s=install(args.archives,out,'Terry98')
    copy_engine(args.engine.resolve(),out)
    print('instrumented-only-char-sha256',instrument(out,args.life_only),flush=True)
    (out/'src/q142_test.go').write_text(make_probe(args.life_only))
    subprocess.run(['go','test','-buildvcs=false','-vet=off','-c','-o','Q142.test','./src'],cwd=out,check=True)
    for slot in (1,4):
        for seat in (0,1):
            for route in ('idle','start'):
                env=dict(os.environ,SUBJECT=s,CONTROL=d,SLOT=str(slot),SEAT=str(seat),ROLE='terry',ROUTE=route,NOEXTRA='0')
                dest=out/f'{slot}-{seat}-{route}.log'
                with dest.open('xb') as f:
                    subprocess.run([str(out/'Q142.test'),'-test.run','^TestTerryOpening$','-test.v'],cwd=out,env=env,stdout=f,stderr=subprocess.STDOUT,check=True)
                print(dest.name,hashlib.sha256(dest.read_bytes()).hexdigest(),flush=True)
if __name__=='__main__':main()
