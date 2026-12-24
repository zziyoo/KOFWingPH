"""Measure pinned Ikemen Go integer getter/reset function bodies, not a full engine."""
import argparse
import hashlib
import os
from pathlib import Path
import subprocess
import tempfile

BLOBS = {
    "char.go": "82c17cfd35a9a404979b97f0aa708b10a441e837",
    "system.go": "3d1adce48d8ad64babb590fe865af41966612029",
    "bytecode.go": "f8e6981c11a59f191220192473ba185c3e5bb9f1",
}
SIGNATURES = (
    "func (c *Char) initCnsVar()",
    "func (c *Char) varGet(i int32)",
    "func varRangeSetSub[T int32 | float32]",
    "func (c *Char) varRangeSet(first, last, val int32)",
)
STUB = """package main
import("fmt";"math";"sort")
type Char struct{cnsvar,cnssysvar map[int32]int32;cnsfvar,cnssysfvar map[int32]float32}
type BytecodeValue struct{value int32;defined bool}
func BytecodeInt(v int32)BytecodeValue{return BytecodeValue{v,true}}
func BytecodeUndefined()BytecodeValue{return BytecodeValue{}}
type system struct{}
func(system)appendToConsole(s string){}
var sys system
func(*Char)warn()string{return ""}
const MaxLoop=2500
func Min(a,b int)int{return min(a,b)}
"""
CASE = r"""
func main(){
    for _,boundary:=range []int32{0,59,60,math.MaxInt32}{
        var c Char;c.initCnsVar()
        if c.varGet(59)!=BytecodeInt(0)||c.varGet(-1).defined{panic("birth")}
        c.cnsvar[0]=11;c.cnsvar[58]=-7;c.cnsvar[59]=1
        c.varRangeSet(0,boundary-1,0)
        expect:=int32(1);if boundary>59{expect=0}
        if c.varGet(59)!=BytecodeInt(expect){panic("boundary")}
        expect0,expect58:=int32(11),int32(-7);if boundary>0{expect0=0};if boundary>58{expect58=0}
        if c.varGet(0)!=BytecodeInt(expect0)||c.varGet(58)!=BytecodeInt(expect58){panic("other slot")}
        fmt.Printf("persist=%d: birth zero; reset (0,58,59)=(%d,%d,%d)\n",boundary,expect0,expect58,expect)
    }
}
"""


def git_blob(data: bytes) -> str:
    return hashlib.sha1(f"blob {len(data)}\0".encode() + data).hexdigest()


def function(source: str, signature: str) -> str:
    # Exact pinned bytes only: these four functions have balanced braces,
    # including comments/strings. Do not apply this extractor to other editions.
    start = source.index(signature)
    brace = source.index("{", start)
    depth = 1
    pos = brace + 1
    while depth:
        depth += (source[pos] == "{") - (source[pos] == "}")
        pos += 1
    return source[start:pos]


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--go", required=True)
    args = parser.parse_args()
    sources = {}
    for name, expected in BLOBS.items():
        data = (args.source / name).read_bytes()
        if git_blob(data) != expected:
            raise SystemExit(f"unexpected pinned blob: {name}")
        sources[name] = data.decode()
    if ("cd.intpersistindex = math.MaxInt32" not in sources["char.go"]
            or "p[0].varRangeSet(0, s.cgi[i].data.intpersistindex-1, 0)" not in sources["system.go"]
            or "MaxLoop = 2500" not in sources["bytecode.go"]):
        raise SystemExit("missing native reset anchors")
    with tempfile.TemporaryDirectory(prefix="r19m-bank-") as temp:
        program = Path(temp) / "probe.go"
        program.write_text(STUB + "\n".join(function(sources["char.go"], s) for s in SIGNATURES) + CASE)
        env = dict(os.environ, GOTOOLCHAIN="local")
        subprocess.run([args.go, "run", str(program)], env=env, check=True, timeout=120)


if __name__ == "__main__":
    main()
