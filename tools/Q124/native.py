"""Build a private palette/entry observer in an untouched pinned engine package."""
import argparse
import os
from pathlib import Path
import subprocess
import sys
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
NATIVE = HERE.parent/'Q74/native'
sys.path[:0] = [str(NATIVE), str(HERE.parent/'Q64')]
from check import copy_engine
from owned_motion import archive_inputs, PACKS, require, sha256


def probe():
    # Keep Q74's actual round setup and tick order. No patch to any engine file.
    text = (NATIVE/'q74_test.go').read_text()
    require(sha256(text.encode()).hexdigest() == '26c228dab5cea360dc732488c326b7d7df86c209cfb23b6ee606d9859dccfff3',
            'review Q74 setup before reusing it')
    start = text[:text.index('\t\tfmt.Printf("Q74 ')]
    observer = (HERE/'observer.go.in').read_text()
    start = start.replace('import (', 'import (\n\t"crypto/sha256"\n\t"math"')
    start = start.replace('TestQ74', 'TestBirth')
    start = start[:start.index('\tdefs :=')] + '''\tgfx = birthSink{}
    p0, _ := strconv.Atoi(os.Getenv("SEAT"))
    slot, _ := strconv.Atoi(os.Getenv("SLOT"))
    defs := [2]string{os.Getenv("CONTROL"), os.Getenv("CONTROL")}
    defs[p0] = os.Getenv("SUBJECT")
    gap := 80
    sys.xmin, sys.xmax = -600, 600
''' + start[start.index('\tfor i, def := range defs'):]
    start = start.replace('gi.palno = 1', '''gi.palno = 1
        if i == p0 { gi.palno = int32(slot) }
        c.loadPalettes()''')
    start = start.replace('c.prepareNextRound()', '''c.prepareNextRound()
        gi := c.gi()
        gi.palettedata.palList.ResetRemap()
        c.remapPal(c.getPalfx(), [2]int32{1, 1}, [2]int32{1, gi.palno})
        observeBirth(t, c, i)''')
    start = start[:start.index('\tif long ||')] + start[start.index('\ta, d :='):]
    return start+observer


def install(archives, out, name):
    paths = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == PACKS[name]]
    require(len(paths) == 1, 'missing or ambiguous authorized archive for '+name)
    _, _, _, prov = archive_inputs(paths[0])
    with ZipFile(paths[0]) as archive:
        for item in archive.infolist():
            if item.is_dir():
                continue
            target = out/'chars'/name/item.filename
            require(target.resolve().is_relative_to(out/'chars'/name), 'invalid member')
            target.parent.mkdir(exist_ok=True, parents=True)
            with target.open('xb') as stream:
                stream.write(archive.read(item))
    return str(Path('chars')/name/prov['definition'])


def verify_control(out):
    h = sha256()
    paths = sorted(out.glob('control-*.log'))
    require(len(paths) == 8, 'incomplete dual-seat observations')
    for path in paths:
        for row in path.read_bytes().splitlines():
            if row.startswith((b'BIRTH ', b'STEP ')):
                h.update(row+b'\n')
    require(h.hexdigest() == '638d714f3097527350b96639c3b4367ad359f8b2e60b459c929d17d9cfcece51',
            'changed control observations')
    print('control 8 runs, 2104 native steps', h.hexdigest())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('engine', 'archives', 'out'):
        parser.add_argument('--'+key, type=Path, required=True)
    parser.add_argument('--terry', action='store_true', help='Also observe the original opening against the control')
    args = parser.parse_args()
    out = args.out.resolve()
    require(not any(out.is_relative_to(p.resolve()) for p in (ROOT, args.engine, args.archives)), 'private output required')
    out.mkdir(mode=0o700)
    control = install(args.archives, out, 'CloneZero2000')
    runs = [('control', control, (1, 2, 7, 12))]
    if args.terry:
        runs.append(('terry', install(args.archives, out, 'Terry98'), (1, 2, 4, 12)))
    copy_engine(args.engine.resolve(), out)
    (out/'src/birth_test.go').write_text(probe())
    subprocess.run(['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-o', 'Birth.test', './src'], cwd=out, check=True)
    for role, subject, slots in runs:
        for slot in slots:
            for seat in (0, 1):
                env = dict(os.environ, SUBJECT=subject, CONTROL=control, SLOT=str(slot), SEAT=str(seat),
                           ROLE=role, NOEXTRA='0')
                path = out/f'{role}-{slot}-{seat}.log'
                with path.open('xb') as stream:
                    subprocess.run([str(out/'Birth.test'), '-test.run', '^TestBirth$', '-test.v'], cwd=out,
                                   stdout=stream, stderr=subprocess.STDOUT, check=True, env=env)
                rows = path.read_bytes().splitlines()
                require(sum(row.startswith(b'BIRTH ') for row in rows) == 2 and
                        len([row for row in rows if row.startswith(b'STEP ')]) ==
                        (166 if role == 'control' and slot <= 2 else 360), 'bad observer length')
                print(path.name, sha256(path.read_bytes()).hexdigest())
        if role == 'control':
            verify_control(out)


if __name__ == '__main__':
    main()
