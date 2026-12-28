"""Private headless tests against one exact Ikemen source tree and two original archives."""
from pathlib import Path
from hashlib import sha256
from zipfile import ZipFile
import argparse
import os
import subprocess

PIN = 'a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb'
PACKS = {
    '1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4': 'zero',
    'f1f649cbe5c065cce0dad3270ed761b62a12973f4397035d356a485116dea2e2': 'kriz'
}
COMMON = ('common.air', 'common.cmd', 'common.const', 'common1.cns.zss',
          'action.zss', 'demo.zss', 'dizzy.zss', 'functions.zss', 'guardbreak.zss',
          'score.zss', 'system.zss', 'tag.zss', 'training.zss')


TURN = {'turn': '427409c37b8c7c09bf98d08d1e0577b867baf0c13aaf85f6d95ab9dc538b69cd'}
COMBINED = {'combined': '197765406799a4699ebed6f90b77c404bae28fd377c645ed7afddf1266ba9e2c'}
EXPECTED = {
    'short': '10b8d8093f185a045a7c1237a454782aaca6d2a0cb305a0eb36061417b77ef2a',
    'edges': 'fcddde9cfbbd1c69acc6b96ca132c8e476fd43586824614d18680c52e541150b',
    'long': '4f47fcd9b047c14fc37d70bb84c3c1314d41bdba03efb61ff104b2a22b106d20',
    'all': 'f918a22673b85c6c0ab7b723c0f36d13adb3505a91c3c4e1248d82ea5f0a4ff4'
}


def copy_engine(engine, out):
    src = engine/'src'
    items = [engine/'go.mod', engine/'go.sum', *src.glob('*.go'),
             *(src/'resources').glob('*.ini'), *(src/'shaders').glob('*.glsl'),
             *(src/'shaders').glob('*.spv'), *(engine/'data'/k for k in COMMON)]
    data = {p.relative_to(engine).as_posix(): p.read_bytes() for p in items}
    inventory = ''.join(sha256(data[k]).hexdigest()+'  '+k+'\n' for k in sorted(data))
    if sha256(inventory.encode()).hexdigest() != PIN:
        raise ValueError('Expected a clean Ikemen 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0 checkout')
    for key, content in data.items():
        path = out/key
        path.parent.mkdir(exist_ok=True, parents=True)
        path.write_bytes(content)


def copy_owners(archives, out):
    selected = set()
    for file in archives.iterdir():
        if not file.is_file() or file.suffix.lower() != '.zip':
            continue
        owner = PACKS.get(sha256(file.read_bytes()).hexdigest())
        if not owner:
            continue
        if owner in selected:
            raise ValueError('Duplicate owner')
        selected.add(owner)
        with ZipFile(file) as archive:
            for item in archive.infolist():
                path = Path(item.filename)
                if path.suffix.lower() not in ('.def', '.air', '.cmd', '.cns', '.sff', '.snd', '.act') and not (
                        path.suffix.lower() == '.txt' and 'ai' in path.name.lower()):
                    continue
                target = out/'chars'/owner/Path(*path.parts[1:])
                if not target.resolve().is_relative_to(out/'chars'/owner):
                    raise ValueError('Invalid member')
                target.parent.mkdir(exist_ok=True, parents=True)
                with target.open('xb') as stream:
                    stream.write(archive.read(item))
    if selected != set(PACKS.values()):
        raise ValueError('Missing source archive')


def run_cases(out, profile, suite=''):
    folder = out/suite/profile
    folder.mkdir(parents=True)
    # Character, input sequence, initial distance, digest group.
    runs = (('kriz', 'hit', 70, 'short'), ('kriz', 'low', 70, 'short'),
            ('kriz', 'stand', 70, 'short'), ('zero', 'hit', 80, 'short'),
            ('kriz', 'late', 70, 'edges'), ('zero', 'late', 70, 'edges'),
            ('zero', 'switch', 70, 'edges'), ('long', 'round', 45, 'long'))
    if suite == 'turn':
        runs = (('roll', 'turn', 34, 'turn'),)
    elif suite == 'combined':
        runs = (('long', 'cross', 49, 'combined'),)
    groups = {}
    lengths = {}
    for actor, mode, gap, group in runs:
        for seat in (0, 1):
            owner = int(actor in ('zero', 'long'))
            variables = dict(os.environ, SWAP=str(seat ^ owner), ZERO=str(owner), MODE=mode,
                             GAP=str(gap), NOEXTRA=str(int(profile == 'noextra')),
                             Q74LONG=str(int(actor == 'long')), Q74ROLL='1' if suite else '0')
            log = folder/f'{actor}-{seat}-{mode}.log'
            with log.open('xb') as stream:
                subprocess.run([str(out/'Q74Native.test'), '-test.run', '^TestQ74$', '-test.v'],
                               cwd=out, env=variables, stdout=stream, stderr=subprocess.STDOUT, check=True)
            groups.setdefault(group, []).append(log)
            lengths[log] = {'long': 467, 'turn': 291, 'combined': 507}.get(group, 250)
    if not suite:
        groups['all'] = [path for paths in groups.values() for path in paths]
    reports = {}
    for key, logs in groups.items():
        digest = sha256()
        count = 0
        for path in sorted(logs):
            rows = [s for s in path.read_bytes().splitlines() if s.startswith(b'Q74 ')]
            if len(rows) != lengths[path]:
                raise ValueError(f'Unexpected trace length for {path.name}')
            for tick, row in enumerate(rows):
                if not row.startswith(f'Q74 {tick} '.encode()):
                    raise ValueError(f'Discontinuous trace at {path.name} frame {tick}')
                digest.update(row+b'\n')
            count += len(rows)
        reports[key] = digest.hexdigest()
        print(profile, key, len(logs), count, reports[key], flush=True)
    return reports


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('engine', 'archives', 'out'):
        parser.add_argument('--'+key, type=Path, required=True)
    parser.add_argument('--roll', action='store_true', help='Also run the turn test and the combined cross-side round')
    args = parser.parse_args()
    out = args.out.resolve()
    roots = (Path(__file__).resolve().parents[3], args.engine.resolve(), args.archives.resolve())
    if any(out.is_relative_to(p) for p in roots):
        raise ValueError('A fresh private output directory outside all inputs is required')
    out.mkdir(mode=0o700)
    copy_engine(args.engine.resolve(), out)
    # Build the untouched program first. Never launch its presentation frontend.
    subprocess.run(['go', 'build', '-buildvcs=false', '-o', 'Ikemen', './src'], cwd=out, check=True)
    (out/'src/q74_test.go').write_bytes(Path(__file__).with_name('q74_test.go').read_bytes())
    subprocess.run(['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-o', 'Q74Native.test', './src'],
                   cwd=out, check=True)
    copy_owners(args.archives, out)
    for profile in ('full', 'noextra'):
        if run_cases(out, profile) != EXPECTED:
            raise ValueError(f'Unexpected observations in {profile}')
    if args.roll:
        for suite, expected in (('turn', TURN), ('combined', COMBINED)):
            for profile in ('full', 'noextra'):
                if run_cases(out, profile, suite) != expected:
                    raise ValueError(f'Unexpected {suite} observations in {profile}')


if __name__ == '__main__':
    main()
