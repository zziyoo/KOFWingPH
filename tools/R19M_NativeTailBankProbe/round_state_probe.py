"""Measure exact pinned System.roundState with synthetic fight-screen fields."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

from probe import BLOBS, function, git_blob

STUB = r"""package main
import "fmt"
// The probe only tests equality to the symbolic unfinished sentinel;
// it deliberately does not claim native enum numeric representation.
const FT_NotYet=0
const finished=1
type round struct{ctrl_time,over_waittime int32}
type fight struct{round round}
type System struct{intro int32;fightScreen fight;postMatchFlg bool;finishType int}
var sys System
"""
CASE = r"""
func main(){
    for _,c:=range []struct{intro int32;finish int;post bool;want int32}{
        {12,FT_NotYet,false,0},{11,FT_NotYet,false,1},
        {10,FT_NotYet,false,1},{1,FT_NotYet,false,1},
        {0,FT_NotYet,false,2},{-1,FT_NotYet,false,2},
        {0,finished,false,2},{-5,finished,false,3},
        {-6,finished,false,4},{0,finished,true,0},
    }{
        sys=System{intro:c.intro,fightScreen:fight{round{10,5}},postMatchFlg:c.post,finishType:c.finish}
        result:=sys.roundState()
        if result!=c.want{panic(fmt.Sprintf("intro=%d result=%d want=%d",c.intro,result,c.want))}
        fmt.Printf("intro=%d unfinished=%t post=%t -> RoundState=%d\n",c.intro,c.finish==FT_NotYet,c.post,result)
    }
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
    if "sys.bcStack.PushI(sys.roundState())" not in sources["bytecode.go"]:
        raise SystemExit("missing pinned RoundState bytecode caller")
    with tempfile.TemporaryDirectory(prefix="r19m-round-state-") as temp:
        program = Path(temp) / "probe.go"
        program.write_text(STUB + function(sources["system.go"], "func (s *System) roundState()") + CASE)
        subprocess.run([args.go, "run", str(program)], env=dict(os.environ, GOTOOLCHAIN="local"), check=True, timeout=120)


if __name__ == "__main__":
    main()
