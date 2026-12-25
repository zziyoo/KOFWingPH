"""Measure the pinned root selector and childless DestroySelf visibility."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

from probe import BLOBS, function, git_blob

SIGNATURES = (
    "func (c *Char) root(log bool)",
    "func (c *Char) varGet(i int32)",
    "func (c *Char) numHelper(hid BytecodeValue)",
    "func (c *Char) helperTrigger(id int32, idx int)",
    "func (c *Char) destroySelf(recursive, removeexplods, removetexts bool)",
)
STUB = r"""package main
import "fmt"
const CSF_destroy=1
const ASF_nodestroyself=1
type Char struct{helperIndex,playerNo int;helperId int32;cnsvar map[int32]int32;children []int32;destroyed,protected bool}
type BytecodeValue struct{value int32;defined bool}
func BytecodeInt(v int32)BytecodeValue{return BytecodeValue{v,true}}
func BytecodeUndefined()BytecodeValue{return BytecodeValue{}}
func(v BytecodeValue)IsUndefined()bool{return !v.defined}
func(v BytecodeValue)ToI()int32{return v.value}
type list struct{creationOrder []*Char}
type system struct{chars [][]*Char;charList list}
var sys system
func(system)appendToConsole(s string){}
func(system)playerID(id int32)*Char{panic("recursive path not in fixture")}
func(*Char)warn()string{return ""}
func(c *Char)csf(flag int)bool{return flag==CSF_destroy&&c.destroyed}
func(c *Char)asf(flag int)bool{return flag==ASF_nodestroyself&&c.protected}
func(c *Char)setCSF(flag int){if flag!=CSF_destroy{panic("unknown flag")};c.destroyed=true}
func(*Char)removeExplod(a,b int32){panic("effects not in fixture")}
func(*Char)removeText(a,b int32){panic("texts not in fixture")}
func(*Char)canOwnProjectiles()bool{return false}
func(*Char)numProj()int32{panic("projectiles not in fixture")}
"""
CASE = r"""
func check(ok bool, label string){if !ok{panic(label)};fmt.Printf("%s: OK\n",label)}
func main(){
    a:=&Char{playerNo:0,cnsvar:map[int32]int32{}}
    b:=&Char{playerNo:1,cnsvar:map[int32]int32{59:1}}
    left:=&Char{helperIndex:1,playerNo:0,helperId:31,cnsvar:map[int32]int32{59:-7}}
    right:=&Char{helperIndex:1,playerNo:1,helperId:31,cnsvar:map[int32]int32{59:-8}}
    sys.chars=[][]*Char{{a,left},{b,right}};sys.charList.creationOrder=[]*Char{a,b,left,right}
    check(a.root(false)==nil&&b.root(false)==nil,"roots have no root redirect")
    check(left.root(false)==a&&right.root(false)==b,"same playerNo even same helper ID")
    check(left.root(false).varGet(59)==BytecodeInt(0)&&right.root(false).varGet(59)==BytecodeInt(1),"distinct root cells, not local cell")
    a.cnsvar[59]=-1
    check(left.root(false).varGet(59)==BytecodeInt(-1)&&right.root(false).varGet(59)==BytecodeInt(1),"immediate own root write visibility")
    check(!a.destroySelf(false,false,false),"root cannot DestroySelf")
    check(left.destroySelf(false,false,false)&&left.destroyed,"childless direct DestroySelf")
    check(a.numHelper(BytecodeInt(31))==BytecodeInt(0)&&a.helperTrigger(31,0)==nil,"destroyed not selectable before physical removal")
    check(b.numHelper(BytecodeInt(31))==BytecodeInt(1)&&b.helperTrigger(31,0)==right,"foreign helper unaffected")
}
"""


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
    if ("case OC_root:" not in sources["bytecode.go"]
            or "return crun.destroySelf(rec, rem, rtx) && self" not in sources["bytecode.go"]
            or "return chari.id < charj.id" not in sources["char.go"]):
        raise SystemExit("missing pinned root, terminal or order anchors")
    with tempfile.TemporaryDirectory(prefix="r19m-root-read-") as temp:
        program = Path(temp) / "probe.go"
        program.write_text(STUB + "\n".join(function(sources["char.go"], s) for s in SIGNATURES) + CASE)
        subprocess.run([args.go, "run", str(program)], env=dict(os.environ, GOTOOLCHAIN="local"), check=True, timeout=120)


if __name__ == "__main__":
    main()
