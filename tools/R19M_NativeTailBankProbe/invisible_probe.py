"""Verify distinct native assert flags; drawing/reset gates are static anchors."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile

from probe import BLOBS, function, git_blob

STUB = """package main
import "fmt"
type Char struct{ assertFlag AssertSpecialFlag }
"""
CASE = r"""
func main(){
    var root, first, second Char
    first.setASF(ASF_invisible)
    if !first.asf(ASF_invisible) || first.asf(ASF_noshadow) ||
        root.asf(ASF_invisible) || second.asf(ASF_invisible){ panic("own invisible") }
    fmt.Println("own Invisible sets one distinct flag")
    second.setASF(ASF_noshadow)
    if second.asf(ASF_invisible) || !second.asf(ASF_noshadow) || first.asf(ASF_noshadow){
        panic("own shadow")
    }
    fmt.Println("NoShadow is independent")
    first.setASF(ASF_noshadow)
    first.unsetASF(ASF_invisible)
    if first.asf(ASF_invisible) || !first.asf(ASF_noshadow){panic("clear invisible")}
    fmt.Println("clearing Invisible preserves NoShadow")
    second.unsetASF(ASF_noshadow)
    if second.asf(ASF_noshadow) || !first.asf(ASF_noshadow){panic("clear shadow")}
    fmt.Println("clearing another actor preserves own flags")
}
"""

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--go", required=True)
    args = parser.parse_args()
    sources = {}
    for name in ("char.go", "bytecode.go"):
        data = (args.source / name).read_bytes()
        if git_blob(data) != BLOBS[name]:
            raise SystemExit(f"unexpected pinned blob: {name}")
        sources[name] = data.decode()
    char = sources["char.go"]
    # Only the pinned version is accepted; extract its complete constant block.
    start = char.index("type AssertSpecialFlag uint64")
    end = char.index("\n)", start) + 2
    constants = char[start:end]
    draw = function(char, "func (c *Char) cueDraw()")
    invisible = draw.index("if !c.asf(ASF_invisible) {")
    block = function(draw[invisible:], "if !c.asf(ASF_invisible) {")
    if "sys.spriteList.add(charSD)" not in block or "if !c.asf(ASF_noshadow)" not in block:
        raise SystemExit("missing native nested sprite and shadow gate")
    if "c.assertFlag &= keptflags" not in char or "keptflags := ASF_runfirst | ASF_runlast" not in char:
        raise SystemExit("missing flag reset anchor")
    assertion = function(sources["bytecode.go"], "func (sc assertSpecial) Run(")
    if "crun.setASF(flag)" not in assertion or "crun.unsetASF(flag)" not in assertion:
        raise SystemExit("missing redirected actor flag setter")
    with tempfile.TemporaryDirectory(prefix="r19m-invisible-") as temp:
        program = Path(temp) / "probe.go"
        program.write_text(STUB + constants + "\n" + "\n".join(
            function(char, "func (c *Char) " + name + "(")
            for name in ("asf", "setASF", "unsetASF")) + CASE)
        subprocess.run([args.go, "run", str(program)], check=True, timeout=120,
                       env=dict(os.environ, GOTOOLCHAIN="local"))

if __name__ == "__main__":
    main()
