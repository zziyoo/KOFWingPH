"""Original-engine second-action fixture, derived from the pinned Q164
instrumented native harness. The only edits are physical input levels,
longer observation, and run length. Private inputs/logs stay outside repo.
"""
from pathlib import Path
import argparse, hashlib, itertools, json, os, shutil, subprocess

ROOT=Path(__file__).resolve().parents[2]
PINS={"src/q148_test.go":"5525decb5adc713684f54f20abe4aaea0e0e7d610d92908f89a577973649ddee",
      "src/q145_observer.go":"d49b8168ea6c9f682ced89822c3f090adc162c64f0bb903fac2587e264588107"}
ROUTES=((1,0,"idle",1),(1,1,"start",2),(4,0,"start",5),(4,1,"grant",8),(7,0,"grant",11),(12,1,"idle",13))
SECOND=("whiff","reverse-contact")

def digest(p): return hashlib.sha256(p.read_bytes()).hexdigest()

def prepare(base,out):
    assert not out.is_relative_to(ROOT) and not out.is_relative_to(base)
    for name,pin in PINS.items(): assert digest(base/name)==pin
    out.mkdir(mode=0o700)
    for name in ("src","chars","data"): shutil.copytree(base/name,out/name)
    for name in ("go.mod","go.sum","q74-headless.ini"): shutil.copy2(base/name,out/name)
    p=out/"src/q148_test.go";s=p.read_text()
    old="if firstReady >= 0 && tick >= firstReady+70 {break}"
    assert s.count(old)==1
    s=s.replace(old,"if firstReady >= 0 && tick >= firstReady+106 {break}")
    old="        step(ka, 0)"
    assert s.count(old)==1
    s=s.replace(old,'''        var kd InputBits
        if firstReady >= 0 && os.Getenv("Q166_SECOND")=="whiff" && tick==firstReady+36 {ka=IB_X}
        if firstReady >= 0 && os.Getenv("Q166_SECOND")=="reverse-contact" {
            if tick>=firstReady+36 && tick<firstReady+48 {
                if p0==0 {kd=IB_PL} else {kd=IB_PR}
            }
            if tick==firstReady+50 {kd=IB_X}
        }
        step(ka, kd)''')
    p.write_text(s)
    p=out/"src/q145_observer.go";s=p.read_text()
    old="sys.tickCount>=318&&sys.tickCount<=342"
    assert s.count(old)==1
    p.write_text(s.replace(old,"sys.tickCount>=318&&sys.tickCount<=400"))
    subprocess.run(["go","test","-buildvcs=false","-vet=off","-c","-o","Q148.test","./src"],cwd=out,check=True)
    terry,=out.glob("chars/Terry98/**/Terry-KOF98.def")
    terry=str(terry.relative_to(out))
    for slot,seat,route,seed in ROUTES:
        for second in SECOND:
            name=f"{slot}-{seat}-{route}-{second}.log"
            env=dict(os.environ,SUBJECT=terry,CONTROL=terry,SLOT=str(slot),SEAT=str(seat),ROLE="terry",ROUTE=route,NOEXTRA="0",
                     Q149_SEED=str(seed),Q157_WALK="forward",Q166_SECOND=second)
            with (out/name).open("xb") as f:
                subprocess.run([str(out/"Q148.test"),"-test.run","^TestTerryOpening$","-test.v"],cwd=out,env=env,stdout=f,stderr=subprocess.STDOUT,check=True)

def prefix(p):
    for l in p.open():
        if l.startswith(("Q","BIRTH ")): yield l
        if l.startswith("Q142 ") and '"stage":"tick"' in l and '"tick":342' in l: return
    raise AssertionError("Missing actual first terminal")

def compare(base,out):
    rows=[]
    for slot,seat,route,seed in ROUTES:
        before=base/f"{slot}-{seat}-{route}.log"
        for second in SECOND:
            after=out/f"{slot}-{seat}-{route}-{second}.log"
            count=0
            for old,new in itertools.zip_longest(prefix(before),prefix(after)):
                assert old==new,(after.name,count)
                count+=1
            accepted=[l.strip().split() for l in after.open() if l.startswith("Q159ACCEPT ")]
            assert len(accepted)==(1 if second=="whiff" else 2)
            assert int(accepted[0][1])==318 and int(accepted[0][2])==seat
            if second=="reverse-contact": assert int(accepted[1][1])==361 and int(accepted[1][2])==1-seat
            rows.append(dict(route=after.name,prefixRows=count,sha256=digest(after),acceptedContacts=len(accepted)))
    return dict(routes=rows,prefixRows=sum(r["prefixRows"] for r in rows))

def main():
    p=argparse.ArgumentParser()
    p.add_argument("--base",type=Path,required=True);p.add_argument("--out",type=Path,required=True)
    p.add_argument("--compare-only",action="store_true");a=p.parse_args()
    base,out=a.base.resolve(),a.out.resolve()
    if not a.compare_only: prepare(base,out)
    print(json.dumps(compare(base,out),indent=2))

if __name__=="__main__":main()
