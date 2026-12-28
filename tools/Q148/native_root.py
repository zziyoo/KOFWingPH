"""Observation-only extension of Q143 actual native source actionRun."""
from pathlib import Path
import argparse,sys,os,subprocess,hashlib
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Q143'))
from native_queue import hook,make_probe,copy_engine,install,digest

def main():
    p=argparse.ArgumentParser()
    for x in ('engine','archives','out'):p.add_argument('--'+x,type=Path,required=True)
    a=p.parse_args();out=a.out.resolve()
    assert not any(out.is_relative_to(x.resolve()) for x in (a.engine,a.archives,HERE.parents[1]))
    out.mkdir(mode=0o700);d=install(a.archives,out,'CloneZero2000');s=install(a.archives,out,'Terry98')
    copy_engine(a.engine.resolve(),out)
    hook(out)
    char=out/'src/char.go';text=char.read_text()
    needle='        c.ss.sb.run(c)\n    }\n\n    // Guarding instructions'
    assert text.count(needle)==1
    text=text.replace(needle,'        q145Body("pre",c)\n        c.ss.sb.run(c)\n        q145Body("post",c)\n        q145Root("positive",c)\n    }\n\n    // Guarding instructions')
    neg='\t\t\tif sb, ok := c.gi().states[-2]; ok {\n\t\t\t\tsb.run(c)'
    assert text.count(neg)==1
    text=text.replace(neg,'\t\t\tif sb, ok := c.gi().states[-2]; ok {\n                q145Root("pre2",c)\n\t\t\t\tsb.run(c)\n                q145Root("post2",c)')
    char.write_text(text);(out/'src/q145_observer.go').write_text((HERE/'observer.go.in').read_text())
    common=out/'src/common.go';source=common.read_text()
    start='func Random() int32 {\n'
    end='\treturn sys.randseed\n}'
    assert source.count(start)==1 and source.count(end)==1
    source=source.replace(start,start+'    q148Before := sys.randseed\n')
    source=source.replace(end,'    q148Draw(q148Before, sys.randseed)\n'+end)
    common.write_text(source)
    print('instrumented char',digest(char.read_bytes()),flush=True)
    probe=make_probe()
    old='''        if route == "start" {
            if tick == 4 { ka = IB_A }
            if tick == 7 { ka = IB_S }
        }'''
    assert probe.count(old)==1
    probe=probe.replace(old,old+'''
        if route == "grant" {
            if tick == 4 || tick == 6 || tick == 12 { ka = IB_PU }
            if tick == 8 || tick == 10 || tick == 14 { ka = IB_PD }
            if tick == 17 { if p0 == 0 { ka = IB_PR } else { ka = IB_PL } }
            if tick == 19 { ka = IB_S }
        }''')
    (out/'src/q148_test.go').write_text(probe)
    subprocess.run(['go','test','-buildvcs=false','-vet=off','-c','-o','Q148.test','./src'],cwd=out,check=True)
    for slot in (1,4,7,12):
        for seat in (0,1):
            for route in (('idle','start') if slot in (1,4) else ('grant',)):
                env=dict(os.environ,SUBJECT=s,CONTROL=d,SLOT=str(slot),SEAT=str(seat),ROLE='terry',ROUTE=route,NOEXTRA='0')
                dest=out/f'{slot}-{seat}-{route}.log'
                with dest.open('xb') as f:subprocess.run([str(out/'Q148.test'),'-test.run','^TestTerryOpening$','-test.v'],cwd=out,env=env,stdout=f,stderr=subprocess.STDOUT,check=True)
                print(dest.name,hashlib.sha256(dest.read_bytes()).hexdigest(),flush=True)
if __name__=='__main__':main()
