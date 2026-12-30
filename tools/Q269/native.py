"""Repeat the Q92 harness in private directories. No observation is a Core input."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
import gzip
import os
import runpy
import subprocess

ROOT = Path(__file__).resolve().parents[2]
Q92 = runpy.run_path(str(ROOT / 'tools/Q92/native/check.py'))


def verify_owners(chars):
    # The 36 installed members selected by Q74.copy_owners, independently
    # matched against both original ZIPs, including paths and byte contents.
    members = sorted((p.relative_to(chars).as_posix(), sha256(p.read_bytes()).hexdigest())
                     for p in chars.rglob('*') if p.is_file())
    listing = ''.join(value + '  ' + name + '\n' for name, value in members)
    if sha256(listing.encode()).hexdigest() != '09ec7997f9810af92fefdfb7f04eb0dce21167c1a520d885ca078b7963ed1f8c':
        raise ValueError('unverified owner bank')


# Entries encode physical buttons, initial separation and guard attempts only.
# Include same-button competition at 50 and counterpart punches as controls.
def cases():
    for key, gaps, guarded in [
        ('a', (34, 40, 51, 52), (40, 51)),
        ('y', (51, 52, 57, 58, 62, 63, 70, 110, 118, 123, 124), (50, 52, 70)),
        ('b', (51, 52, 70, 92, 118, 123, 137, 138), (50, 52, 92)),
    ]:
        for gap in dict.fromkeys((*gaps, *guarded)):
            for guard in (('none', 'high', 'low') if gap in guarded else ('none',)):
                for seat in (0, 1):
                    yield 'kriz', seat, key, gap, guard
    for seat in (0, 1):
        yield 'zero', seat, 'y', 40, 'none'
        yield 'zero', seat, 'dx', 70, 'low'


def launch(build, case, owners=None, extra=None):
    actor, seat, key, gap, guard = case
    with TemporaryDirectory() as cwd:
        for part in ('data', 'chars'):
            source = owners if part == 'chars' and owners else build / part
            (Path(cwd) / part).symlink_to(source, target_is_directory=True)
        env = dict(os.environ, SWAP=str(1 - seat), NOEXTRA='0', Q92ACTOR=actor, Q92GAP=str(gap),
                   Q92MOVE=key, Q92GUARD=guard, GOMAXPROCS='1')
        env.update(extra or {})
        result = subprocess.run([build / 'Q92Native.test', '-test.run', '^TestQ92$', '-test.v'],
                                cwd=cwd, env=env, check=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        return result.stdout


def verify(out, builds):
    def collect(path, case, build):
        if build:
            # Exclusive output. Preserve raw native warnings and unfiltered rows privately.
            raw = launch(build, case)
            with path.open('xb') as f:
                f.write(gzip.compress(raw, mtime=0))
        with TemporaryDirectory() as tmp:
            log = Path(tmp) / path.stem
            log.write_bytes(gzip.decompress(path.read_bytes()))
            return Q92['observations'](log, *case)

    if builds:
        if out.is_relative_to(ROOT) or out.exists() or builds[0] == builds[1]:
            raise ValueError('use a fresh private output and independent Q92 observer/plain builds')
        for build in builds:
            verify_owners(build/'chars')
        for folder in ('observer', 'plain'):
            (out / folder).mkdir(mode=0o700, parents=True)
    digests = [sha256(), sha256()]
    total = 0
    for case in cases():
        name = '-'.join(map(str, case)) + '.log.gz'
        a, b = [collect(out / folder / name, case, builds[i] if builds else None)
                for i, folder in enumerate(('observer', 'plain'))]
        if a[1] != b[1] or [row.split(b' snd=')[0] + b' snd=' for row in a[0]] != b[0]:
            raise ValueError('independent native observations differ at ' + name)
        for i, (rows, _) in enumerate((a,b)):
            digests[i].update(b'\n'.join(rows) + b'\n')
        total += len(a[0])
    actual = tuple(d.hexdigest() for d in digests)
    print('dual native', total // 320, 'routes', total, 'ticks/build', *actual)
    if actual != EXPECTED:
        raise ValueError('Q92 source builds, loader or trajectory drift')


EXPECTED = ("41b3a4b3ee777acc37f6276011ad2bf24022196caeaa206cfe1187a21a1ab5b8",
            "e49cf9ff259817ff940e5988dab06fb1369cd6e6e65f2a2212d32d158034b18e")
if __name__ == '__main__':
    parser = ArgumentParser()
    parser.add_argument('--out', type=Path, required=True)
    parser.add_argument('--builds', type=Path, nargs=2, metavar=('OBSERVER', 'PLAIN'))
    args = parser.parse_args()
    verify(args.out.resolve(), [p.resolve() for p in args.builds] if args.builds else None)
