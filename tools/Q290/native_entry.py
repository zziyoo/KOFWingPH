"""Replay additional physical command prefixes in the pinned Q288 native host."""
from argparse import ArgumentParser
from pathlib import Path
import os,subprocess

ROOT=Path(__file__).resolve().parents[2]

def capture(build,source,out):
    if out.exists() or out.resolve().is_relative_to(ROOT):raise ValueError('fresh private output required')
    out.mkdir(mode=0o700)
    issuer,receiver=(build/'roles.txt').read_text().splitlines()
    for seat in (0,1):
        rows=(source/f'{seat}-70-0.tape').read_text().splitlines()
        start=next(i for i,r in enumerate(rows) if r!='0 0')
        if rows[start:start+2]!=['2 0','2 0']:raise ValueError('unproved neutral tape prefix')
        for hold,delay,release in [(h,0,False) for h in (1,3,5,6,8)]+[(2,d,True) for d in (1,3,5)]+[(2,0,True)]:
            label=f'{seat}-70-hold{hold}-delay{delay}-release{int(release)}'
            tape=out/(label+'.tape')
            last='16 0' if release else rows[start+3]
            tape.write_text('\n'.join(rows[:start]+['2 0']*hold+[rows[start+2]]+['0 0']*delay+[last]+rows[start+4:])+'\n')
            env=dict(os.environ,Q288_ISSUER=issuer,Q288_RECEIVER=receiver,SWAP=str(1-seat),Q92GAP='70',
                Q288_GUARD='0',Q92ACTOR='zero',Q270WAKE='1',NOEXTRA='0',GOMAXPROCS='1',Q288_TAPE=str(tape))
            result=subprocess.run([str(build/'Q288Native.test'),'-test.run','^TestQ92$','-test.v'],cwd=build,env=env,capture_output=True)
            (out/(label+'.log')).write_bytes(result.stdout+result.stderr)
            if result.returncode!=0 or b'PASS' not in result.stdout.splitlines():raise ValueError('native entry refused '+label)
            fields=[dict(w.split(b'=',1) for w in row.split()[2:]) for row in result.stdout.splitlines() if row.startswith(b'Q80 ')]
            print(label,len(fields),next((i for i,f in enumerate(fields) if f[b'A'].startswith(b'1400/1/')),None),
                next((i for i,f in enumerate(fields) if f[b'D'].startswith(b'1420/0/')),None),flush=True)

if __name__=='__main__':
    p=ArgumentParser(description=__doc__)
    for k in ('build','source','out'):p.add_argument('--'+k,type=Path,required=True)
    a=p.parse_args();capture(a.build.resolve(),a.source.resolve(),a.out.resolve())
