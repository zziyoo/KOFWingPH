"""Assemble a private, pinned, offline instrumented Ikemen executable."""
from argparse import ArgumentParser
from hashlib import sha256
from io import BytesIO
import json
import os
from pathlib import Path
import shutil
import subprocess
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
H = "fd902324d49f0dffdced7578800fca804f4efe2c"
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def check_space(path):
    if shutil.disk_usage(path).free < 3 * 1024**3:
        raise RuntimeError("less than 3 GiB free")


def export(repo, pin, out, *names):
    data = subprocess.check_output(["git", "-C", repo, "--no-lazy-fetch", "archive",
                                    "--format=zip", pin, "--", *names])
    with ZipFile(BytesIO(data)) as z:
        z.extractall(out)


def instrument(out):
    # Insert before a line in the exact pinned blob. As in H, track both
    # direct (constant true) controllers and conditional StateBlock wrappers.
    hooks = {
        "main": {59: 'if os.Getenv("S0_FIXTURES")!="" {s0Fixtures()}; s0Start()'},
        "compiler": {
            7163: 's0Load(c.playerNo,"state",filename)',
            7223: 's0Header:=c.i+1',
            7255: 'c.block.s0Site=fmt.Sprintf("%s@%d",filename,c.i)',
            7484: 'sbc.block.s0Sites=append(sbc.block.s0Sites,c.block.s0Site)',
            7490: 'sbc.block.s0Sites=append(sbc.block.s0Sites,c.block.s0Site)',
            7502: 's0Def(c.playerNo,filename,c.stateNo,s0Header,states[c.stateNo]==sbc)',
            8574: 's0Load(c.playerNo,"commands",filename)',
        },
        "bytecode": {5036: 's0Site string\ns0Sites []string', 5207: 's0Site(c,b,s0Index,sc)'},
        "char": {4666: 's0Load(c.playerNo,"air",filename)', 5059: 's0Event(c,"anim")',
                 6926: 's0Event(c,"request")', 6961: 's0Event(c,"init")', 14004: 's0Begin()'},
        "input": {2825: 'buttons=s0Keys(char,buttons)'},
        "system": {2474: 's0Reset()', 2834: 'defer s0End()'},
        "system_sdl": {},
        "util_desktop": {21: 'fmt.Fprintln(os.Stderr,message);return',
                         25: 'fmt.Fprintln(os.Stderr,message);return',
                         30: 'fmt.Fprintln(os.Stderr,message);return false'},
    }
    changes = {"bytecode": (5199, "for _, sc", "for s0Index, sc"),
               "system_sdl": (121, "sdl.WINDOW_SHOWN", "sdl.WINDOW_HIDDEN")}
    for name, edits in hooks.items():
        path = out / "src" / (name + ".go")
        lines = path.read_text("utf8").split("\n")
        if name in changes:
            n, old, new = changes[name]
            if lines[n-1].count(old) != 1:
                raise ValueError(name)
            lines[n-1] = lines[n-1].replace(old, new)
        for n, code in edits.items():
            lines[n-1] = code + "\n" + lines[n-1]
        path.write_text("\n".join(lines), "utf8", newline="\n")
    for stem, name in [("observe", "observe"), ("fixtures/probe", "fixtures")]:
        (out / "src" / f"s0_{name}.go").write_text(
            (HERE / (stem + ".go.txt")).read_text("utf8"), "utf8", newline="\n")


def build(repo, out):
    check_space(out.parent)
    out.mkdir()
    export(repo, PIN, out, "src", "go.mod", "go.sum", "data", "font", "external")
    export(ROOT, H, out, "tools/R19E/root_schedule/fixture")
    instrument(out)
    env = dict(os.environ, CGO_ENABLED="1", GOTOOLCHAIN="local", GOTELEMETRY="off",
               GOPROXY="off", GOSUMDB="off", GOENV="off", GOMAXPROCS="2")
    cmd = ["go", "build", "-mod=readonly", "-trimpath", "-buildvcs=false",
           "-ldflags", "-s -w -X main.Version=5dac5ca-s0", "-o", "S0.exe", "./src"]
    subprocess.run(cmd, cwd=out, env=env, check=True, creationflags=NO_WINDOW)
    check_space(out)
    receipt = dict(pin=PIN, fixtureCommit=H, build=cmd, binary=digest(out / "S0.exe"),
                   go=subprocess.check_output(["go", "version"], env=env, text=True).strip(),
                   hooks={n: digest(HERE / n) for n in ["observe.go.txt", "fixtures/probe.go.txt", "build.py"]})
    (out / "observer.json").write_text(json.dumps(receipt, indent=2), encoding="ascii")
    print(receipt)


if __name__ == "__main__":
    p = ArgumentParser(description=__doc__)
    p.add_argument("repo", type=Path)
    p.add_argument("out", type=Path)
    args = p.parse_args()
    build(args.repo, args.out.resolve())
