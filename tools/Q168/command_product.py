"""Derive conservative X isolation from the full original command libraries."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/Q138'))
from session_product import PINS, ENGINE, archive_inputs, build_ir, encode, require


def compile_windows(archives, engine):
    for file, pin in ENGINE.items():
        require(sha256((engine / file).read_bytes()).hexdigest() == pin, 'engine drift')
    packages = {sha256(p.read_bytes()).hexdigest(): p for p in archives.glob('*.zip')}
    roots = []
    for pin, digest in PINS:
        src, air, missing, _ = archive_inputs(packages[pin], ikemen_root=engine, act_request='1')
        require(not missing, 'missing resources')
        commands = build_ir(src, air)['commands']
        windows = []
        for row in commands:
            fields = dict(row['entries'])
            cmd = re.sub(r'\s+', '', fields['command'])
            if re.search('[DUabcyzs]', cmd):
                continue  # buttons and axes excluded by the session
            if cmd in ('x', '/$x', '/$F', '/$B', 'F,F', 'B,B') or (
                    re.fullmatch(r'([FBx])(?:,\1){18}', cmd) and fields['time'] == '0'):
                continue  # covered by the existing edge and double-tap proof
            require(re.fullmatch(r'(?:[~/]?[FB],)+x', cmd) and int(fields['time']) > 0,
                    'unverified command in horizontal alphabet')
            windows.append(dict(line=row['line'], forward='F' in cmd, back='B' in cmd,
                                ticks=int(fields['time']) + 1))
        roots.append(dict(source=pin, program=digest, count=len(commands), windows=windows))
    return encode(dict(scope='continuous-horizontal-x-v1', roots=roots, finalLinked=False))


if __name__ == '__main__':
    parser = ArgumentParser(description=__doc__)
    for key in ('archives', 'engine', 'out'):
        parser.add_argument('--' + key, type=Path, required=True)
    args = parser.parse_args()
    require(not any(args.out.resolve().is_relative_to(p.resolve())
                    for p in (ROOT, args.engine, args.archives)), 'private output only')
    result = compile_windows(args.archives, args.engine)
    with args.out.open('xb') as stream:
        stream.write(result)
    print('commands', sha256(result).hexdigest())
