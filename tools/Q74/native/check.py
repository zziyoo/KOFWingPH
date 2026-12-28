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


def run_cases(out, profile):
    folder = out/profile
    folder.mkdir()
    groups = {'short': [], 'edges': [], 'long': []}
    runs = (('kriz', 'hit'), ('kriz', 'low'), ('kriz', 'stand'), ('zero', 'hit'),
            ('kriz', 'late'), ('zero', 'late'), ('zero', 'switch'), ('long', 'round'))
    for actor, mode in runs:
        for seat in (0, 1):
            long = actor == 'long'
            owner = int(actor != 'kriz')
            gap = 45 if long else 80 if owner and mode == 'hit' else 70
            variables = dict(os.environ, SWAP=str(seat ^ owner), ZERO=str(owner), MODE=mode,
                             GAP=str(gap), NOEXTRA=str(int(profile == 'noextra')), Q74LONG=str(int(long)))
            log = folder/f'{actor}-{seat}-{mode}.log'
            with log.open('xb') as stream:
                subprocess.run([str(out/'Q74Native.test'), '-test.run', '^TestQ74$', '-test.v'],
                               cwd=out, env=variables, stdout=stream, stderr=subprocess.STDOUT, check=True)
            group = 'long' if long else 'edges' if mode in ('late', 'switch') else 'short'
            groups[group].append(log)
    groups['all'] = [path for paths in groups.values() for path in paths]
    reports = {}
    for key, logs in groups.items():
        digest = sha256()
        count = 0
        for path in sorted(logs):
            rows = [s for s in path.read_bytes().splitlines() if s.startswith(b'Q74 ')]
            if len(rows) != (467 if path.name.startswith('long-') else 250):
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
    args = parser.parse_args()
    out = args.out.resolve()
    if any(out.is_relative_to(p) for p in (Path(__file__).resolve().parents[3],
                                             args.engine.resolve(), args.archives.resolve())):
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


if __name__ == '__main__':
    main()
