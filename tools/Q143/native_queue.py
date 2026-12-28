"""Observation-only extension of Q142. Raw output stays private."""
from pathlib import Path
import argparse,sys,os,subprocess,hashlib
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Q142'))
from native_opening import instrument,make_probe,copy_engine,install,digest

def hook(out):
    instrument(out)
    path=out/'src/char.go';s=path.read_text()
    def add(old,new):
        nonlocal s
        assert s.count(old)==1,old
        s=s.replace(old,new)
    add('func (cl *CharList) updateRunOrder() {','''func (cl *CharList) updateRunOrder() {
    for _, c := range cl.runOrder {
        fmt.Printf("Q143SORT %d %d %d %d %d %t %t\\n",sys.tickCount,c.id,c.playerNo,c.helperIndex,c.ss.moveType,c.asf(ASF_runfirst),c.asf(ASF_runlast))
    }''')
    add('\t\tc := cl.runOrder[i]\n\t\tc.actionRun()','''        c := cl.runOrder[i]
        fmt.Printf("Q143RUN %d %d %d %d %d %d %d %t %t %d\\n",sys.tickCount,c.id,c.playerNo,c.helperIndex,c.helperId,c.ss.no,c.ss.moveType,c.csf(CSF_destroy),c.pauseBool,c.minus)
        c.actionRun()
        fmt.Printf("Q143AFTER %d %d %d %d %d %d %t\\n",sys.tickCount,c.id,c.playerNo,c.helperIndex,c.helperId,c.varGet(59).ToI(),c.csf(CSF_destroy))''')
    add('\t\t\tif sb, ok := c.gi().states[-1]; ok {\n\t\t\t\tsb.run(c)','''            if sb, ok := c.gi().states[-1]; ok {
                fmt.Printf("Q143NEG %d %d %d %d %d %d %t\\n",sys.tickCount,c.id,c.playerNo,c.helperId,c.varGet(59).ToI(),c.ss.no,c.hitPause())
                changed := sb.run(c)
                fmt.Printf("Q143NEGEND %d %d %d %t\\n",sys.tickCount,c.id,c.ss.no,changed)''')
    add('\t\tc.ss.sb.run(c)\n\t}\n\n\t// Guarding instructions','''        if c.helperId == 30000 && c.ss.no == 30000 {
            fmt.Printf("Q143BODY %d %d %d %d %d %t %t %t %t %t %t %t %t %t\\n",sys.tickCount,c.id,c.playerNo,sys.roundState(),c.varGet(59).ToI(),
                c.commandByName("a"),c.commandByName("b"),c.commandByName("c"),c.commandByName("x"),c.commandByName("y"),c.commandByName("z"),c.commandByName("start"),c.commandByName("AI"),c.commandByName("/command"))
        }
        c.ss.sb.run(c)
    }

    // Guarding instructions''')
    add('\treturn BytecodeInt(count)\n}\n\nfunc (c *Char) numPartner()', '''    if id == 30000 {
        fmt.Printf("Q143COUNT %d %d %d %d %d %d\\n",sys.tickCount,c.id,c.playerNo,c.helperId,c.minus,count)
    }
    return BytecodeInt(count)
}

func (c *Char) numPartner()''')
    add('func (c *Char) destroySelf(recursive, removeexplods, removetexts bool) bool {\n\tif c.helperIndex <= 0 || c.asf(ASF_nodestroyself) {\n\t\treturn false\n\t}\n','''func (c *Char) destroySelf(recursive, removeexplods, removetexts bool) bool {
    if c.helperIndex <= 0 || c.asf(ASF_nodestroyself) {
        return false
    }
    fmt.Printf("Q143MARK %d %d %d %d %d %t\\n",sys.tickCount,c.id,c.playerNo,c.helperIndex,c.helperId,c.csf(CSF_destroy))
''')
    add('func (c *Char) destroy() {\n\tif c.helperIndex == 0 {\n\t\treturn\n\t}\n', '''func (c *Char) destroy() {
    if c.helperIndex == 0 {
        return
    }
    fmt.Printf("Q143PRUNE %d %d %d %d %d\\n",sys.tickCount,c.id,c.playerNo,c.helperIndex,c.helperId)
''')
    add('\tsys.charList.add(h)\n\treturn\n','''    sys.charList.add(h)
    fmt.Printf("Q143ALLOC %d %d %d %d %d\\n",sys.tickCount,h.id,h.playerNo,h.helperIndex,c.id)
    return
''')
    path.write_text(s)
    return digest(path.read_bytes())

def main():
    p=argparse.ArgumentParser()
    for x in ('engine','archives','out'):p.add_argument('--'+x,type=Path,required=True)
    a=p.parse_args();out=a.out.resolve()
    assert not any(out.is_relative_to(x.resolve()) for x in (a.engine,a.archives,HERE.parents[1]))
    out.mkdir(mode=0o700)
    d=install(a.archives,out,'CloneZero2000');s=install(a.archives,out,'Terry98')
    copy_engine(a.engine.resolve(),out)
    print('observational-char-sha256',hook(out),flush=True)
    (out/'src/q143_test.go').write_text(make_probe())
    subprocess.run(['go','test','-buildvcs=false','-vet=off','-c','-o','Q143.test','./src'],cwd=out,check=True)
    for slot in (1,4):
        for seat in (0,1):
            for route in ('idle','start'):
                env=dict(os.environ,SUBJECT=s,CONTROL=d,SLOT=str(slot),SEAT=str(seat),ROLE='terry',ROUTE=route,NOEXTRA='0')
                dest=out/f'{slot}-{seat}-{route}.log'
                with dest.open('xb') as f:subprocess.run([str(out/'Q143.test'),'-test.run','^TestTerryOpening$','-test.v'],cwd=out,env=env,stdout=f,stderr=subprocess.STDOUT,check=True)
                print(dest.name,hashlib.sha256(dest.read_bytes()).hexdigest(),flush=True)
if __name__=='__main__':main()
