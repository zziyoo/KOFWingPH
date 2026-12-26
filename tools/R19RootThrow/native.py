"""Run native 1v1 scripted pad inputs, record actual root transitions and replay restores."""
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import sys
import zipfile

HERE = Path(__file__).resolve().parent
CASE = json.loads((HERE.parents[1] / "docs/r19-e20-five-case/standard-receipt.json").read_text())["cases"][1]
TIMES = {"start.waittime": 3, "round.default.displaytime": 1, "round.single.displaytime": 1,
         "round.final.displaytime": 1, "fight.sndtime": 0, "callfight.time": 2, "ctrl.time": 3}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def prepare(work, resources, archive):
    if sha(archive.read_bytes()) != CASE["archiveSha256"]:
        raise ValueError("wrong original")
    run = work / "match"
    run.mkdir()
    for base, folders in [(resources, ("data", "external", "font", "video", "sound", "chars/kfm")),
                          (work / "engine", ("data", "external", "font", "lib"))]:
        for folder in folders:
            if (base / folder).exists():
                shutil.copytree(base / folder, run / folder, dirs_exist_ok=True)
    (run / "stages").mkdir()
    for suffix in ("def", "sff"):
        f = f"stages/kfm.{suffix}"
        shutil.copyfile(resources / f, run / f)
    (run / "save").mkdir()
    config = (resources / "save/config.ini").read_text(encoding="utf-8")
    config, n = re.subn(r"(?m)^ButtonAssist\s*=\s*\d+", "ButtonAssist = 0", config, count=1)
    assert n == 1
    (run / "save/config.ini").write_text(config, encoding="utf-8")
    fight = run / "data/fight.def"
    text = fight.read_text(encoding="utf-8")
    for k, v in TIMES.items():
        text, n = re.subn(r"(?m)^"+re.escape(k)+r"\s*=\s*-?\d+", f"{k} = {v}", text, count=1)
        assert n == 1
    fight.write_text(text, encoding="utf-8")
    with zipfile.ZipFile(archive) as z:
        definition, = [PurePosixPath(n) for n in z.namelist() if n.lower().endswith(".def")
                       and sha(z.read(n)) == CASE["definitionSha256"]]
        for n in z.namelist():
            if n.endswith("/"):
                continue
            rel = PurePosixPath(n).relative_to(definition.parent)
            if ".." in rel.parts or ":" in n or "\\" in n:
                raise ValueError("invalid member")
            target = run / "chars/cz" / rel
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(z.read(n))
    (run / "definition").write_text("cz/" + definition.name)


def replay(work, scenario, restore=False):
    run = work / scenario.get("room", "match")
    exe = work / "engine/Ikemen_GO.exe"
    cz = (run / "definition").read_text()
    seats = [cz, cz if scenario["opponent"] == "mirror" else "kfm/kfm.def"]
    if scenario["seat"]:
        seats.reverse()
    inputs = [[0, 0] for _ in range(scenario["frames"])]
    for seat, first, last, keys in scenario["pads"]:
        for t in range(first, last + 1):
            inputs[t][seat] |= keys
    config = dict(frames=len(inputs), inputs=inputs, restore=restore)
    (run / "input.json").write_text(json.dumps(config))
    trace = run / "trace.jsonl"
    trace.write_bytes(b"")
    cmd = [exe, "-p1", seats[0], "-p2", seats[1], "-s", "stages/kfm.def",
           "-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound"]
    if scenario.get("low") or "life" in scenario:
        cmd += [f"-p{2-scenario['seat']}.life", str(scenario.get("life", 200))]
    with (run / "match.log").open("wb") as log:
        subprocess.run(cmd, cwd=run, stdout=log, stderr=log, timeout=600,
                       env=dict(os.environ, PATH=str(exe.parent / "lib")+os.pathsep+os.environ["PATH"]),
                       check=True)
    rows = [json.loads(s) for s in trace.read_bytes().splitlines()]
    if [(r[0], r[2]) for r in rows if r[1] == "end"] != [(t, i) for t in range(len(inputs)) for i in range(2)]:
        raise ValueError("incomplete ticks")
    return rows


if __name__ == "__main__":
    prepare(*(Path(s).resolve() for s in sys.argv[1:]))
