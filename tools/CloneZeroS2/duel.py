"""Synchronous comparison harness. No trajectory is an input to either process."""
import json
import os
from pathlib import Path
from hashlib import sha256
import shutil
import subprocess

HERE = Path(__file__).resolve().parent
DLL = HERE / "Live/bin/Release/net8.0/Live.dll"


def require(value, message):
    if not value:
        raise ValueError(message)


def space(out):
    if shutil.disk_usage(out).free < 3 * 1024**3:
        raise RuntimeError("less than 3 GiB free")


def same(left, right, path=""):
    if type(left) is not type(right):
        raise ValueError(f"{path} type {type(left)} != {type(right)}")
    if isinstance(left, dict):
        require(left.keys() == right.keys(), f"{path} keys {left.keys() ^ right.keys()}")
        for key in left:
            same(left[key], right[key], path + "." + key)
    elif isinstance(left, list):
        require(len(left) == len(right), f"{path} lengths {len(left)} != {len(right)}")
        for i, (a,b) in enumerate(zip(left, right)):
            same(a,b, f"{path}[{i}]")
    else:
        require(left == right, f"{path} {left!r} != {right!r}")


def check_bytes(left, right, where):
    if left != right:
        same(json.loads(left), json.loads(right), where)
        raise ValueError(where + " noncanonical bytes")


class Duel:
    def __init__(self, out, native=False):
        self.out, self.native = out, native
        space(out)
        info = json.loads((out / "private.json").read_bytes())
        folder = out / ("native" if native else "candidate")
        self.err = folder / "engine.log"
        env = dict(os.environ, ZERO_PLAY="0", SDL_AUDIODRIVER="dummy", GOMAXPROCS="2")
        env.pop("S0_FIXTURES", None)
        if native:
            for k, v in info["assets"].items():
                require(sha256((folder/k).read_bytes()).hexdigest() == v, k)
            exe = folder / "duel.exe"
            require(sha256(exe.read_bytes()).hexdigest()==info["native"]["binary"], "native binary")
            shutil.copyfile(folder/"probe.ini", folder/"run.ini")
            name = "zero/" + info["name"]
            cmd = [exe, "-p1", name, "-p1.color", "1", "-p2", name, "-p2.color", "1",
                   "-fight", "data/round.def", "-config", "run.ini", "-s", "stages/duel.def",
                   "-time", "99", "-rounds", "2", "-windowed", "-nojoy", "-nosound", "-speedtest"]
        else:
            cmd = ["dotnet", DLL, out, "pipe"]
        with self.err.open("wb") as stream:
            self.p = subprocess.Popen(cmd, cwd=folder, env=env, stdin=subprocess.PIPE,
                                      stdout=subprocess.PIPE, stderr=stream,
                                      creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        try:
            reply = json.loads(self.read())
            if native:
                labels = {v:k for k,v in info["orders"].items()}
                self.orders = [labels[sha256(json.dumps(r, separators=(",", ":")).encode()).hexdigest()]
                               for r in reply["Loaded"]]
            else:
                require(reply["Hidden"] is True, "visibility")
                self.orders = reply["Orders"]
            require(len(self.orders) == 2 and set(self.orders) <= {"ST", "ST0"}, "seat registrations")
        except Exception:
            self.close()
            raise

    def read(self):
        response = self.p.stdout.readline()
        if not response:
            raise RuntimeError(str(self.err) + "\n" + self.err.read_text("utf8", errors="replace")[-1500:])
        return response.rstrip(b"\r\n")

    def call(self, line):
        if self.native and not line.startswith("step "):
            line += " 0"
        self.p.stdin.write((line+"\n").encode("ascii"))
        self.p.stdin.flush()
        return self.read()

    def close(self):
        if self.p.poll() is None:
            self.p.stdin.close()
            try:
                self.p.wait(6)
            except subprocess.TimeoutExpired:
                self.p.kill()
                self.p.wait()
        self.p.stdout.close()

    def __enter__(self):
        return self

    def __exit__(self, *args):
        self.close()


def mirrored(keys, side):
    def flip(key):
        return (key & ~12) | ((key & 4) << 1) | ((key & 8) >> 1)
    return (flip(keys[1]), flip(keys[0])) if side else keys
