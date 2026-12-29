"""Compile upstream unaltered, then compile and run only a synthetic package test."""
import argparse
from hashlib import sha256
from itertools import product
import json
import os
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory

import linux_deps
import manifest

HERE = Path(__file__).resolve().parent
TOOLCHAIN = 'go1.27.0'
TEST = 'public_probe_test.go'
PROFILES = (('fixed', 160, 1000), ('fixed', 160, 120), ('fixed', 145, 1000),
            ('fixed', 600, 1000), ('action', 600, 1000), ('action', 600, 120))


def check_inputs(source, test=None):
    files = {p.relative_to(source).as_posix(): p.read_bytes() for p in source.rglob('*') if p.is_file()}
    if test is not None and files.pop('src/' + TEST, None) != test:
        raise ValueError('Changed test input')
    manifest.verify(files)


def run(engine, work, go, sysroot, cache):
    if any(p.is_relative_to(root) for p in (work, cache) for root in (engine, manifest.ROOT, sysroot)):
        raise ValueError('Keep work and cache outside the source trees and sysroot')
    if sha256((sysroot / 'packages.json').read_bytes()).hexdigest() != linux_deps.LOCK_SHA:
        raise ValueError('Expected a completed linux_deps.py sysroot')
    work.mkdir(mode=0o700)
    source = work / 'source'
    report = manifest.export(engine, source)
    home = work / 'home'
    home.mkdir()
    cache.mkdir(mode=0o700, exist_ok=True)
    env = dict(PATH=os.environ['PATH'], HOME=str(home), TMPDIR=str(work), LC_ALL='C',
               GOENV='off', GOWORK='off', GOTOOLCHAIN=TOOLCHAIN, GOPATH=str(cache),
               GOCACHE=str(cache / 'build'), GOPROXY='https://proxy.golang.org',
               SDL_AUDIODRIVER='dummy', SDL_VIDEODRIVER='dummy', **linux_deps.flags(sysroot))
    for key in ('HTTP_PROXY', 'HTTPS_PROXY', 'NO_PROXY', 'SSL_CERT_FILE', 'SSL_CERT_DIR'):
        if key in os.environ:
            env[key] = os.environ[key]

    def build(*args):
        subprocess.run([go, *args], check=True, cwd=source, env=env)

    version = subprocess.check_output([go, 'env', 'GOVERSION'], cwd=source, env=env, text=True).strip()
    if version != TOOLCHAIN:
        raise ValueError('Unexpected Go compiler ' + version)
    report['go'] = version
    build('mod', 'download')
    build('mod', 'verify')
    check_inputs(source)
    env['GOPROXY'] = 'off'
    flags = ['-p', '4', '-trimpath', '-buildvcs=false', '-mod=readonly']
    print('Building the original 98-file input', flush=True)
    build('build', *flags, '-o', work / 'Ikemen', './src')
    check_inputs(source)
    test = (HERE / 'probe_test.go.in').read_bytes()
    with (source / 'src' / TEST).open('xb') as file:
        file.write(test)
    binary = work / 'public.test'
    build('test', *flags, '-vet=off', '-c', '-o', binary, './src')
    check_inputs(source, test)
    report['probeSha256'] = sha256(test).hexdigest()

    cases = 0
    for seat, large, (clock, screen, stage) in product((0, 1), (0, 1), PROFILES):
        case = dict(TICK_SOURCE=clock, SUBJECT_SEAT=str(seat), LARGE_SEAT=str(large),
                    SCREEN_LIMIT=str(screen), STAGE_BOUND=str(stage))
        # A second fresh process must satisfy all assertions with the same setup.
        for _ in range(2):
            with TemporaryDirectory(dir=work) as tmp:
                shutil.copytree(source / 'data', Path(tmp) / 'data')
                result = subprocess.run([binary, '-test.run=^TestPublicStageClock$', '-test.timeout=20s'],
                                        env={**env, **case}, cwd=tmp, timeout=30,
                                        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
                lines = result.stdout.splitlines()
                if result.returncode or lines.count('PUBLIC_NATIVE_OK') != 1 or lines[-1:] != ['PASS']:
                    raise RuntimeError(f'Public native probe failed {case}\n{result.stdout[-2000:]}')
                cases += 1
    check_inputs(source, test)
    return dict(report, runs=cases, profiles=PROFILES)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--engine', required=True, type=Path)
    parser.add_argument('--work', required=True, type=Path, help='fresh temporary build directory')
    parser.add_argument('--sysroot', required=True, type=Path, help='output of linux_deps.py')
    parser.add_argument('--go', required=True, type=Path, help='absolute Go bootstrap executable')
    parser.add_argument('--cache', type=Path, help='trusted private Go cache, defaults to WORK/go')
    args = parser.parse_args()
    os.umask(0o077)
    receipt = run(args.engine.resolve(), args.work.resolve(), args.go.resolve(),
                  args.sysroot.resolve(), (args.cache or args.work/'go').resolve())
    print(json.dumps(receipt, sort_keys=True))


if __name__ == '__main__':
    main()
