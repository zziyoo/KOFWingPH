"""Physical near normal, recovery and a fresh direct or cancelled throw.

Reuse the Q98 observer and the two installed, hash-checked Q92 owner banks.
No state, coordinates, power or command buffer is injected between attacks.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from unittest.mock import patch
import gzip
import sys

from native import ROOT, launch, verify_owners
sys.path.insert(0, str(ROOT / 'tools/Q98/native'))
import follow

Q92 = follow.probe.check
ROUTES = ((34, 68), (40, 80))
CROSSED = ((34, 80), (40, 68))
CROSS_PINS = ('05af4da4d91abbd6d5a8ffcb590a76081881eeb61b36c533498318263446e700',
              '7f49ef22f2f241315704e16968b30f32af8c2fd7589bb055dea96ac6b956f4ad')
PINS = ('e5d6b10c0c13f6b8335da47d2c99b5c0d35091a7bb7cb4e481644dd179d95eaf',
        '0c0764e6488cc7900e81f4cbad9a140d8c49b2f5d87be2103e4743549f93daca')


def source(observe=True):
    code = follow.source(observe)
    marker = 'for tick<461 {'
    if code.count(marker) != 1 or code.count('i:=tick-209') != 1:
        raise ValueError('changed Q98 harness')
    code = code.replace(marker, '''
        delay,err:=strconv.Atoi(os.Getenv("Q269WAIT"))
        if err!=nil || delay<1 {t.Fatal("invalid wait")}
        for i:=0;i<delay;i++ {
            var key InputBits
            if i==0 {key=IB_A}
            step(0,key)
        }
        if a.ss.no!=0 || d.ss.no!=0 || !a.ctrl() || !d.ctrl() {t.Fatal("incomplete normal recovery")}
        for tick<461+delay {''')
    for token in ('i:=tick-209','tick==396','tick>=396','tick<400','tick==402'):
        code = code.replace(token, token.replace('tick','(tick-delay)'))
    return code


def build(engine, builds):
    builds.mkdir(mode=0o700, parents=True)
    # The stock builder installs character files after Go has compiled.
    # Defer that step to launch() to avoid another copy of the private ZIPs.
    with patch.object(Q92, 'probe_source', source), patch.dict(Q92.Q86['SOURCES'], copy_owners=lambda *_: None):
        for tag in ('observer', 'plain'):
            Q92.build(builds/tag, engine, None, tag == 'observer')
            print(tag, sha256((builds/tag/'Q92Native.test').read_bytes()).hexdigest(), flush=True)


def run(out, builds=None, owners=None, cross=False):
    if builds:
        verify_owners(owners)
        if out.is_relative_to(ROOT) or out.exists():
            raise ValueError('new private directory required')
        out.mkdir(mode=0o700, parents=True)
    digest = [sha256(), sha256()]
    count = 0
    for gap, wait in (CROSSED if cross else ROUTES):
        for z in (0,1):
            for mode in ('direct','cancel'):
                rows = []
                for n, tag in enumerate(('observer', 'plain')):
                    case = ('kriz', z, mode, gap, 'none')
                    path = out / f'{tag}-{z}-{mode}-{gap}.log.gz'
                    if builds:
                        raw = launch(builds/tag, case, owners, {'Q269WAIT': str(wait)})
                        with path.open('xb') as stream:
                            stream.write(gzip.compress(raw, mtime=0))
                    lines = gzip.decompress(path.read_bytes()).splitlines()
                    trace = [line for line in lines if line.startswith(b'Q80 ')]
                    if lines[-1]!=b'PASS' or len(trace)!=461+wait:
                        raise ValueError('unfinished bridge ' + path.name)
                    digest[n].update(b'\n'.join(trace)+b'\n')
                    rows.append(trace)
                if [r.partition(b' snd=')[0]+b' snd=' for r in rows[0]]!=rows[1]:
                    raise ValueError('bridge observer drift')
                count += len(rows[0])
    values=tuple(d.hexdigest() for d in digest)
    print('bridge', count, 'frames/build', *values)
    pins = CROSS_PINS if cross else PINS
    if values != pins:
        raise ValueError('native bridge differs')


if __name__=='__main__':
    p=ArgumentParser()
    for name in ['engine','builds','chars','out']:
        p.add_argument('--'+name,type=lambda x: Path(x).resolve())
    p.add_argument('--cross',action='store_true',help='exchange the waits, keeping both original distances')
    a=p.parse_args()
    if a.engine:
        if not a.builds or a.builds.is_relative_to(ROOT):
            p.error('private build directory required')
        build(a.engine,a.builds)
    if a.out:
        if bool(a.builds)!=bool(a.chars):
            p.error('specify builds and chars together for collection')
        run(a.out, a.builds, a.chars, a.cross)
