"""Sequential real input after recovery, with and without controller instrumentation."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
import gzip
import json
import os
import subprocess

from native import ROOT, Q92, verify_owners

SOURCES = Q92['Q86']['SOURCES']

# Lowercase attacks belong to the peer, uppercase to the owned player.
# The guard argument applies to the first command only.
SEQUENCES = '''
    if a.ss.no!=5900 || d.ss.no!=5900 || a.life!=1500 || d.life!=1200 {
        t.Fatal("invalid round start")
    }
    for sys.roundState()!=2 || !a.ctrl() || !d.ctrl() {step(0,0)}
    for i:=0;i<4;i++ { step(0,0) }
    for turn, key := range os.Getenv("Q269KEYS") {
        if !a.ctrl() || !d.ctrl() || a.ss.no!=0 || d.ss.no!=0 {
            t.Fatal("not recovered",turn)
        }
        peer = key>='a'
        def := d
        if peer { def=a }
        attack:=map[rune]InputBits{'a':IB_A,'b':IB_B,'y':IB_Y,'A':IB_A,'Y':IB_Y}[key]
        if attack==0 {t.Fatal("unknown key")}
        for i:=0;i<80;i++ {
            var button,guard InputBits
            if i==0 {button=attack}
            mode:=os.Getenv("Q92GUARD")
            if turn==0 && mode!="none" && i<24 {
                guard=IB_PR
                if def.facing>0 {guard=IB_PL}
                if mode=="low" && i>0 {guard|=IB_PD}
            }
            if peer {step(guard,button)} else {step(button,guard)}
        }
    }
    if !a.ctrl() || !d.ctrl() || a.ss.no!=0 || d.ss.no!=0 {t.Fatal("not recovered")}
}
var q269Observe func(*Char,string)
'''


def source():
    base = Q92['probe_source'](False)
    head, tail = base.split('q92Action(t,a,d,step)')
    extra = tail[tail.index('func q92Collision'):tail.index('func q92Action')]
    head = head.replace('cues := ""', '''peer:=true
        fired:=""
        q269Observe=func(c *Char,kind string) {
            if c==d && c.ss.no>=200 && c.ss.no<500 {
                if fired!="" {fired+="/"}
                fired+=kind
            }
        }
        cues := ""''')
    head = head.replace('cues = ""', 'cues = "";fired=""')
    head = head.replace('if os.Getenv("Q92ACTOR")=="kriz"', 'if peer')
    head = head.replace('sys.globalCollision()', '''
        observed:=fmt.Sprintf("%g/%g/%g/%g/%d/%d/%d/%d/%d/%d",
            d.widthPlayer[0],d.widthEdge[0],a.pos[0],d.pos[0],d.hitby[0].flag,d.hitby[0].time,
            d.moveContact(),d.moveHit(),d.anim.drawidx+1,a.anim.drawidx+1)
        sys.globalCollision()''')
    head = head.replace('fmt.Printf(" pred=', '''fmt.Printf(" ground=%s/%d/%d fired=%s",observed,d.moveContact(),d.moveHit(),fired)
        fmt.Printf(" pred=''')
    return head + SEQUENCES + extra


def build(engine, parent, tag):
    folder = parent / tag
    folder.mkdir(mode=0o700, parents=True)
    SOURCES['copy_engine'](engine, folder)
    probe = folder / 'src/q269_test.go'
    probe.write_text(source())
    subprocess.run(['gofmt', '-w', str(probe)], check=True)
    args = ['go', 'test', '-buildvcs=false', '-vet=off', '-c', '-o', 'Chain.test']
    if tag == 'observer':
        bytecode = folder / 'src/bytecode.go'
        text = bytecode.read_text()
        for name in ('width', 'hitDef', 'hitBy'):
            marker = 'func (sc ' + name + ') Run(c *Char, _ []int32) bool {'
            if text.count(marker) != 1:
                raise ValueError('controller identity')
            text = text.replace(marker, marker + '\n if q269Observe!=nil {q269Observe(c,"' + name + '")}')
        overlay = folder / 'bytecode-observer.go'
        overlay.write_text(text)
        (folder / 'overlay.json').write_text(json.dumps({'Replace': {str(bytecode): str(overlay)}}))
        args.append('-overlay=overlay.json')
    subprocess.run([*args, './src'], cwd=folder, check=True)
    print('built', tag, sha256((folder/'Chain.test').read_bytes()).hexdigest(), flush=True)


def capture(folder, owners, seat, keys, gap, guard):
    with TemporaryDirectory() as cwd:
        (Path(cwd)/'data').symlink_to(folder/'data', target_is_directory=True)
        (Path(cwd)/'chars').symlink_to(owners, target_is_directory=True)
        env = dict(os.environ, SWAP=str(1-seat), NOEXTRA='0', Q269KEYS=keys,
                   Q92GAP=str(gap), Q92GUARD=guard, GOMAXPROCS='1')
        result = subprocess.run([folder/'Chain.test', '-test.run', '^TestQ92$', '-test.v'],
                                env=env, cwd=cwd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        if result.returncode:
            raise ValueError('uncontrolled native return in '+keys)
        return result.stdout


ROUTES = (('aAbA', 40, 'none'), ('yybA', 52, 'none'), ('bAyb', 52, 'high'),
          ('bAyb', 52, 'low'), ('bybA', 118, 'none'), ('bybA', 124, 'none'))
EXPECTED = ('8943d004cf6d2ac5d8cc5a43d530d87c3f15b147ebc3d207a2f8c6f2f311d322',
            '8b2b9b28a35a96a150008ac2eae01c40d23f814ea8f3bfc982e32f95fccc5818')


def collect(out, builds=None, owners=None):
    if builds:
        verify_owners(owners)
        if out.is_relative_to(ROOT) or out.exists():
            raise ValueError('fresh private output required')
        out.mkdir(mode=0o700, parents=True)
    digest = [sha256(), sha256()]
    count = 0
    for keys, gap, guard in ROUTES:
        for seat in (0, 1):
            history = []
            for i, tag in enumerate(('observer', 'plain')):
                name = f'{tag}-{seat}-{keys}-{gap}-{guard}.log.gz'
                path = out / name
                if builds:
                    raw = capture(builds/tag, owners, seat, keys, gap, guard)
                    with path.open('xb') as f:
                        f.write(gzip.compress(raw, mtime=0))
                lines = gzip.decompress(path.read_bytes()).splitlines()
                rows = [x for x in lines if x.startswith(b'Q80 ')]
                if len(rows)!=209+80*len(keys) or lines[-1]!=b'PASS':
                    raise ValueError('native completion ' + name)
                digest[i].update(b'\n'.join(rows)+b'\n')
                history.append([r.split(b' fired=')[0]+b' pred='+r.split(b' pred=')[1] for r in rows])
            if history[0] != history[1]:
                raise ValueError('observer mismatch ' + name)
            count += len(rows)
    actual = tuple(d.hexdigest() for d in digest)
    print('two sequential builds', count, 'ticks/build', *actual)
    if actual != EXPECTED:
        raise ValueError('native sequential evidence drift')


if __name__ == '__main__':
    p = ArgumentParser()
    p.add_argument('--engine', type=Path)
    p.add_argument('--builds', type=Path)
    p.add_argument('--chars', type=Path, help='private matching Q92 chars directory')
    p.add_argument('--out', type=Path)
    a = p.parse_args()
    if a.engine:
        if not a.builds or a.builds.resolve().is_relative_to(ROOT):
            p.error('private build root required')
        for tag in ('observer','plain'):
            build(a.engine.resolve(), a.builds.resolve(), tag)
    if a.out:
        if bool(a.builds)!=bool(a.chars):
            p.error('supply builds and chars for capture, neither for verification')
        collect(a.out.resolve(), a.builds.resolve() if a.builds else None, a.chars.resolve() if a.chars else None)
