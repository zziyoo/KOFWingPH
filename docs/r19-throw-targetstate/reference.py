"""Run pinned Go methods in the repository's F46 lookup host. No engine checkout writes."""
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1] / "tools/R19F"))
import reference_f46_target_state as f46


def build(ref):
    # F46 verifies all three blob IDs. Keep its host, no F46 scenario code.
    src = f46.build(ref).split(f46.MAIN)[0] + "\n"
    char = (ref / "char.go").read_text(encoding="utf-8")
    bc = (ref / "bytecode.go").read_text(encoding="utf-8")
    for stub in ("func(c *Char)isTargetBound()bool{return c.bound}",
                 "func(c *Char)resetBind(){c.bound=false;c.bindToId=-1}"):
        if stub not in src:
            raise ValueError("unexpected host")
        src = src.replace(stub, "")
    for name, fields in {
        "GetHitVar": "kill bool; attr int32; xoff,yoff,zoff float32",
        "Info": "constants map[string]BytecodeValue",
        "HitDef": "statePN int; p2stateno int32; p2getp1state,KeepState bool",
        "Char": """mhv struct{overridden bool}; hitby []HitBy; acttmp int; finalDefense float64
                   facing,localscl,bindFacing float32; bindTime int32; pushed bool
                   bindPos,bindPosAdd,interPos,oldPos,vel [3]float32""",
    }.items():
        marker = "type " + name + " struct{"
        src = src.replace(marker, marker + fields + ";", 1)

    def block(text, anchor, start=0):
        i = text.index(anchor, start)
        return text[i:text.index("\n}", i)+2] + "\n"

    src += block(char, "type HitBy struct {") + block(char, "func (ghv GetHitVar) idMatch(")
    for method in ("checkHitBySlot", "checkHitByAllSlots", "targetLifeAdd", "computeDamage",
                   "lifeAdd", "targetBind", "isTargetBound", "pause", "resetBind",
                   "setBindTime", "setBindToId", "updateBinding", "bindToPlayer"):
        src += block(char, "func (c *Char) " + method + "(")
    for name in ("targetBind", "targetLifeAdd"):
        i = bc.index("type " + name + " StateControllerBase")
        j = bc.index("func (sc " + name + ") Run(", i)
        src += bc[i:j] + block(bc, "func (sc " + name + ") Run(", j)
    # Exact slices, lines inclusive. Only the inner P2 branch, after hit resolution.
    lines = char.splitlines()
    src += "func p2(c,getter *Char,hd HitDef,hitResult int32)bool{\np2s:=false\n"
    src += "\n".join(lines[11535:11551]) + "\nreturn p2s\n}\n"
    src += "func tick(c *Char){\n" + "\n".join(lines[13006:13032]) + "\n}\n"
    return src + (HERE / "cases.go.txt").read_text(encoding="utf-8")


def main(repo, go):
    with tempfile.TemporaryDirectory() as tmp:
        ref = Path(tmp)
        for name in f46.graph.target.BLOBS:
            blob = f46.graph.target.PIN + ":src/" + name
            (ref / name).write_bytes(subprocess.check_output(["git", "-C", repo, "show", blob]))
        probe = ref / "run.go"
        probe.write_text(build(ref), encoding="utf-8")
        subprocess.run([go, "run", str(probe)], check=True)


if __name__ == "__main__":
    main(*sys.argv[1:])
