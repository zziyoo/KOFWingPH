"""Add read-only damage and kinematic columns to the pinned F2 native observer."""
from pathlib import Path
import subprocess
import sys

F2 = Path(__file__).resolve().parents[2] / "R19RootThrow"


def single(source, key, replacement):
    if source.count(key) != 1:
        raise ValueError(f"F2 observer drift: {key}")
    return source.replace(key, replacement)


def build(git, work, bash):
    # Stage a separate copy of the F2 instrumentation. Never write to a game checkout.
    staging = work / "instrument"
    staging.mkdir(parents=True, exist_ok=True)
    engine = work / "engine"
    body = (F2 / "build.py").read_text(encoding="utf-8")
    body = single(body, 'traceThrow("paid",t,c.id,add,dmg,kill)',
                  'traceThrow("paid",t,c.id,add,dmg,kill,absolute,c.cnsvar[5],c.cnsfvar[1],'
                  't.gi().defenceBase,t.customDefense,t.superDefenseMul,t.fallDefenseMul,t.finalDefense)')
    (staging / "build.py").write_bytes(body.encode())
    probe = (F2 / "observe.go.txt").read_text(encoding="utf-8")
    probe = single(probe, 'row:=[]any{step-epoch', '''
 if tag=="end" || tag=="loaded" {
  extra=append(extra,c.vel[0],c.vel[1],sys.xmin,sys.xmax,c.finalDefense)
 }
 row:=[]any{step-epoch''')
    (staging / "observe.go.txt").write_bytes(probe.encode())
    subprocess.run([sys.executable, str(staging / "build.py"), git, str(engine), bash], check=True)


if __name__ == "__main__":
    build(sys.argv[1], Path(sys.argv[2]).resolve(), sys.argv[3])
