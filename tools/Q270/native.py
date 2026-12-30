"""Native sweep probe for both source owners. Observations are never Core inputs."""
from pathlib import Path
from argparse import ArgumentParser
import runpy
import os
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[2]
Q92 = runpy.run_path(str(ROOT / 'tools/Q92/native/check.py'))


def probe_source(observe):
    code = Q92['probe_source'](observe)
    def change(old, new):
        nonlocal code
        if code.count(old) != 1:
            raise ValueError('unexpected inherited harness: ' + old[:40])
        code = code.replace(old, new)

    change('"dy": IB_Y}', '"dy": IB_Y, "db": IB_B}')
    change('move == "dx" || move == "da" || move == "dy"',
           'move == "dx" || move == "da" || move == "dy" || move == "db"')
    change('i < 231;', 'i < 300;')
    # Record both receiver clocks even when the sweep is blocked or misses.
    change('fmt.Printf(" pred=%d snd=%s\\n",pred,cues)',
           '''for n, c := range []*Char{a,d} {
            fmt.Printf(" trip%d=%d/%t/%d/%d", n, c.ghv.down_recovertime, c.ghv.fall_recover,
                c.ghv.fall_recovertime,c.ghv.fall_time)
            if os.Getenv("Q270WAKE")=="1" {
                fmt.Printf(" wake%d=%d/%d/%d/%d",n,c.hitby[0].flag,c.hitby[0].time,c.hitby[1].flag,c.hitby[1].time)
            }
        }
        fmt.Printf(" pred=%d snd=%s\\n",pred,cues)''')
    # Retain normal inputs, then ask the same source owner to act again only
    # after both players return to controllable idle; no direct state changes.
    change('if i >= 110 && a.ss.no == 0 && d.ss.no == 0 && a.ctrl() && d.ctrl() && a.ss.time >= 4 && d.ss.time >= 4 {\n\t\t\treturn',
           '''if i >= 110 && a.ss.no == 0 && d.ss.no == 0 && a.ctrl() && d.ctrl() && a.ss.time >= 4 && d.ss.time >= 4 {
            if actor==a {step(IB_X,0)} else {step(0,IB_X)}
            for j:=0;j<55;j++ {step(0,0)}
            if !a.ctrl() || !d.ctrl() || a.ss.no!=0 || d.ss.no!=0 {t.Fatal("not recovered after next attack")}
            return''')
    return code


def build(parent, engine, archives, observe):
    parent.mkdir(mode=0o700)
    Q92['Q86']['SOURCES']['copy_engine'](engine, parent)
    probe = parent/'src/q270_test.go'
    probe.write_text(probe_source(observe), encoding='utf-8')
    subprocess.run(['gofmt','-w',str(probe)], cwd=parent, check=True)
    args=['go','test','-buildvcs=false','-vet=off','-c','-o','Q270Native.test']
    if observe:
        import json
        native=parent/'src/char.go'
        text=native.read_text()
        marker='func (c *Char) playSound(params *PlaySndParams) {'
        if text.count(marker)!=1:
            raise ValueError('unverified sound entry')
        overlay=parent/'sound-observer.go'
        overlay.write_text(text.replace(marker,'var q92Observe func(*Char,*PlaySndParams)\n\n'+marker+'\n if q92Observe!=nil {q92Observe(c,params)}'))
        (parent/'overlay.json').write_text(json.dumps({'Replace':{str(native):str(overlay)}}))
        args.append('-overlay=overlay.json')
    subprocess.run([*args,'./src'],cwd=parent,check=True)
    Q92['Q86']['SOURCES']['copy_owners'](archives,parent)


def capture(build, owner, seat, gap, guard, wake=False):
    with TemporaryDirectory() as path:
        cwd=Path(path)
        for part in ('data','chars'):
            (cwd/part).symlink_to(build/part,target_is_directory=True)
        env=dict(os.environ,SWAP=str(1-seat),NOEXTRA='0',Q92ACTOR=owner,
                 Q92GAP=str(gap),Q92MOVE='db',Q92GUARD=guard,GOMAXPROCS='1',Q270WAKE=str(int(wake)))
        return subprocess.run([build/'Q270Native.test','-test.run','^TestQ92$','-test.v'],
                              cwd=cwd,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)


def paired_capture(observer, plain, out, wake=False):
    """Capture the same input cases in two independently built native probes."""
    from hashlib import sha256
    import gzip
    import re
    if out.exists() or out.is_relative_to(ROOT) or observer == plain:
        raise ValueError("fresh private outputs and separate builds required")
    out.mkdir(mode=0o700)
    directories = [out / tag for tag in ("observer", "plain")]
    for d in directories:
        d.mkdir(mode=0o700)
    cases = frames = 0
    digest = sha256()
    for owner in ("zero", "kriz"):
        for seat in (0, 1):
            for gap, guard in (((40,"none"),) if wake else ((40,"none"),(40,"high"),(40,"low"),
                               (70,"none"),(118,"none"),(150,"none"))):
                name = f"{owner}-{seat}-{gap}-{guard}.gz"
                rows = []
                for build, directory in zip((observer, plain), directories, strict=True):
                    result = capture(build, owner, seat, gap, guard,wake=wake)
                    with (directory / name).open("xb") as stream:
                        stream.write(gzip.compress(result.stdout, mtime=0))
                    if result.returncode != 0 or result.stdout.splitlines()[-1] != b"PASS":
                        raise ValueError("native route failed: " + name)
                    rows.append([re.sub(rb" snd=.*$", b"", line)
                                 for line in result.stdout.splitlines() if line.startswith(b"Q80 ")])
                if rows[0] != rows[1] or not rows[0]:
                    raise ValueError("native observer changed execution: " + name)
                cases += 1
                frames += len(rows[0])
                digest.update(b"\n".join(rows[0])+b"\n")
    return cases,frames,digest.hexdigest()


if __name__=='__main__':
    p=ArgumentParser()
    p.add_argument('--engine',type=Path,required=True)
    p.add_argument('--archives',type=Path,required=True)
    p.add_argument('--out',type=Path,required=True)
    p.add_argument('--plain',action='store_true')
    a=p.parse_args()
    if a.out.resolve().is_relative_to(ROOT):
        p.error('private output only')
    build(a.out.resolve(),a.engine.resolve(),a.archives.resolve(),not a.plain)
