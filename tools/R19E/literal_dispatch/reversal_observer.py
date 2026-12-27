"""Read-only MoveReversed probe. Raw traces and staged archives stay under build/."""
import json
import os
import subprocess
import sys

import observer
from native import ROOT, PIN, require
from real_dependencies import ACTOR, PEER

COUNTER = "Krizalid"

# Insert *before* each numbered line in 5dac5ca, preserving the original branch.
TAPS = {
    "char.go": {
        4982: 'revTap("reset.before", c)',
        4983: 'revTap("reset.after", c)',
        12532: 'revTap("age", c)',
        13063: 'revTap("commit.before", c)',
        13064: 'revTap("commit.after", c)',
        14232: 'revTap("hit", c)',
        14242: 'revSource(c, getter)',
        14244: 'revTap("assigned", getter)',
        14305: 'revTap("pause", getter)',
    },
    "bytecode.go": {
        2627: 'revTap("read", c)',
        5410: 'revTap("header", c)',
        12281: 'revTap("MoveHitReset", crun)',
        15850: 'revTap("modify", crun)',
    },
}

GO = """
func revTap(tag string, c *Char) {
    if auditOpen && auditBody(c) {
        auditEvent("M", tag, auditContextNow.state, auditContextNow.site, c.ss.no,
                   c.mctype, c.mctime, c.moveReversed(), c.moveContact(), c.hitPauseTime,
                   c.ss.time, c.stchtmp, c.ss.sb.playerNo, c.playerNo)
    }
}

func revSource(c, getter *Char) {
    if auditOpen && auditBody(getter) {
        auditEvent("source", c.playerNo, c.helperIndex, c.ss.no, c.hitdef.reversal_attr,
                   getter.playerNo, getter.helperIndex, getter.ss.no, getter.hitdef.attr,
                   getter.moveReversed(), getter.mctime, c.hitdef.pausetime)
    }
}
"""


def build(out, repo, libs, *, extend=None):
    tool = observer.prepare(out)
    path = tool / "root_probe.go"
    code = path.read_text("utf-8")
    # Keep both the executing actor and the destination for remote writes.
    for old, new in [
        ('c.playerNo == 0 && op != "read"', 'op != "read"'),
        ('(c.playerNo == 0 || auditBody(auditContextNow.actor))', 'c != nil'),
        ('c.ghv.guarded}', 'c.ghv.guarded, c.mctype, c.mctime, c.moveReversed()}'),
        ('auditEvent("A", auditSnap(c)', 'revTap("enter", c)\n        auditEvent("A", auditSnap(c)'),
    ]:
        require(code.count(old) == 1, "unexpected root probe")
        code = code.replace(old, new)
    path.write_text(code + GO, encoding="utf-8", newline="\n")
    instrument = tool / "instrument.py"
    src = instrument.read_text("utf-8")
    for name, taps in TAPS.items():
        marker = f"        '{name}': {{\n"
        require(src.count(marker) == 1, "unknown observation layout")
        src = src.replace(marker, marker + "".join(f"            {k}: {v!r},\n" for k, v in taps.items()))
    instrument.write_text(src, encoding="utf-8", newline="\n")
    if extend is not None:
        extend(tool)
    subprocess.run([sys.executable, "-B", instrument, "--repo", repo.resolve(),
                    "--libs", libs.resolve(), "--engine", out / "build/probe"], check=True)
    return tool


def stage(out, tool, paths):
    sys.path[:0] = [str(tool), str(tool.parent / "five_case")]
    import prepare
    prepare.ROOT = ROOT
    import sample
    engine = out / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"], "engine")
    archives = {sample.sha(p): p for p in paths}
    sources = {}
    for label, digest, definition, _, record in prepare.inventory():
        if label in (ACTOR, COUNTER, PEER):
            sources[label] = sample.stage_case(engine, label, archives[digest], digest, definition, record)
    for name in ("blank.def", "round.def"):
        sample.write_bytes(engine / "data" / name, sample.fixed_text(name).encode("ascii"))
    return sample, sources, proof


