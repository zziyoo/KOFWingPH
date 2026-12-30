"""Replay controlled physical changes to prove root and follow-up refusal without state injection."""
from argparse import ArgumentParser
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q275'))
from native_check import rows,capture
def run(build,evidence):
    for seat in (0,1):
        base=evidence/f'gap-100-{seat}'
        r=rows((base/'native.log').read_bytes())
        begin=next(i for i,x in enumerate(r) if x['A'][0]=='1550')
        second=next(i for i,x in enumerate(r) if x['A'][0]=='1551')
        for kind in ('root-no-a','follow-no-a','follow-late-a'):
            tape=[list(map(int,x['input'])) for x in r]
            for i in range(begin+(kind!='root-no-a'),len(tape)):tape[i][0]&=~16
            if kind=='follow-late-a':
                f=4 if r[begin]['A'][9]=='-1' else 8
                pos=second+11
                for j,key in enumerate((f,0,f,f|16)):tape[pos+j][0]=key
            dst=evidence/f'{kind}-{seat}';dst.mkdir()
            p=dst/'input.txt';p.write_text(''.join(f'{x} {y}\n' for x,y in tape))
            out=capture(build,seat,100,p);(dst/'native.log').write_bytes(out.stdout)
            if out.returncode or out.stdout.splitlines()[-1]!=b'PASS':raise ValueError('native replay did not finish')
            states=[int(x['A'][0]) for x in rows(out.stdout)]
            if any(n in states for n in (1551,1552)) or (1550 in states)!=(kind!='root-no-a'):raise ValueError('unexpected physical branch')
            print(kind,seat,'root frames',states.count(1550))
if __name__=='__main__':
    p=ArgumentParser();p.add_argument('--build',type=Path,required=True);p.add_argument('--evidence',type=Path,required=True);a=p.parse_args()
    if a.evidence.resolve().is_relative_to(Path(__file__).resolve().parents[2]):p.error('private output only')
    run(a.build.resolve(),a.evidence.resolve())
