"""Offline supplement for the camera's binary32 values, absent from the immutable S2 schema."""
from argparse import ArgumentParser
import gzip
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import struct
import subprocess

from scenarios import ROOT, buttons, cases, command, policy, require, same, space, trace
from edges import probes

FIELD = re.compile(rb'"Camera":\[(-?\d+),(-?\d+),(-?\d+),(-?\d+)\],')
PACK = struct.Struct("<4i")
NAMES = ("XBits", "ScaleBits", "MinimumBits", "MaximumBits")
ADDITION = '''"Camera": [4]int32{s2ObsBits(sys.cam.Pos[0]), s2ObsBits(sys.cam.Scale),
            s2ObsBits(sys.xmin), s2ObsBits(sys.xmax)},
        '''


def detach(raw, original):
    match = FIELD.search(raw)
    require(match is not None, "missing camera")
    require(raw[:match.start()] + raw[match.end():] == original, "observer changed frozen bytes")
    return PACK.pack(*(int(n) for n in match.groups()))


def unpack(packed):
    require(len(packed) == PACK.size, "incomplete camera frame")
    return PACK.unpack(packed)


def source(folder, tag, side):
    return folder / f"{tag}-{side}.bits"


def recording(out, tag, side, directory="reference"):
    with gzip.open(trace(out / directory, tag, side), "rb") as stream, \
            source(out / "camera", tag, side).open("rb") as frames:
        for line in stream:
            yield line, dict(zip(NAMES, unpack(frames.read(PACK.size)), strict=True))
        require(not frames.read(1), "trailing camera frame")


def build(base, s2, out):
    # Start with the *reference* S2 overlay. The only addition is a read of
    # four camera values. Reuse the verified private data by same-volume links.
    space(out)
    info = json.loads((s2 / "private.json").read_bytes())
    frozen = json.loads((ROOT / "docs/clone-zero-s2/receipt.json").read_bytes())["build"]["native"]
    require(info["native"]["candidate"] is False and info["native"]["hidden"] is True, "wrong build")
    same(info["native"]["engine"], frozen["engine"], "engine")
    same(info["native"]["overlay"], frozen["overlay"], "S2 overlay")
    observer = out / "optics"
    native = observer / "native"
    native.mkdir(parents=True, exist_ok=True)
    for name, digest in info["assets"].items():
        dst = native / name
        require(dst.resolve().is_relative_to(native.resolve()), "asset outside private directory")
        dst.parent.mkdir(parents=True, exist_ok=True)
        if not dst.exists():
            os.link(s2 / "native" / name, dst)
        require(sha256(dst.read_bytes()).hexdigest() == digest, name)

    mapping = json.loads((s2 / "native/overlay.json").read_bytes())["Replace"]
    same({Path(k).name: sha256(Path(v).read_bytes()).hexdigest() for k, v in mapping.items()},
         frozen["overlay"], "reference sources")
    key = str(base / "src/s2_observe.go")
    text = Path(mapping[key]).read_text("utf8")
    marker = '"Round": sys.roundNo,'
    require(text.count(marker) == 1, "observer layout")
    probe = observer / "observe.go.txt"
    probe.write_text(text.replace(marker, ADDITION + marker), "utf8", newline="\n")
    mapping[key] = str(probe)
    overlay = observer / "overlay.json"
    overlay.write_text(json.dumps({"Replace": mapping}), "ascii")
    exe = native / "duel.exe"
    env = dict(os.environ, CGO_ENABLED="1", GOTOOLCHAIN="local", GOTELEMETRY="off", GOPROXY="off",
               GOSUMDB="off", GOENV="off", GOMAXPROCS="2")
    subprocess.run(["go", "build", "-mod=readonly", "-trimpath", "-buildvcs=false", "-overlay=" + str(overlay),
                    "-ldflags", "-s -w -X main.Version=5dac5ca-s3-observer", "-o", str(exe), "./src"],
                   cwd=base, env=env, check=True, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    space(out)
    info["native"]["binary"] = sha256(exe.read_bytes()).hexdigest()
    info["native"]["overlay"]["s2_observe.go"] = sha256(probe.read_bytes()).hexdigest()
    (observer / "private.json").write_text(json.dumps(info), "ascii")
    return observer


def capture(out):
    from duel import Duel
    observation = build(out.parent / "s0-final", out.parent / "s2", out)
    bits = out / "camera"
    bits.mkdir(exist_ok=False)
    digest, count = sha256(), 0

    def collect(game, name, side, pairs=None, directory="reference"):
        nonlocal count
        space(out)
        end = None
        with gzip.open(trace(out / directory, name, side), "rb") as original, \
                source(bits, name, side).open("xb") as file:
            for i, row in enumerate(original):
                if i % 120 == 0:
                    space(out)
                keys = policy(i, end, side) if pairs is None else pairs[i]
                raw = game.call(command(keys))
                camera = detach(raw, row.rstrip(b"\n"))
                file.write(camera)
                digest.update(camera)
                count += 1
                if pairs is None:
                    end = json.loads(raw)["End"]
            require((end is not None) if pairs is None else i + 1 == len(pairs), name)

    for side in range(2):
        with Duel(observation, True) as game:
            collect(game, "match", side)
    with Duel(observation, True) as game:
        collect(game, "intro", 0, [(0, 0)] * 130)
        game.call("save 0")
        for case in cases():
            for side in (0, 1):
                game.call("load 0")
                collect(game, case[0], side, list(buttons(case, side)))
        for probe in probes():
            for side in (0, 1):
                game.call("load 0")
                collect(game, probe.name, side, list(probe.keys(side)), "edges")
    print("verified unchanged S2 frames with supplementary camera bits", count, digest.hexdigest())


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    capture(parser.parse_args().out.resolve())
