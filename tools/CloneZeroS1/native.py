"""Capture S1 in an offline Ikemen overlay over the verified S0 build."""
from argparse import ArgumentParser
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "CloneZeroS0"))
import audit_native as s0
from build import check_space, digest, export, instrument, NO_WINDOW, PIN

FIXTURE = "tools/R19E/root_schedule/fixture"
SLOTS = ("CMD", "ST", "ST0", "ST1", "ST2", "STCOMMON")
CASES = json.loads((HERE / "cases.json").read_bytes())


def check(ok, label):
    if not ok:
        raise ValueError("S1 native mismatch at " + label)


def names(folder):
    return {p.relative_to(folder).as_posix() for p in folder.rglob("*") if p.is_file()}


def verify_base(repo, base, out):
    """Recreate the S0 source edits independently, without another engine build."""
    check_space(out)
    if shutil.disk_usage(out).free < 3 * 1024**3 + 12 * 1024**2:
        raise RuntimeError("insufficient headroom for temporary source verification")
    with TemporaryDirectory(dir=out) as tmp:
        expected = Path(tmp)
        export(repo, PIN, expected, "src", "go.mod", "go.sum", "data", "external", "font")
        instrument(expected)
        for folder in ("src", "data", "external", "font"):
            extra = {"round.def", "blank.def", "clock.def"} if folder == "data" else set()
            check(names(base / folder) == names(expected / folder) | extra, folder)
        for file in expected.rglob("*"):
            if file.is_file():
                rel = file.relative_to(expected)
                check(file.read_bytes() == (base / rel).read_bytes(), str(rel))


def overlay_files(base, out, *, write):
    files = {base / "src/s0_observe.go": HERE / "observe.go.txt"}
    for name, needle, code in (
            ("char.go", "\tcl.commandUpdate()", "s1Input()"),
            ("bytecode.go", "func (sb *StateBytecode) run(c *Char) (changeState bool) {", "s1Phase(c,sb)")):
        source = base / "src" / name
        text = source.read_text("utf8")
        check(text.count(needle) == 1, name)
        target = out / name
        blob = text.replace(needle, needle + "\n\t" + code).encode("utf8")
        if write:
            target.write_bytes(blob)
        check(target.read_bytes() == blob, name)
        files[source] = target
    return files


def check_build(base, out):
    meta = json.loads((out / "observer.json").read_bytes())
    check(set(meta) == {"pin", "binary", "go", "overlay"}, "build receipt")
    files = overlay_files(base, out, write=False)
    check(meta["pin"] == PIN and meta["binary"] == digest(out / "S1.exe"), "S1 binary")
    check(meta["overlay"] == {k.name: digest(v) for k, v in files.items()}, "overlay")
    check(json.loads((out / "overlay.json").read_bytes()) ==
          {"Replace": {str(k): str(v) for k, v in files.items()}}, "overlay mapping")
    return meta


def build(base, out):
    check_space(out)
    files = overlay_files(base, out, write=True)
    overlay = out / "overlay.json"
    overlay.write_text(json.dumps({"Replace": {str(k): str(v) for k, v in files.items()}}), "ascii")
    env = dict(os.environ, CGO_ENABLED="1", GOTOOLCHAIN="local", GOTELEMETRY="off",
               GOPROXY="off", GOSUMDB="off", GOENV="off", GOMAXPROCS="2")
    cmd = ["go", "build", "-mod=readonly", "-trimpath", "-buildvcs=false", "-overlay=" + str(overlay),
           "-ldflags", "-s -w -X main.Version=5dac5ca-s1", "-o", str(out / "S1.exe"), "./src"]
    subprocess.run(cmd, cwd=base, env=env, check=True, creationflags=NO_WINDOW)
    check_space(out)
    receipt = dict(pin=PIN, binary=digest(out / "S1.exe"),
                   go=subprocess.check_output(["go", "version"], env=env, text=True).strip(),
                   overlay={k.name: digest(v) for k, v in files.items()})
    (out / "observer.json").write_text(json.dumps(receipt, indent=2), encoding="ascii")


