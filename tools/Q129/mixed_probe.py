"""Two actual public-entry owners with independent intro and palette clocks."""
import argparse
from hashlib import sha256
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent/'Q127'), str(HERE.parent/'Q69')]
from probe import ROOT, PIN, PACKS, require, probe_source, compile_probe, copy_engine, install
from mixed_opening import PEER


def build(engine, archives, out, customize=None):
    require(not any(out.is_relative_to(p.resolve()) for p in (ROOT, archives, engine)), 'private output required')
    out.mkdir(mode=0o700)
    PACKS.update(subject=PIN, peer=PEER)
    try:
        paths = [install(archives, out, role) for role in ('subject','peer')]
    finally:
        del PACKS['subject'], PACKS['peer']
    copy_engine(engine, out)
    char = out/'src/char.go'
    src = char.read_text()
    marker = 'func (c *Char) varRangeSet(first, last, val int32) {'
    require(src.count(marker)==1, 'integer reset observer')
    char.write_text(src.replace(marker,marker+'''
    if c.ss.no == 5900 {
        fmt.Printf("RESET %d %d %d %d %d\\n", c.playerNo, first, last, val, c.cnsvar[5])
    }'''))
    src = probe_source()
    code = src[:src.index('    for tick<208')] + (HERE/'inputs.go.in').read_text() + src[src.index('var q127Sounds'):]
    compile_probe(out, code if customize is None else customize(out, code))
    return paths


def run(out, subject, peer, slots):
    digest = sha256()
    for slot in slots:
        for seat in (0,1):
            gap = (120,70,76,78)[slot%4]
            env = dict(os.environ, SUBJECT=subject, CONTROL=peer, SLOT=str(slot), SEAT=str(seat),
                       GAP=str(gap), NOEXTRA='0')
            path = out/f'{slot}-{seat}.log'
            with path.open('xb') as stream:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],cwd=out,
                               stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
            rows = [r for r in path.read_bytes().splitlines() if r.startswith((b'STEP ',b'BIRTH ',b'RESET '))]
            require(len(rows)==(586 if slot in (1,10) else 326), 'native observation length '+path.name)
            digest.update(b'\n'.join(rows)+b'\n')
    return digest.hexdigest()


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    for key in ('engine','archives','out'):
        parser.add_argument('--'+key,type=Path,required=True)
    args=parser.parse_args()
    output=args.out.resolve()
    digest=run(output,*build(args.engine,args.archives,output),range(1,13))
    print('native',digest)
    require(digest=='e47c33cfcdfd81b6042fe149f21be2c046910861b43d08a856e5aa657a5c89ed',
            'first-round observation drift')
