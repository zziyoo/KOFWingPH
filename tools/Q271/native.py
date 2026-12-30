"""Independent actual-input Zero far B borrowed-state observation.

Native records are observations, never gameplay inputs other than physical
button vectors. Both builds execute the original owner archives.
"""
from pathlib import Path
from argparse import ArgumentParser
from hashlib import sha256
import gzip
import json
import os
import re
import runpy
import subprocess
from tempfile import TemporaryDirectory

ROOT = Path(__file__).resolve().parents[2]
Q270 = runpy.run_path(str(ROOT / "tools/Q270/native.py"))
Q92 = Q270["Q92"]

def probe_source(observe):
    code = Q270["probe_source"](observe)
    old = 'fmt.Printf(" pred=%d snd=%s\\n",pred,cues)'
    if code.count(old) != 1:
        raise ValueError("unexpected predecessor harness")
    return code.replace(old, '''fmt.Printf(" owners=%t/%t/%t/%t",a.ss.sb.playerNo==a.playerNo,a.animPN==a.playerNo,d.ss.sb.playerNo==d.playerNo,d.animPN==d.playerNo)
        fmt.Printf(" pred=%d snd=%s\\n",pred,cues)''')

def build(out, engine, archives, observe):
    out.mkdir(mode=0o700)
    Q92["Q86"]["SOURCES"]["copy_engine"](engine, out)
    probe = out / "src/q271_test.go"
    probe.write_text(probe_source(observe), encoding="utf-8")
    subprocess.run(["gofmt", "-w", str(probe)], cwd=out, check=True)
    args = ["go", "test", "-buildvcs=false", "-vet=off", "-c", "-o", "Q271Native.test"]
    if observe:
        native = out / "src/char.go"
        marker = "func (c *Char) playSound(params *PlaySndParams) {"
        source = native.read_text()
        if source.count(marker) != 1:
            raise ValueError("unexpected sound entry")
        overlay = out / "sound-observer.go"
        overlay.write_text(source.replace(marker, "var q92Observe func(*Char,*PlaySndParams)\n\n" + marker +
                         "\n if q92Observe!=nil {q92Observe(c,params)}"))
        (out / "overlay.json").write_text(json.dumps({"Replace": {str(native): str(overlay)}}))
        args.append("-overlay=overlay.json")
    subprocess.run([*args, "./src"], cwd=out, check=True)
    Q92["Q86"]["SOURCES"]["copy_owners"](archives,out)

def capture(build,seat,gap,guard):
    with TemporaryDirectory() as path:
        cwd=Path(path)
        for part in ("data","chars"):
            (cwd/part).symlink_to(build/part,target_is_directory=True)
        env=dict(os.environ,SWAP=str(1-seat),NOEXTRA="0",Q92ACTOR="zero",
                 Q92GAP=str(gap),Q92MOVE="b",Q92GUARD=guard,GOMAXPROCS="1",Q270WAKE="1")
        return subprocess.run([build/"Q271Native.test","-test.run","^TestQ92$","-test.v"],
                              cwd=cwd,env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)

def trace_contract(rows,guard):
    fields=[{w.split(b"=",1)[0]:w.split(b"=",1)[1].split(b"/")
             for w in row.split()[2:]} for row in rows]
    def state(r,owner):return int(r[owner][0])
    attacks=[r for r in fields if state(r,b"A")==230]
    if not attacks:raise ValueError("route never reached Zero 230")
    affected=[r for r in fields if state(r,b"D") in (231,232)]
    if affected:
        if guard!="none":raise ValueError("authored M guard did not block")
        states={state(r,b"D") for r in affected}
        if states!={231,232}:raise ValueError("incomplete borrowed chain")
        if any(r[b"owners"][2]!=b"false" for r in affected):
            raise ValueError("borrowed state lacks source ownership")
        active=[r for r in affected if int(r[b"D"][1])>0]
        if not active or any(r[b"owners"][3]!=b"false" for r in active):
            raise ValueError("borrowed AIR lacks source ownership")
        after=fields[fields.index(affected[-1])+1:]
        if not any(state(r,b"D")==5120 and r[b"owners"][2]==b"true" for r in after):
            raise ValueError("SelfState did not return receiver ownership")
    return bool(affected)


def paired(observer,plain,out,extra=False):
    if out.exists() or out.is_relative_to(ROOT) or observer==plain:
        raise ValueError("fresh private output and distinct builds required")
    out.mkdir(mode=0o700)
    dirs=[out/n for n in ("observer","plain")]
    for d in dirs:d.mkdir(mode=0o700)
    count=frames=hits=0; digest=sha256()
    for seat in (0,1):
        cases=((62,"none"),(70,"none"),(76,"none"),(80,"none")) if extra else (
            (68,"none"),(68,"high"),(68,"low"),(90,"none"),(118,"none"),(150,"none"))
        for gap,guard in cases:
            name=f"zero-{seat}-{gap}-{guard}.gz"; rows=[]
            for b,d in zip((observer,plain),dirs,strict=True):
                r=capture(b,seat,gap,guard)
                (d/name).write_bytes(gzip.compress(r.stdout,mtime=0))
                if r.returncode or r.stdout.splitlines()[-1]!=b"PASS":
                    raise ValueError("failed native action "+name)
                rows.append([re.sub(rb" snd=.*$",b"",x) for x in r.stdout.splitlines() if x.startswith(b"Q80 ")])
            if not rows[0] or rows[0]!=rows[1]:raise ValueError("native divergence "+name)
            hits+=int(trace_contract(rows[0],guard))
            count+=1;frames+=len(rows[0]);digest.update(b"\n".join(rows[0])+b"\n")
    if not hits:raise ValueError("no actual borrowed-state contact")
    return count,frames,hits,digest.hexdigest()

if __name__=="__main__":
    p=ArgumentParser(description=__doc__)
    for k in ("engine","archives","out"):p.add_argument("--"+k,type=Path,required=True)
    p.add_argument("--plain",action="store_true")
    a=p.parse_args()
    if a.out.resolve().is_relative_to(ROOT):p.error("private output required")
    build(a.out.resolve(),a.engine.resolve(),a.archives.resolve(),not a.plain)
