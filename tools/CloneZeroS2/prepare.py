"""Prepare two private, offline builds. No archived inputs or compiled files go into Git."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from CloneZeroS1 import native as s1
from build import PIN, check_space, digest, NO_WINDOW

BASELINE = "17784d671ab818b47595d0e64998bc080a5a3be1"


def patched(folder, source, before, after):
    data = source.read_text("utf8")
    if data.count(before) != 1:
        raise ValueError(source.name)
    dest = folder / source.name
    dest.write_text(data.replace(before, after), "utf8", newline="\n")
    return dest


def replace_region(file, first, tail, content):
    data = file.read_text("utf8")
    if data.count(first) != 1:
        raise ValueError(first)
    a = data.index(first)
    b = data.index(tail, a)
    file.write_text(data[:a] + content + data[b:], "utf8", newline="\n")


def overlay(base, out, candidate):
    src = base / "src"
    files = {
        src / "s0_observe.go": HERE / "bridge.go.txt",
        src / "s2_observe.go": HERE / "observe.go.txt",
        src / "system.go": patched(out, src / "system.go",
            "\t\t// If next round\n\t\tif !s.runNextRound() {",
            "\t\tif s.tickFrame() { s2Boundary() }\n\t\tif !s.runNextRound() {"),
    }
    system = files[src / "system.go"]
    patched(out, system, "return s.anyHardButton()\n}", "return s2Button()\n}")
    if candidate:
        files[src / "s2_contact.go"] = HERE / "contact.go.txt"
        files[src / "char.go"] = patched(out, src / "char.go",
            "if sb, ok := c.gi().states[-1]; ok {",
            "if c.helperIndex == 0 { s2Decide(c) } else if sb, ok := c.gi().states[-1]; ok {")
        char = files[src / "char.go"]
        replace_region(char, "\tcanguard := !c.asf(ASF_unguardable)", "\t// If using ReversalDef or hitting",
                       "\thitResult, s2Amount := s2Contact(c, getter, hd, attackMul[0]*(float32(c.gi().attackBase)/100))\n")
        for field in ("hitdamage", "guarddamage"):
            patched(out, char, "getter.ghv.damage += getter.computeDamage(float64(hd." + field +
                    "), getter.ghv.kill, false, attackMul[0]*(float32(c.gi().attackBase)/100), c, bnd)",
                    "getter.ghv.damage += s2Amount")
        replace_region(char, "\t\t} else if c.ghv.guarded &&\n\t\t\t(c.ghv.damage < c.life",
                       "\t\t// Prepare down get hit offset", "\t\t} else { s2React(c, pn) }\n")
        files[src / "system_sdl.go"] = patched(out, src / "system_sdl.go",
            "windowFlags |= sdl.WINDOW_HIDDEN",
            "if duel.visible { windowFlags |= sdl.WINDOW_SHOWN } else { windowFlags |= sdl.WINDOW_HIDDEN }")
        window = files[src / "system_sdl.go"]
        patched(out, window, "case sdl.KeyboardEvent:", "case sdl.KeyboardEvent:\n\t\t\ts2Tap(t)")
        patched(out, window, "case sdl.WINDOWEVENT_FOCUS_LOST:",
                "case sdl.WINDOWEVENT_FOCUS_LOST:\n\t\t\tclear(duel.taps[:])")
    return files


def assemble(base, out, candidate, build):
    check_space(out.parent)
    out.mkdir(exist_ok=True)
    # Source members, common scripts and fonts are hard links to the verified tree.
    s1.prepare(base, out, write=True)
    stage = out / "stages/duel.def"
    stage.write_bytes((base / s1.FIXTURE / "empty.def.in").read_bytes().replace(b"{right}", b"60"))
    (out / "probe.ini").write_bytes((base / s1.FIXTURE / "probe.ini").read_bytes())
    files = overlay(base, out, candidate)
    mapping = out / "overlay.json"
    mapping.write_text(json.dumps({"Replace": {str(k): str(v) for k,v in files.items()}}), "ascii")
    exe = out / "duel.exe"
    manifest = out / "build.json"
    meta = dict(engine=PIN, hidden=True, candidate=candidate,
                overlay={k.name: digest(v) for k,v in files.items()})
    if build:
        check_space(out)
        env = dict(os.environ, CGO_ENABLED="1", GOTOOLCHAIN="local", GOTELEMETRY="off",
                   GOPROXY="off", GOSUMDB="off", GOENV="off", GOMAXPROCS="2")
        cmd = ["go", "build", "-mod=readonly", "-trimpath", "-buildvcs=false", "-overlay=" + str(mapping),
               "-ldflags", "-s -w -X main.Version=5dac5ca-s2", "-o", str(exe), "./src"]
        with (out / "compile.log").open("wb") as log:
            subprocess.run(cmd, cwd=base, env=env, check=True, creationflags=NO_WINDOW,
                           stdout=log, stderr=subprocess.STDOUT)
        check_space(out)
        meta["binary"] = digest(exe)
        manifest.write_text(json.dumps(meta, indent=2), "ascii")
    else:
        meta["binary"] = digest(exe)
        s1.check(json.loads(manifest.read_bytes()) == meta, "stale duel build")
    return meta


def prepare(base, out, archive, repo, build):
    check_space(out.parent)
    out.mkdir(exist_ok=True)
    src = s1.s0.load_source(archive)
    provenance, files = s1.s0.provenance(base, archive, src)
    s1.verify_base(repo, base, out)
    variants = s1.s0.preambles(src, files, provenance["commonRawSha256"])
    receipt = dict(baseline=BASELINE, hidden=True, archive=src.receipt["archiveSha256"],
                   definition=src.receipt["definitionSha256"], name=files["DEF"],
                   orders={order: s1.s0.sha(b"[" + b",".join(x.rstrip() for x in rows) + b"]")
                           for order,rows in variants.items()})
    for role in ("native", "candidate"):
        receipt[role] = assemble(base, out/role, role == "candidate", build)
    receipt["assets"] = {p.relative_to(out/"candidate").as_posix(): digest(p)
                         for k in ("chars/zero", "data", "external", "font", "stages/duel.def", "probe.ini")
                         for folder in [out/"candidate"/k]
                         for p in ([folder] if folder.is_file() else sorted(folder.rglob("*"))) if p.is_file()}
    (out/"private.json").write_text(json.dumps(receipt, indent=2), "ascii")
    print(json.dumps({k:v for k,v in receipt.items() if k!="assets"}, indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--repo", type=Path, required=True)
    parser.add_argument("--build", action="store_true")
    a = parser.parse_args()
    prepare(a.base.resolve(), a.out.resolve(), a.archive, a.repo, a.build)
