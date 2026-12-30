"""Controlled native receiver-entry probe, not physical attack/contact evidence."""
from argparse import ArgumentParser
from pathlib import Path
import runpy
import subprocess
ROOT=Path(__file__).resolve().parents[2]
Q271=runpy.run_path(str(ROOT/'tools/Q271/native.py'))

def source():
    code=Q271['probe_source'](False)
    start=code.index('func q92Action(')
    return code[:start]+'''
func q92Action(t *testing.T, a, d *Char, step func(InputBits, InputBits)) {
    for i:=0;sys.roundState()!=2 || !a.ctrl() || !d.ctrl();i++ {
        if i>400 {t.Fatal("round entry timeout")}
        step(0,0)
    }
    for i:=0;i<4;i++ {step(0,0)}
    n,err:=strconv.Atoi(os.Getenv("Q273STATE"))
    if err!=nil || (n!=3506 && n!=3507) {t.Fatal("unsupported receiver probe")}
    a.changeAnim(5000,a.playerNo,-1,"")
    a.setCtrl(false)
    if !a.stateChange1(int32(n),d.playerNo) {t.Fatal("borrowed state unavailable")}
    fmt.Printf("Q273ENTRY %d %d %g %g %g %d\\n",n,a.animNo,a.pos[0],a.pos[1],a.facing,a.anim.curtime)
    for i:=0;i<100;i++ {
        step(0,0)
        if a.ss.no==0 && a.ss.sb.playerNo==a.playerNo && a.ctrl() {return}
    }
    t.Fatal("receiver did not return")
}
'''

def build(out,engine,archives):
    out.mkdir(mode=0o700)
    q=Q271['Q92']['Q86']['SOURCES']
    q['copy_engine'](engine,out)
    probe=out/'src/q273_test.go'
    probe.write_text(source())
    subprocess.run(['gofmt','-w',str(probe)],check=True)
    subprocess.run(['go','test','-buildvcs=false','-vet=off','-c','-o','Q273Native.test','./src'],cwd=out,check=True)
    q['copy_owners'](archives,out)

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for n in ('out','engine','archives'):p.add_argument('--'+n,type=Path,required=True)
    a=p.parse_args()
    if a.out.resolve().is_relative_to(ROOT):p.error('private output only')
    build(a.out.resolve(),a.engine.resolve(),a.archives.resolve())
