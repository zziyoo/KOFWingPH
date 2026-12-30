"""Private, original-source Terry mirror native probe; no contact/state injection."""
from argparse import ArgumentParser
from pathlib import Path
from zipfile import ZipFile
from hashlib import sha256
import runpy
import subprocess
ROOT=Path(__file__).resolve().parents[2]
Q271=runpy.run_path(str(ROOT/'tools/Q271/native.py'))
TERRY='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'

def copy_archive(archive,out):
    if sha256(archive.read_bytes()).hexdigest()!=TERRY:raise ValueError('unauthenticated Terry source')
    with ZipFile(archive) as z:
        for f in z.infolist():
            p=Path(f.filename)
            if p.suffix.lower() not in ('.def','.cns','.cmd','.air','.sff','.snd','.act','.txt'):continue
            target=out/'chars'/'terry'/Path(*p.parts[1:])
            if not target.resolve().is_relative_to(out/'chars'/'terry'):raise ValueError('invalid member')
            target.parent.mkdir(parents=True,exist_ok=True)
            with target.open('xb') as stream:stream.write(z.read(f))
def source():
    code=Q271['probe_source'](False)
    def change(a,b):
        nonlocal code
        if code.count(a)!=1:raise ValueError('native harness drift '+a)
        code=code.replace(a,b)
    change('"strconv"','"strconv"\n"strings"')
    change('"chars/kriz/Krizalid.def", "chars/zero/Zero2k0Boss.def"','"chars/terry/Terry-KOF98.def", "chars/terry/Terry-KOF98.def"')
    change('gi.palno = 1','if i==p0 {gi.palno=7} else {gi.palno=2}')
    change('fmt.Printf(" pred=%d snd=%s\\n",pred,cues)','''fmt.Printf(" mode=%d/%d follow=%d/%d hso=%t/%t",a.cnsvar[10],d.cnsvar[10],a.cnsvar[16],d.cnsvar[16],a.hitShakeOver(),d.hitShakeOver())
        fmt.Printf(" pred=%d snd=%s\\n",pred,cues)''')
    start=code.index('func q92Action(')
    return code[:start]+'''
func q92Action(t *testing.T, a, d *Char, step func(InputBits, InputBits)) {
    // A frozen tape bypasses only the exploratory input scheduler, not the
    // engine's commands, physics, collision, hitpause or life settlement.
    if tape:=os.Getenv("Q275_TAPE");tape!="" {
        raw,err:=os.ReadFile(tape);if err!=nil {t.Fatal(err)}
        for _,line:=range strings.Split(strings.TrimSpace(string(raw)),"\\n") {
            p:=strings.Fields(line);if len(p)!=2 {t.Fatal("malformed input tape")}
            x,e:=strconv.Atoi(p[0]);y,f:=strconv.Atoi(p[1]);if e!=nil||f!=nil {t.Fatal("malformed input tape")}
            step(InputBits(x),InputBits(y))
        }
        return
    }
    // Observe the original palette-driven mode menu. Grant is U,U,D,D,U,D
    // with neutral releases, as authored in Terry.cmd.
    for i:=0;i<480;i++ {
        if a.cnsvar[10]==1 && sys.roundState()==1 {break}
        step(0,0)
    }
    if a.cnsvar[10]!=1 || sys.roundState()!=1 {t.Fatalf("no original mode menu: %d round=%d",a.cnsvar[10],sys.roundState())}
    for _,k:=range []InputBits{IB_PU,IB_PU,IB_PD,IB_PD,IB_PU,IB_PD} {step(k,0);step(0,0)}
    for i:=0;i<600 && (sys.roundState()!=2 || !a.ctrl() || !d.ctrl());i++ {step(0,0)}
    if a.cnsvar[10]!=2 || !a.ctrl() || !d.ctrl() {t.Fatalf("Grant did not reach playable mode2: %d",a.cnsvar[10])}
    for i:=0;i<4;i++ {step(0,0)}
    f,b:=IB_PR,IB_PL;if a.facing<0 {f,b=b,f}
    // hcf+A (authored weak Power Charge). No command injection.
    for _,k:=range []InputBits{b,b,b|IB_PD,IB_PD,f|IB_PD,f,f|IB_A,0} {step(k,0)}
    // Follow-up is ~F,F,a and can be buffered once element 2 starts.
    for _,n:=range []int32{1550,1551} {
        for i:=0;i<100 && (a.ss.no!=n||a.anim.curelem<1);i++ {step(0,0)}
        if a.ss.no!=n {t.Fatalf("missing physical Power Charge chain %d, got %d",n,a.ss.no)}
        f=IB_PR;if a.facing<0 {f=IB_PL}
        for _,k:=range []InputBits{f,0,f,f|IB_A,0} {step(k,0)}
        for i:=0;i<60 && a.ss.no==n && a.cnsvar[16]==0;i++ {
            for _,k:=range []InputBits{f,0,f,f|IB_A,0} {step(k,0)}
        }
    }
    for i:=0;i<180;i++ {step(0,0)}
}
'''

def prepare(out,engine,archive):
    out.mkdir(mode=0o700)
    Q271['Q92']['Q86']['SOURCES']['copy_engine'](engine,out)
    probe=out/'src/q275_test.go';probe.write_text(source())
    subprocess.run(['gofmt','-w',str(probe)],check=True)
    copy_archive(archive,out)

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for n in ('out','engine','archive'):p.add_argument('--'+n,type=Path,required=True)
    a=p.parse_args()
    if a.out.resolve().is_relative_to(ROOT):p.error('private output only')
    prepare(a.out.resolve(),a.engine.resolve(),a.archive.resolve())
