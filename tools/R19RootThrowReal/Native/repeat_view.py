"""F9 view telemetry. All extra fields are read at end, after the engine's ordinary observation."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess

from audit_wakeup import require
from probe800 import check_exe
from repeat_probe import trials
from wakeup_probe import private_room, replay


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def prepare(engine, output):
    check_exe(engine.parent)
    expected = "ac1baead25b5b9f52f6a9178cf8f97913ca21cb8f71c6a72f0bc459210cad0e2"
    require(digest(engine / "src/observe_throw.go") == expected, "not the pinned slot observer")
    output.mkdir(parents=True, exist_ok=False)
    for name in ("src", "lib"):
        shutil.copytree(engine / name, output / name)
    for name in ("go.mod", "go.sum"):
        shutil.copyfile(engine / name, output / name)
    path = output / "src/observe_throw.go"
    src = path.read_bytes()
    end = b'traceThrow("end",sys.chars[i][0],epoch,gameClock,sys.gameTime())'
    view = (b';a:=sys.chars[i][0];traceThrow("view",a,sys.cam.Pos[0],sys.cam.Scale,sys.cam.leftest,'
            b'sys.cam.rightest,sys.xmin,sys.xmax,sys.cam.tension,sys.cam.leftestvel,sys.cam.rightestvel,'
            b'a.interPos[0],a.vel[0],a.widthEdge,a.csf(CSF_movecamera_x),sys.cam.zoomEnabled(),sys.gameWidth)')
    require(src.count(end) == 1, "end hook missing")
    path.write_bytes(src.replace(end, end+view))
    subprocess.run(["go", "build", "-trimpath", "-ldflags", "-s -w", "-o", "Ikemen_GO.exe", "./src"],
                   check=True, cwd=output, env=dict(os.environ, CGO_ENABLED="1", GOPROXY="off"))


def capture(root, source):
    for seat in (0, 1):
        for name in ("triple", "late"):
            room = f"{name}-{seat}-0"
            private_room(source, root / room)
            replay(root, dict(dict(trials(seat))[name], room=room), False)


def check(root):
    engine = root / "engine"
    recorded = digest(engine / "src/observe_throw.go")
    require(recorded == "e29a378222f5aa2355eab3d0adec5ab960cb047227f7398881e954de377d78f9", "view hook")
    result = []
    for seat in (0, 1):
        for name in ("triple", "late"):
            room = f"{name}-{seat}-0"
            reference = root.parent / "native" / room
            here = root / room
            require((here/"input.json").read_bytes() == (reference/"input.json").read_bytes(), "input drift")
            trace = (here/"trace.jsonl").read_bytes().splitlines(keepends=True)
            raw = [json.loads(line) for line in trace]
            baseline = b"".join(line for line, r in zip(trace, raw) if r[1] != "view")
            require(baseline == (reference/"trace.jsonl").read_bytes(), "observer disturbed the match")
            views = {(t, a): extra for t, tag, a, *_, extra, slots in raw if tag == "view"}
            n = dict(trials(seat))[name]["frames"]
            require(len(views) == n*2, "truncated camera")
            for t in range(n):
                v = views[t, 0]
                require(v[:9] == views[t, 1][:9] and v[6] == 60 and v[13:] == [False, 320], "unexpected stage")
            edges = []
            for row in raw:
                if row[1] != "acquire":
                    continue
                t = row[0]
                before = views[t, seat]
                first = views[t+1, seat]
                require(first[11] == [60, 60], "missing Width")
                x = max(before[4]+60, min(row[11], before[5]-60))
                require(abs(first[9]-x)<.00003, "Width applied with the wrong view")
                edges.append(dict(tick=t, center=before[0], scale=before[1], left=before[4],
                                  right=before[5], issuerX=row[11], firstBindX=first[9]))
            require(len(edges) == (3 if name=="triple" else 2), "incomplete Width checks")
            result.append(dict(name=name, seat=seat, frames=n, edges=edges,
                               traceSha256=digest(here/"trace.jsonl")))
    return dict(sourceSha256=recorded, observedFrames=sum(r["frames"] for r in result), rows=result)


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("view", type=Path, help="sibling of the private F9 native directory")
    p.add_argument("--build", type=Path, help="original F7 wake/engine with instrumented source")
    p.add_argument("--capture", type=Path, help="immutable F6 match template")
    args = p.parse_args()
    base = args.view.resolve()
    if args.build:
        prepare(args.build.resolve(), base / "engine")
    if args.capture:
        capture(base, args.capture.resolve())
    print(json.dumps(check(base), indent=2))