def run(out, sample, sources, case, side, moves, peer=COUNTER, gap=80, pal=12, stop=55, *, timeout=600):
    folder = out / (case + str(side))
    folder.mkdir()
    engine = out / "build/probe"
    stage_path = f"stages/gap{gap}.def"
    geometry = sample.fixed_text("empty.def.in").format(right=gap - 60).encode("ascii")
    if not (engine / stage_path).exists():
        sample.write_bytes(engine / stage_path, geometry)
    require((engine / stage_path).read_bytes() == geometry, "stage")
    plan = dict(Seed=191702, Round=1, Stop=stop, Aliases=sources[ACTOR]["aliases"], Keys=moves)
    sample.write_bytes(folder / "plan.json", json.dumps(plan).encode("ascii"))
    sample.write_bytes(folder / "probe.ini", sample.fixed_text("probe.ini").encode("ascii"))
    pair = [(sources[ACTOR]["entry"], pal), (sources[peer]["entry"], 1)]
    a, b = pair[::1 if side == 1 else -1]
    cmd = [engine / sample.BINARY, "-p1", a[0], "-p1.color", str(a[1]), "-p2", b[0],
           "-p2.color", str(b[1]), "-fight", "data/round.def", "-config", folder / "probe.ini",
           "-s", stage_path, "-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound"]
    trace = folder / "trace.gz"
    env = dict(os.environ, ROOT_PLAN=str(folder / "plan.json"), ROOT_TRACE=str(trace), ROOT_SIDE=str(side),
               SDL_AUDIODRIVER="dummy", PATH=str(engine / "lib") + os.pathsep + os.environ["PATH"])
    with (folder / "console.log").open("xb") as log:
        subprocess.run(cmd, cwd=engine, env=env, timeout=timeout, stdout=log, stderr=subprocess.STDOUT,
                       creationflags=sample.CREATE_FLAGS, check=True)
    print(case, side, flush=True)
    return trace


def pause_peer(out, sample, sources):
    # A separate, authored pause control. The watched archive remains intact.
    folder = out / "build/probe/chars/control"
    for name in ("peer.def", "peer.cmd", "peer.cns", "contact.air"):
        code = sample.fixed_text(name)
        if name == "peer.cns":
            start = code.index("[State 701, single contact]")
            end = code.index("[State 701, finish]")
            code = code[:start] + """[State 701, intercept]
type = ReversalDef
trigger1 = Time = 0
reversal.attr = S, NA
pausetime = 0,6
hitonce = 1

""" + code[end:]
        if name == "contact.air":
            code = code.replace("8,-64,60,-5", "8,-90,72,-5").replace("-1,0,0,0,2", "-1,0,0,0,10")
        sample.write_bytes(folder / name, code.encode("ascii"))
    sources["control"] = dict(entry="control/peer.def")


def pause_keys(case, side):
    return [dict(Side=side, From=8, To=8, Keys="x"),
            dict(Side=3-side, From=13, To=13, Keys="x"),
            dict(Side=3-side, From=15, To=15, Keys="b" if case == "pause" else "c")]


def plan(case, side):
    import real_duel
    if case in real_duel.CASES:
        return dict(moves=real_duel.buttons(case, side), gap=120, peer=PEER,
                    pal=11 if case == "palette11" else 12, stop=573)
    if case in ("pause", "super"):
        return dict(moves=pause_keys(case, side), peer="control", stop=36)
    if case == "jump":
        return dict(moves=[dict(Side=side, From=8, To=14, Keys="U"),
                           dict(Side=side, From=38, To=38, Keys="a"),
                           dict(Side=3-side, From=43, To=43, Keys="c")], stop=78)
    when = {"stand": 13, "p11": 13, "low": 11, "late": 15}[case]
    return dict(moves=[dict(Side=side, From=8, To=8, Keys="Dx" if case == "low" else "x"),
                       dict(Side=3-side, From=when, To=when, Keys="c")],
                pal=11 if case == "p11" else 12, stop=55)


CASES = ("stand", "late", "low", "jump", "p11", "pause", "super", "chain", "palette11", "recover")


def main():
    from hit_observer import options
    from reversal_trace import publish

    args = options()
    out = args.out.resolve()
    require((ROOT / "build").resolve() in out.parents, "use a fresh local build directory")
    out.mkdir(parents=True)
    tool = build(out, args.repo, args.libs)
    sample, sources, proof = stage(out, tool, args.archives)
    pause_peer(out, sample, sources)
    for case in CASES:
        for side in (1, 2):
            run(out, sample, sources, case, side, **plan(case, side))
    publish(out, sample, proof, args.archives, args.check)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        sys.exit(f"Local D7 verification failed ({type(exc).__name__}). Inspect private build logs.")
