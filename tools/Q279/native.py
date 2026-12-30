"""Add read-only, pre-collision source register and multiplier observations."""
from pathlib import Path
from argparse import ArgumentParser
import runpy, subprocess
ROOT=Path(__file__).resolve().parents[2]
base=runpy.run_path(str(ROOT/'tools/Q275/native_terry.py'))
def instrument(code):
    # The predecessor is unformatted Go; retain its complete physical scheduler.
    import re
    code,n=re.subn(r'(?m)^([ \t]*)sys\.globalCollision\(\)$',r'''\1q279 := "none"
\1if a.ss.no == 1552 && a.hitdef.id == 30 {
\1    h := a.helperTrigger(40000,0)
\1    if h == nil { t.Fatal("source helper missing") }
\1    q279 = fmt.Sprintf("%d/%d/%d/%d/%d/%d/%g/%g/%d/%d/%g/%d/%g/%d/%d/%d/%d/%d/%d/%d",
\1        a.cnsvar[6],a.cnsvar[21],a.cnsvar[12],a.cnsvar[28],a.cnsvar[40],h.cnsvar[0],a.cnsfvar[7],a.cnsfvar[8],
\1        a.moveContact(),a.moveReversed(),a.attackMul[0],a.gi().attackBase,d.finalDefense,a.hitdef.hitgetpower,a.hitdef.guardgetpower,
\1        a.hitdef.hitgivepower,a.hitdef.guardgivepower,a.hitdef.pausetime[0],a.hitdef.pausetime[1],d.life)
\1}
\1sys.globalCollision()''',code)
    if n!=1:raise ValueError('unexpected native collision boundary')
    old='fmt.Printf(" pred=%d snd=%s\\n",pred,cues)'
    if code.count(old)!=1:raise ValueError('unexpected native print boundary')
    return code.replace(old,'fmt.Printf(" q279=%s",q279)\n        '+old)
if __name__=='__main__':
    p=ArgumentParser()
    for n in ('out','engine','archive'):p.add_argument('--'+n,type=Path,required=True)
    a=p.parse_args()
    if a.out.resolve().is_relative_to(ROOT):p.error('private output only')
    base['prepare'](a.out.resolve(),a.engine.resolve(),a.archive.resolve())
    probe=a.out/'src/q275_test.go';probe.write_text(instrument(base['source']()))
    subprocess.run(['gofmt','-w',str(probe)],check=True)
