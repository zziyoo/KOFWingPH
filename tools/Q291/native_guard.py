"""Fresh native guard tapes varying the issuer's physical command prefix."""
from argparse import ArgumentParser
from pathlib import Path
import os,subprocess
ROOT=Path(__file__).resolve().parents[2]

def capture(build,tapes,out):
    if out.exists() or out.resolve().is_relative_to(ROOT):raise ValueError('fresh private output required')
    out.mkdir(mode=0o700)
    issuer,receiver=(build/'roles.txt').read_text().splitlines()
    for seat in (0,1):
        rows=(tapes/f'{seat}-70-1.tape').read_text().splitlines()
        start=next(i for i,r in enumerate(rows) if r!='0 0')
        peer=rows[start].split()[1]
        if rows[start:start+2]!=[f'2 {peer}']*2:raise ValueError('unproved guard tape prefix')
        for gap,hold,delay in [(70,h,d) for h,d in ((1,0),(3,0),(5,0),(8,0),(2,1),(2,3),(2,5))]+[(g,2,0) for g in (40,100,130)]:
            label=f'{seat}-{gap}-guard-hold{hold}-delay{delay}'
            tape=out/(label+'.tape')
            tape.write_text('\n'.join(rows[:start]+[f'2 {peer}']*hold+[rows[start+2]]+[f'0 {peer}']*delay+[f'16 {peer}']+rows[start+4:])+'\n')
            env=dict(os.environ,Q288_ISSUER=issuer,Q288_RECEIVER=receiver,SWAP=str(1-seat),Q92GAP=str(gap),
                Q288_GUARD='1',Q92ACTOR='zero',Q270WAKE='1',NOEXTRA='0',GOMAXPROCS='1',Q288_TAPE=str(tape))
            p=subprocess.run([str(build/'Q288Native.test'),'-test.run','^TestQ92$','-test.v'],cwd=build,env=env,capture_output=True)
            (out/(label+'.log')).write_bytes(p.stdout+p.stderr)
            if p.returncode or b'PASS' not in p.stdout.splitlines():raise ValueError('native guard run failed '+label)
            frames=[dict(w.split(b'=',1) for w in row.split()[2:]) for row in p.stdout.splitlines() if row.startswith(b'Q80 ')]
            print(label,len(frames),frames[-1][b'life'].decode(),next((i for i,r in enumerate(frames) if r[b'D'].startswith(b'150/0/')),None),flush=True)
if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for k in ('build','tapes','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();capture(a.build.resolve(),a.tapes.resolve(),a.out.resolve())
