"""Reproduce Q74's byte inventory from official Git blobs, with no collector imports."""
import argparse
from hashlib import sha256
import json
from pathlib import Path, PurePosixPath
import subprocess

REVISION = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
PIN = 'a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb'
COMMON = ('common.air', 'common.cmd', 'common.const', 'common1.cns.zss',
          'action.zss', 'demo.zss', 'dizzy.zss', 'functions.zss', 'guardbreak.zss',
          'score.zss', 'system.zss', 'tag.zss', 'training.zss')
PATTERNS = ('src/*.go', 'src/resources/*.ini', 'src/shaders/*.glsl', 'src/shaders/*.spv')
EXPLICIT = {'go.mod', 'go.sum', *('data/' + name for name in COMMON)}
ROOT = Path(__file__).resolve().parents[2]


def inventory(files: dict[str, bytes]) -> str:
    lines = ''.join(sha256(files[k]).hexdigest() + '  ' + k + '\n' for k in sorted(files))
    return sha256(lines.encode()).hexdigest()


def verify(files: dict[str, bytes]) -> None:
    if len(files) != 98 or inventory(files) != PIN:
        raise ValueError('Expected exactly the Q74 native inventory at ' + REVISION)


def snapshot(engine: Path) -> tuple[dict[str, bytes], dict]:
    """Require a pinned engine. Only bytes returned by cat-file can enter the build."""
    def git(*args):
        return subprocess.check_output(['git', '--no-replace-objects', '-C', engine, *args])

    if git('rev-parse', '--verify', 'HEAD').decode().strip() != REVISION:
        raise ValueError('Expected official Ikemen GO checkout at ' + REVISION)
    names = git('ls-tree', '-rz', '--name-only', REVISION, '--', 'src').decode().split('\0')
    # Anchor each pattern at repository root. Match the nonrecursive Q74 globs.
    paths = EXPLICIT | {name for name in names if any(
        PurePosixPath('/' + name).match('/' + glob) for glob in PATTERNS)}
    files = {name: git('cat-file', 'blob', REVISION + ':' + name) for name in sorted(paths)}
    verify(files)
    selected = EXPLICIT | {p.relative_to(engine).as_posix() for g in PATTERNS for p in engine.glob(g)}
    if paths != selected:
        raise ValueError('Missing or extra checkout files in the Q74 globs')
    checkout = {}
    different = []
    for name, raw in files.items():
        path = engine / name
        if not path.is_file() or path.resolve() != engine.resolve() / name:
            raise ValueError('Missing or linked input ' + name)
        disk = checkout[name] = path.read_bytes()
        if disk != raw:
            # Report the forced checkout conversion. Do not normalize any inputs.
            if name != 'data/common.cmd' or disk != raw.replace(b'\n', b'\r\n'):
                raise ValueError('Unreviewed worktree difference in ' + name)
            different.append(dict(path=name, lf=raw.count(b'\n'), gitBytes=len(raw),
                                  checkoutBytes=len(disk), gitSha256=sha256(raw).hexdigest(),
                                  checkoutSha256=sha256(disk).hexdigest()))
    return files, dict(revision=REVISION, files=len(files), q74=PIN,
                       checkout=inventory(checkout), differences=different)


def export(engine: Path, out: Path) -> dict:
    """Write to a fresh directory outside both repositories, never the checkout."""
    dest = out.resolve()
    if any(dest.is_relative_to(p.resolve()) for p in (engine, ROOT)):
        raise ValueError('Use a fresh output outside both repositories')
    files, report = snapshot(engine)
    out.mkdir(mode=0o700)
    for name, raw in files.items():
        target = out / name
        target.parent.mkdir(parents=True, exist_ok=True)
        with target.open('xb') as stream:
            stream.write(raw)
        target.chmod(0o400)
    verify({k: (out / k).read_bytes() for k in files})
    return report


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--engine', required=True, type=Path)
    parser.add_argument('--export', type=Path, help='new directory for verified source bytes only')
    args = parser.parse_args()
    receipt = export(args.engine, args.export) if args.export else snapshot(args.engine)[1]
    print(json.dumps(receipt, sort_keys=True))
