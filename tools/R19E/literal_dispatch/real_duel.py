"""Mirror actual single-player inputs on two intact characters. Only write under build/."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import sys

from native import ROOT, PIN, require
import observer
from real_dependencies import ACTOR, PEER, review
from real_trace import project, report

CASES = ("chain", "palette11", "recover")


def buttons(case, side):
    keys = []

    def press(seat, t, end, pattern):
        if seat == 2:
            pattern = pattern.translate(str.maketrans("LR", "RL"))
        keys.append(dict(Side=seat, From=t, To=end, Keys=pattern))

    def motion(t, sequence):
        for i, text in enumerate(sequence.split()):
            press(3-side, t+i, t+i, text)

    for t in (8, 93, 178, 263, 348):
        motion(t, "D DR R Rx")
    press(3-side, 430, 451, "R")
    motion(456, "D DR R D DR R Rx")
    if case == "recover":
        press(side, 551, 551, "xa")
    return keys


def stage(engine, tool, paths):
    sys.path[:0] = [str(tool), str(tool.parent / "five_case")]
    import prepare
    prepare.ROOT = ROOT
    import sample

    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"],
            "unexpected engine")
    archives = {sample.sha(p): p for p in paths}
    sources = {}
    for label, digest, definition, _, record in prepare.inventory():
        if label in (ACTOR, PEER):
            sources[label] = sample.stage_case(engine, label, archives[digest], digest, definition, record)
    # Keep both DEF, state, command, palette, SFF and AIR files intact.
    for f in ("blank.def", "round.def"):
        sample.write_bytes(engine / "data" / f, sample.fixed_text(f).encode("ascii"))
    sample.write_bytes(engine / "stages/gap120.def",
                       sample.fixed_text("empty.def.in").format(right=60).encode("ascii"))
    return sample, sources, proof


def run(engine, out, sample, sources, case, side):
    out.mkdir()
    moves = buttons(case, side)
    plan = dict(Seed=191702, Round=1, Stop=573, Aliases=sources[ACTOR]["aliases"], Keys=moves)
    sample.write_bytes(out / "plan.json", json.dumps(plan).encode("ascii"))
    sample.write_bytes(out / "probe.ini", sample.fixed_text("probe.ini").encode("ascii"))
    palette = 11 if case == "palette11" else 12
    pair = [(sources[ACTOR]["entry"], palette), (sources[PEER]["entry"], 1)]
    if side == 2:
        pair.reverse()
    a, b = pair
    cmd = [engine / sample.BINARY, "-p1", a[0], "-p1.color", str(a[1]), "-p2", b[0],
           "-p2.color", str(b[1]), "-fight", "data/round.def", "-config", out / "probe.ini",
           "-s", "stages/gap120.def", "-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound"]
    trace = out / "trace.gz"
    env = dict(os.environ, ROOT_PLAN=str(out / "plan.json"), ROOT_TRACE=str(trace), ROOT_SIDE=str(side),
               SDL_AUDIODRIVER="dummy", PATH=str(engine / "lib") + os.pathsep + os.environ["PATH"])
    with (out / "console.log").open("xb") as log:
        subprocess.run(cmd, cwd=engine, env=env, timeout=600, stdout=log, stderr=subprocess.STDOUT,
                       creationflags=sample.CREATE_FLAGS, check=True)
    print(case, side, flush=True)
    return project(sample.frames(trace), case, side, moves)


def main(args):
    out = args.out.resolve()
    require((ROOT / "build").resolve() in out.parents, "use a fresh directory below build")
    out.mkdir(parents=True)
    dependencies = review(args.archives)
    tool = observer.build(out, args.repo, args.libs)
    engine = out / "build/probe"
    sample, sources, proof = stage(engine, tool, args.archives)
    results = {(case, side): run(engine, out / (case + str(side)), sample, sources, case, side)
               for case in CASES for side in (1, 2)}
    report(out, results, dependencies, proof, args.check)


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--repo", type=Path, required=True)
    p.add_argument("--libs", type=Path, required=True)
    p.add_argument("--archives", type=Path, nargs=5, required=True)
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("--check", action="store_true", help="compare with the sanitized records")
    try:
        main(p.parse_args())
    except Exception as exc:
        p.exit(1, f"Local verification failed ({type(exc).__name__}). Check private logs.\n")