def prepare(base, out, *, write):
    check_space(out)
    for folder in ("data", "external", "font", "chars"):
        for source in (base / folder).rglob("*"):
            if not source.is_file():
                continue
            target = out / source.relative_to(base)
            if write and not target.exists():
                target.parent.mkdir(parents=True, exist_ok=True)
                os.link(source, target)
            check(source.samefile(target), "asset link")
        check(names(base / folder) == names(out / folder), "asset directory")
    probe = (base / FIXTURE / "probe.ini").read_bytes().replace(b"\r\n", b"\n")
    check(s0.sha(probe) == s0.history.manifest()["fixture"]["probe.ini"], "probe config")
    stage = (base / FIXTURE / "empty.def.in").read_bytes().replace(
        b"p1startx = -60", b"p1startx = -95").replace(b"{right}", b"95")
    if write:
        (out / "stages").mkdir(exist_ok=True)
        (out / "stages/gap.def").write_bytes(stage)
    check((out / "stages/gap.def").read_bytes() == stage, "stage")


def mirrored(mask, seat):
    return (mask & ~12) | ((mask & 8) >> 1) | ((mask & 4) << 1) if seat else mask


def run(base, out, files, case, seat, restore, resume):
    check_space(out)
    key = f"{case}-{seat}-{restore}"
    final = out / (key + ".gz")
    if final.exists():
        if resume:
            return
        raise FileExistsError(key)
    trace = out / (key + ".part")
    config = out / (key + ".ini")
    shutil.copyfile(base / FIXTURE / "probe.ini", config)
    sides = ["zero/" + files["DEF"], "control/peer.def"]
    cmd = [out / "S1.exe", "-p1", sides[seat], "-p1.color", "1", "-p2", sides[1-seat],
           "-p2.color", "1", "-fight", "data/round.def", "-config", config, "-s", "stages/gap.def",
           "-time", "99", "-rounds", "2", "-windowed", "-nojoy", "-nosound", "-speedtest"]
    env = dict(os.environ, S1_SEAT=str(seat), S1_TRACE=str(trace), S1_RESTORE=str(restore),
               S1_KEYS=json.dumps([mirrored(m, seat) for m in CASES[case]]),
               S1_SLOTS=json.dumps({files[k]: k for k in SLOTS}),
               SDL_AUDIODRIVER="dummy", GOMAXPROCS="2")
    env.pop("S0_FIXTURES", None)
    with (out / (key + ".log")).open("wb") as stream:
        subprocess.run(cmd, cwd=out, env=env, check=True, timeout=180,
                       stdout=stream, stderr=subprocess.STDOUT, creationflags=NO_WINDOW)
    trace.rename(final)
    print(key, final.stat().st_size, flush=True)


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--repo", type=Path, required=True)
    parser.add_argument("--build", action="store_true")
    parser.add_argument("--resume", action="store_true")
    parser.add_argument("--cases", nargs="+", choices=CASES, default=list(CASES))
    parser.add_argument("--seats", nargs="+", type=int, choices=[0, 1], default=[0, 1])
    parser.add_argument("--restore", nargs="+", type=int, choices=[0, 1], default=[0, 1])
    args = parser.parse_args()
    base, out = args.base.resolve(), args.out.resolve()
    check_space(out.parent)
    out.mkdir(exist_ok=True)
    src = s0.load_source(args.archive)
    _, files = s0.provenance(base, args.archive, src)
    verify_base(args.repo, base, out)
    if args.build:
        check(not any(out.glob("*.gz")), "use a fresh output for a new build")
        build(base, out)
    check_build(base, out)
    prepare(base, out, write=True)
    for case in args.cases:
        for seat in args.seats:
            for restore in args.restore:
                run(base, out, files, case, seat, restore, args.resume)
