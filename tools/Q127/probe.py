"""Two real human roots. Reuse Q124's palette setup and the Q74 full engine tick."""
from pathlib import Path
from hashlib import sha256
import os
import sys
import argparse
import subprocess

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent/'Q124'),str(HERE.parent/'Q50')]
from native import probe, copy_engine, install, require, ROOT
from product import PIN
from owned_motion import PACKS

EXPECTED = {
    (44,0): '13d6c9974c539826f466cc9e626232698ae0f1f320d9020c4613b9b6a2b8e906',
    (44,1): '213079aecfed38879aad8789d959f52db5621c07c3bbd75b23c21ed933da9dc3',
    (70,0): 'f8d513619d2e470cce5e94bb8a838fbdc8a1360aa614b3c279fe8ead237ebd97',
    (70,1): 'af13c31d04b285b80513be308710ea6a56d570d3638de0dc3723a13c219e48fe',
    (120,0): '37a9f1439a9930062a662dffed37fefa21087db0295d5245ae8cd05a4badb28a',
    (120,1): '3f7208e964f2547a7b902bb1c8ce2c91df0678725801cb51dbb3eaac55567eac',
}


def build(engine, archives, out):
    require(not any(out.is_relative_to(p.resolve()) for p in (ROOT, archives, engine)), 'private output required')
    out.mkdir(mode=0o700)
    PACKS['subject'] = PIN
    try:
        original = install(archives, out, 'subject')
    finally:
        del PACKS['subject']
    copy_engine(engine, out)
    compile_probe(out, probe_source())
    return original


def probe_source():
    setup = probe()
    code = setup[:setup.index('        fmt.Printf("STEP ')]
    code = code.replace('gap := 80','gap, _ := strconv.Atoi(os.Getenv("GAP"))')
    code += (HERE/'trace.go.in').read_text() + '\n'
    code += setup[setup.index('// Only the texture'):]
    return code


def compile_probe(out, code):
    (out/'src/birth_test.go').write_text(code)
    char = out/'src/char.go'
    src = char.read_text()
    marker = 'func (c *Char) playSound(params *PlaySndParams) {'
    require(src.count(marker)==1,'sound observer')
    char.write_text(src.replace(marker,marker+'\n\tq127Sound(c,params)'))
    subprocess.run(['go','test','-buildvcs=false','-vet=off','-c','-o','Opening.test','./src'],cwd=out,check=True)


def main():
    p = argparse.ArgumentParser()
    for key in ('archives','out','engine'):
        p.add_argument('--'+key,type=Path,required=True)
    a = p.parse_args()
    out = a.out.resolve()
    original = build(a.engine,a.archives,out)
    for gap in (44,70,120):
        for seat in (0,1):
            env = dict(os.environ, SUBJECT=original,CONTROL=original,SLOT='1',SEAT=str(seat),
                       GAP=str(gap),NOEXTRA='0')
            path=out/f'{gap}-{seat}.log'
            with path.open('xb') as stream:
                subprocess.run([str(out/'Opening.test'),'-test.run','^TestBirth$','-test.v'],cwd=out,
                               stdout=stream,stderr=subprocess.STDOUT,check=True,env=env)
            rows=[r for r in path.read_bytes().splitlines() if r.startswith((b'STEP ',b'BIRTH '))]
            digest=sha256(b'\n'.join(rows)+b'\n').hexdigest()
            require(len(rows)==210 and digest==EXPECTED[gap,seat], 'native observation drift '+path.name)
            print(path.name,len(rows)-2,digest)


if __name__ == '__main__':
    main()
