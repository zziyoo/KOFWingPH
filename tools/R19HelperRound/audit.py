"""Run consecutive-round audits using the pinned transition audit's host setup."""

import argparse
import io
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import zipfile


TOOL = Path(__file__).resolve().parent
PARENT_TOOL = TOOL.parent / "R19HelperTransitions"
sys.path.insert(0, str(PARENT_TOOL))
try:
    from run import ARCHIVE, ENGINE, git, prepare, sha
finally:
    sys.path.pop(0)


BASE = "1a6b201cb08028941e5ca3c0d4b04a31b3d26187"


def scenarios():
    return json.loads((TOOL / "scenarios.json").read_text(encoding="utf-8"))


def build(engine, runtime, bash):
    runtime.mkdir(parents=True)
    with zipfile.ZipFile(io.BytesIO(git(engine, "archive", "--format=zip", ENGINE))) as archive:
        archive.extractall(runtime)
    patch = str(TOOL / "instrumentation.patch")
    git(runtime, "apply", "--check", patch)
    git(runtime, "apply", patch)
    shutil.copyfile(TOOL / "probe.go.txt", runtime / "src/r19_round_probe.go")
    env = dict(os.environ, BUILD_FFMPEG="no", DEBUG_BUILD="1")
    subprocess.run([str(bash), "./build/build.sh", "Win64"], cwd=runtime, env=env, check=True)


def replay(args):
    runtime, resources, archive, out = (p.resolve() for p in (args.runtime, args.resources, args.archive, args.out))
    suite = scenarios()
    if args.scenario:
        suite = [scene for scene in suite if scene["name"] in args.scenario]
        if {scene["name"] for scene in suite} != set(args.scenario):
            raise ValueError("Unknown scenario")
    if any("terry" in scene["fighters"] for scene in suite) and sha(archive) != ARCHIVE:
        raise ValueError("Authorized archive SHA-256 does not match")
    exe = runtime / "Ikemen_GO.exe"
    print("Engine binary SHA-256", sha(exe), flush=True)
    for scene in suite:
        name = scene["name"]
        run = out / name
        p1, p2 = prepare(resources, runtime, archive, run, scene)
        if "fixture" in scene["fighters"]:
            dest = run / "chars/fixture"
            for ext in ("air", "cmd"):
                shutil.copyfile(TOOL / f"fixtures/round.{ext}", dest / f"probe.{ext}")
            script = (TOOL / "fixtures/round.cns").read_text(encoding="utf-8")
            (dest / "probe.cns").write_text(script.replace("@LEADER@", str(scene["winner"])), encoding="ascii")
        settings = run / "scenario.json"
        settings.write_text(json.dumps(dict(scene, seed=1337)), encoding="ascii")
        trace = run / "trace.ndjson"
        env = dict(os.environ, R19_ROUND_TRACE=str(trace), R19_ROUND_SCENARIO=str(settings))
        env["PATH"] = os.pathsep.join((str(runtime / "lib"), env.get("PATH", "")))
        command = [str(exe), "-p1", p1, "-p2", p2, "-s", "stages/kfm.def",
                   "-time", "99", "-rounds", "2", "-windowed", "-nojoy", "-nosound"]
        with (run / "engine.log").open("wb") as output:
            result = subprocess.run(command, cwd=run, env=env, stdout=output, stderr=output, timeout=120)
        if result.returncode or not trace.exists():
            raise RuntimeError(f"{name}: engine exit {result.returncode}, see {run / 'engine.log'}")
        last = None
        with trace.open(encoding="utf-8") as records:
            for line in records:
                last = json.loads(line)
        if last is None or last["event"] != "done" or last["round"] != 2:
            raise RuntimeError(f"{name}: round two fight window not reached")
        print(name, last["frame"]+1, last["seq"], sha(trace), flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    command = commands.add_parser("build")
    for option in ("engine", "runtime", "bash"):
        command.add_argument("--" + option, required=True, type=Path)
    command = commands.add_parser("replay")
    for option in ("runtime", "resources", "archive", "out"):
        command.add_argument("--" + option, required=True, type=Path)
    command.add_argument("--scenario", action="append")
    args = parser.parse_args()
    if args.command == "build":
        build(args.engine.resolve(), args.runtime.resolve(), args.bash.resolve())
    else:
        replay(args)


if __name__ == "__main__":
    main()
