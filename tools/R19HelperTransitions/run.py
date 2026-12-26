"""Build from the exact engine tree and run audit scenarios in disposable folders."""

import argparse
import hashlib
import io
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import zipfile


TOOL = Path(__file__).resolve().parent
PROJECT = "f7747237bd020c48afaab08c3d3de0a07ce598e2"
ENGINE = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
ARCHIVE = "299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698"
FIGHT_TIMING = {
    "start.waittime": 3,
    "round.default.displaytime": 1,
    "round.single.displaytime": 1,
    "round.final.displaytime": 1,
    "fight.sndtime": 0,
    "callfight.time": 2,
    "ctrl.time": 3,
}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def git(repo, *args):
    return subprocess.check_output(["git", "-C", str(repo), *args])


def build(repo, target, bash):
    target.mkdir(parents=True)
    with zipfile.ZipFile(io.BytesIO(git(repo, "archive", "--format=zip", ENGINE))) as archive:
        archive.extractall(target)
    patch = TOOL / "instrumentation.patch"
    git(target, "apply", "--check", str(patch))
    git(target, "apply", str(patch))
    shutil.copyfile(TOOL / "probe.go.txt", target / "src/r19_transition_probe.go")
    env = dict(os.environ, BUILD_FFMPEG="no", DEBUG_BUILD="1")
    subprocess.run([str(bash), "./build/build.sh", "Win64"], cwd=target, env=env, check=True)


def terry(archive, dest):
    with zipfile.ZipFile(archive) as package:
        files = [PurePosixPath(member.filename) for member in package.infolist() if not member.is_dir()]
        def_file, = [member for member in files if member.name == "Terry-KOF98.def"]
        for member in files:
            relative = member.relative_to(def_file.parent)
            if ".." in relative.parts or any(":" in part or "\\" in part for part in relative.parts):
                raise ValueError(f"Unsafe archive member {member}")
            target = dest.joinpath(*relative.parts)
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(package.read(member.as_posix()))
    return (dest / def_file.name).name


def prepare(resources, runtime, archive, run, scenario):
    run.mkdir(parents=True)
    for folder in ("data", "external", "font"):
        shutil.copytree(resources / folder, run / folder)
    for folder in ("data", "external", "font", "lib"):
        shutil.copytree(runtime / folder, run / folder, dirs_exist_ok=True)
    for folder in ("sound", "video"):
        if (resources / folder).is_dir():
            shutil.copytree(resources / folder, run / folder)
    for suffix in ("def", "sff"):
        source = resources / f"stages/kfm.{suffix}"
        (run / "stages").mkdir(exist_ok=True)
        shutil.copyfile(source, run / f"stages/kfm.{suffix}")
    (run / "save").mkdir()
    config = (resources / "save/config.ini").read_text(encoding="utf-8")
    config, count = re.subn(r"(?m)^ButtonAssist\s*=\s*\d+", "ButtonAssist = 0", config, count=1)
    assert count == 1
    (run / "save/config.ini").write_text(config, encoding="utf-8")
    fight = run / "data/fight.def"
    config = fight.read_text(encoding="utf-8")
    for key, value in FIGHT_TIMING.items():
        config, count = re.subn(r"(?m)^" + re.escape(key) + r"\s*=\s*-?\d+", f"{key} = {value}", config, count=1)
        assert count == 1, key
    fight.write_text(config, encoding="utf-8")

    names = {}
    for fighter in set(scenario["fighters"]):
        dest = run / "chars" / fighter
        if fighter == "terry":
            names[fighter] = fighter + "/" + terry(archive, dest)
            continue
        dest.mkdir(parents=True)
        for suffix in ("sff", "cns"):
            shutil.copyfile(resources / f"chars/kfm/kfm.{suffix}", dest / f"kfm.{suffix}")
        for suffix in ("def", "cmd", "air"):
            shutil.copyfile(TOOL / f"fixtures/probe.{suffix}", dest / f"probe.{suffix}")
        source = "transitions" if fighter == "fixture" else "opponent"
        cns = (TOOL / f"fixtures/{source}.cns").read_text(encoding="utf-8")
        cns = cns.replace("@ATTACK@", str(int(scenario.get("opponentAttack", False))))
        cns = cns.replace("@PAUSE@", str(int(scenario.get("pause", False))))
        (dest / "probe.cns").write_text(cns, encoding="ascii")
        names[fighter] = fighter + "/probe.def"
    return [names[fighter] for fighter in scenario["fighters"]]


def replay(args):
    runtime, resources, archive, out = (p.resolve() for p in (args.runtime, args.resources, args.archive, args.out))
    scenarios = json.loads((TOOL / "scenarios.json").read_text(encoding="utf-8"))
    if args.scenario:
        scenarios = [scenario for scenario in scenarios if scenario["name"] in args.scenario]
        if set(args.scenario) != {scenario["name"] for scenario in scenarios}:
            raise ValueError("Unknown scenario requested")
    if any("terry" in scenario["fighters"] for scenario in scenarios) and sha(archive) != ARCHIVE:
        raise ValueError("Authorized archive SHA-256 does not match")
    exe = runtime / "Ikemen_GO.exe"
    print("Engine binary SHA-256", sha(exe), flush=True)
    for scenario in scenarios:
        name = scenario["name"]
        run = out / name
        p1, p2 = prepare(resources, runtime, archive, run, scenario)
        trace = run / "trace.ndjson"
        settings = run / "scenario.json"
        settings.write_text(json.dumps({
            "frames": scenario["frames"],
            "seed": 1337,
            "attackAt": scenario.get("attackAt", -1),
            "stimuli": [dict(at=at, seat=seat, lifeDelta=delta) for at, seat, delta in scenario.get("stimuli", [])],
        }), encoding="ascii")
        env = dict(os.environ, R19_TRANSITION_TRACE=str(trace), R19_TRANSITION_SCENARIO=str(settings))
        env["PATH"] = os.pathsep.join((str(runtime / "lib"), env.get("PATH", "")))
        command = [str(exe), "-p1", p1, "-p2", p2, "-s", "stages/kfm.def",
                   "-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound"]
        with (run / "engine.log").open("wb") as log:
            result = subprocess.run(command, cwd=run, env=env, stdout=log, stderr=log, timeout=120)
        if result.returncode or not trace.exists():
            raise RuntimeError(f"{name}: engine exit {result.returncode}, see {run / 'engine.log'}")
        with trace.open(encoding="utf-8") as records:
            last = json.loads(list(records)[-1])
        if last["event"] != "done" or last["frame"] != scenario["frames"] - 1:
            raise RuntimeError(f"{name}: trace is incomplete")
        print(name, scenario["frames"], last["seq"], sha(trace), flush=True)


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
