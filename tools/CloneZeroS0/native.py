"""Run the real package in H's asset-free test arena. Write only private traces."""
from argparse import ArgumentParser
import gzip
from io import BytesIO
import json
import os
from pathlib import Path
import shutil
import subprocess
from zipfile import ZipFile

from build import HERE, NO_WINDOW, PIN, check_space, digest
from source import ARCHIVE, DEFINITION, require, sha256

MODES = ["restart", "round", "clock", "special", "start", "foreign"]


def stage(out, archive):
    meta = json.loads((out / "observer.json").read_bytes())
    require(meta["pin"] == PIN and digest(out / "S0.exe") == meta["binary"], "observer mismatch")
    for name, expected in meta["hooks"].items():
        require(digest(HERE / name) == expected, "changed observer source")
    data = archive.read_bytes()
    require(sha256(data).hexdigest() == ARCHIVE, "wrong package")
    with ZipFile(BytesIO(data)) as z:
        definition, = [n for n in z.namelist() if n.lower().endswith(".def")]
        require(sha256(z.read(definition)).hexdigest() == DEFINITION, "wrong definition")
        names = [definition]
        for row in z.read(definition).decode("latin1").splitlines():
            key, _, value = row.partition(";")[0].partition("=")
            if key.strip().lower() in {"cmd", "cns", "st", "st0", "st1", "st2", "stcommon",
                                       "anim", "sprite", "sound", "pal1", "pal2"}:
                names.append((Path(definition).parent / value.strip()).as_posix())
        for name in set(names):
            file = out / "chars/zero" / Path(name).relative_to(Path(definition).parent)
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_bytes(z.read(name))
    fixture = out / "tools/R19E/root_schedule/fixture"
    (out / "chars/control").mkdir(parents=True, exist_ok=True)
    (out / "stages").mkdir(exist_ok=True)
    for name in ("peer.cmd", "peer.cns", "peer.def", "contact.air"):
        shutil.copyfile(fixture / name, out / "chars/control" / name)
    for name in ("round.def", "blank.def"):
        shutil.copyfile(fixture / name, out / "data" / name)
    # Only the original peer identity and the external fight clock vary.
    peer = (fixture / "peer.def").read_bytes()
    (out / "chars/control/special.def").write_bytes(peer.replace(b'"Peer"', b'"Maxima"', 1))
    clock = (fixture / "round.def").read_bytes()
    (out / "data/clock.def").write_bytes(clock.replace(b"ctrl.time = 4", b"ctrl.time = 5"))
    (out / "stages/gap.def").write_bytes((fixture / "empty.def.in").read_bytes().replace(b"{right}", b"-28"))
    return "zero/" + Path(definition).name


def run(out, entry, mode, seat, restore):
    check_space(out)
    key = f"{mode}-{seat}-{int(restore)}"
    log = out / (key + ".log")
    trace = out / (key + ".jsonl")
    packed = trace.with_suffix(".gz")
    if packed.exists() or trace.exists():
        raise FileExistsError(key)
    config = out / (key + ".ini")
    shutil.copyfile(out / "tools/R19E/root_schedule/fixture/probe.ini", config)
    sides = [entry, "control/special.def" if mode == "special" else "control/peer.def"]
    fight = "data/clock.def" if mode == "clock" else "data/round.def"
    cmd = [out / "S0.exe", "-p1", sides[seat], "-p1.color", "1", "-p2", sides[1-seat],
           "-p2.color", "1", "-fight", fight, "-config", config, "-s", "stages/gap.def",
           "-time", "99", "-rounds", "2", "-windowed", "-nojoy", "-nosound", "-speedtest"]
    env = dict(os.environ, S0_SEAT=str(seat), S0_TRACE=str(trace), S0_MODE=mode,
               S0_RESTORE=str(int(restore)), SDL_AUDIODRIVER="dummy", GOMAXPROCS="2")
    env.pop("S0_FIXTURES", None)
    with log.open("wb") as stream:
        subprocess.run(cmd, cwd=out, env=env, check=True, timeout=240,
                       stdout=stream, stderr=subprocess.STDOUT, creationflags=NO_WINDOW)
    with trace.open("rb") as src, gzip.open(packed, "wb", compresslevel=3) as dst:
        shutil.copyfileobj(src, dst)
    trace.unlink()
    print(key, packed.stat().st_size, flush=True)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--modes", nargs="+", choices=MODES, default=MODES)
    parser.add_argument("--seats", nargs="+", type=int, choices=[0, 1], default=[0, 1])
    parser.add_argument("--restore", nargs="+", type=int, choices=[0, 1], default=[0, 1])
    args = parser.parse_args()
    out = args.out.resolve()
    check_space(out)
    entry = stage(out, args.archive)
    for mode in args.modes:
        for seat in args.seats:
            for restore in args.restore:
                run(out, entry, mode, seat, restore)
