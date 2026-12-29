"""Measure the pinned no-argument IsHelper predicate, not the full native scheduler."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

from probe import BLOBS, function, git_blob

COMPILER = "d83faf938e32869c1da03ee37be7405e14140a58"
STUB = r"""package main
import("fmt";"math")
type wgi struct{ikemenver [2]int}
type Char struct{helperIndex int;helperId int32;playerNo int;version wgi;destroyed bool}
func(c *Char) stWgi() *wgi{return &c.version}
func(c *Char) warn() string{return ""}
func(c *Char) csf(_ int) bool{return c.destroyed}
const CSF_destroy=1
type charList struct{creationOrder []*Char}
type system struct{charList charList}
func(system) appendToConsole(string){}
var sys system
"""
CASE = r"""
func main(){
    for _,version:=range [][2]int{{0,0},{1,0}}{
        for _,index:=range []int{0,1,2}{
            c:=Char{helperIndex:index,helperId:31,version:wgi{version}}
            result:=c.isHelper(math.MinInt32,math.MinInt32)
            if result!=(index!=0){panic("IsHelper identity")}
            // No-argument guard on child is false; on root it is true.
            fmt.Printf("version=%v index=%d IsHelper=%t !IsHelper=%t\n",version,index,result,!result)
        }
    }
}
"""


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--go", required=True)
    args = parser.parse_args()
    sources = {}
    for name, expected in {**BLOBS, "compiler.go": COMPILER}.items():
        data = (args.source / name).read_bytes()
        if git_blob(data) != expected:
            raise SystemExit(f"unexpected pinned blob: {name}")
        sources[name] = data.decode()
    if ('case "ishelper":\n\t\tif _, _, err := c.twoOptArg(out, in, rd, true, BytecodeInt(math.MinInt32), BytecodeInt(math.MinInt32))' not in sources["compiler.go"]
            or "sys.bcStack.PushB(c.isHelper(id, int(index)))" not in sources["bytecode.go"]):
        raise SystemExit("missing pinned no-argument IsHelper caller")
    self_state = function(sources["bytecode.go"], "func (sc selfState) Run(")
    if "crun.selfState(v, a, r, ctrl, ffx)" not in self_state or "stop := (crun.id == c.id)" not in self_state:
        raise SystemExit("missing SelfState transfer/stop anchors")
    with tempfile.TemporaryDirectory(prefix="r19m-helper-identity-") as temp:
        program = Path(temp) / "probe.go"
        program.write_text(STUB + function(sources["char.go"], "func (c *Char) isHelper(") + CASE)
        subprocess.run([args.go, "run", str(program)], env=dict(os.environ, GOTOOLCHAIN="local"), check=True, timeout=120)


if __name__ == "__main__":
    main()
