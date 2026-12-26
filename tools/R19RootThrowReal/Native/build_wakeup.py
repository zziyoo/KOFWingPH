"""Prepare a fresh, source-pinned observer with read-only HitBy slot taps."""
import argparse
import hashlib
import json
from pathlib import Path
import sys

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/"tools/R19RootThrow"))
from build import build, PIN


def replace(text,key,value):
    if text.count(key)!=1: raise ValueError(f"unexpected observer hook: {key}")
    return text.replace(key,value)


def extend(src):
    def edit(name,patch):
        p=src/name
        p.write_text(patch(p.read_text(encoding="utf-8")),encoding="utf-8",newline="\n")
    edit("char.go",lambda text:replace(text,
        "if !c.checkHitByAllSlots(getter.playerNo, getter.id, ghd.attr, attrsca, -1, -1) {",
        'traceThrow("mask-check",c,getter.id,ghd.attr,attrsca)\n\tif !c.checkHitByAllSlots(getter.playerNo, getter.id, ghd.attr, attrsca, -1, -1) {'))
    edit("bytecode.go",lambda text:replace(text,
        "hitBy(sc).runSub(c, crun, true)",
        'traceThrow("mask-before",crun)\n\thitBy(sc).runSub(c, crun, true)\n\ttraceThrow("mask-after",crun)'))
    def recorder(text):
        text=replace(text,"c.hitdef.attr,extra}","c.hitdef.attr,extra,hitBySlots(c)}")
        return text+"""
// These are existing values, not another call to attribute or trigger evaluation.
func hitBySlots(c *Char) []any {
 result:=[]any{}
 for i,h:=range c.hitby {
  if h.time!=0 {
   result=append(result,[]any{i,h.time,h.flag,h.not,h.stack,h.playerno,h.playerid,h.clsn_group,h.clsn_index})
  }
 }
 return result
}
"""
    edit("observe_throw.go",recorder)


def main():
    p=argparse.ArgumentParser()
    p.add_argument("engineGit")
    p.add_argument("output",type=Path)
    p.add_argument("bash")
    args=p.parse_args()
    build(args.engineGit,args.output,args.bash,extend=extend)
    exe=args.output/"Ikemen_GO.exe"
    result={"pin":PIN,"observerSha256":hashlib.sha256(exe.read_bytes()).hexdigest(),
            "sourceSha256":{n:hashlib.sha256((args.output/"src"/n).read_bytes()).hexdigest()
                            for n in ("char.go","bytecode.go","observe_throw.go")}}
    (args.output/"wakeup-observer.json").write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")

if __name__=="__main__":
    main()
