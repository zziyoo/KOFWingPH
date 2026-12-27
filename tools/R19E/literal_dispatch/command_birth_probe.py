"""D10 private observer. No source assets or raw captures are published."""
import argparse
import json
from pathlib import Path
import sys

import real_duel
import reversal_observer as probe
import reversal_prefix_probe as d8
from native import ROOT, PIN, require

CASES = ("parent", "late", "pause", "super", *real_duel.CASES, "shift")
GO = """
func birthAction(c *Char, phase string) {
    if !auditOpen { return }
    v1, ok1 := c.cnsvar[1]
    v2, ok2 := c.cnsvar[2]
    auditEvent("action", phase, auditWho(c), c.ss.no, c.ss.time, c.pauseBool,
        c.hitPauseTime, c.id, c.parentId, v1, ok1, v2, ok2, c.pauseMovetime, c.superMovetime)
}
func birthContext(c *Char, key string, value any) {
    a := auditContextNow
    if auditOpen && auditBody(a.actor) && a.state == -2 && a.site == "ST1@166" {
        auditEvent("ctx", key, auditWho(c), value)
    }
}
"""


def extend(tool):
    d8.extend(tool)
    path = tool / "root_probe.go"
    code = path.read_text("utf-8")
    hook = 'auditEvent("B", sys.roundState(), sys.pausetime, sys.supertime, sys.randseed, auditSnap(c))'
    require(code.count(hook) == 1, "unexpected begin")
    intro = 'auditEvent("intro", sys.intro, sys.fightScreen.round.ctrl_time, sys.fightScreen.round.start_waittime)'
    path.write_text(code.replace(hook, hook + "\n    " + intro) + GO, encoding="utf-8", newline="\n")
    taps = {
        "char.go": {
            6654: 'if auditOpen && auditBody(c) && auditContextNow.state == 1100 { auditEvent("soundCall", auditContextNow.site, params.group, params.number, params.channel) }',
            6665: 'if auditOpen && auditBody(c) && auditContextNow.state == 1100 { auditEvent("soundMuted", auditContextNow.site) }',
            7263: 'if auditOpen && auditBody(c) { auditEvent("born", auditContextNow.state, auditContextNow.site, auditWho(c), auditWho(h), h.helperId, st, c.id, h.parentId, h.ss.time) }',
            12435: 'birthAction(c, "enter")',
            12686: 'birthAction(c, "exit")',
        },
        "bytecode.go": {
            2637: 'birthContext(c, "enemies", sys.bcStack.Top().ToI())',
            2643: 'birthContext(c, "partners", sys.bcStack.Top().ToI())',
            2681: 'birthContext(c, "round", sys.bcStack.Top().ToI())',
            3078: 'birthContext(c, "author", nil)',
            3082: 'birthContext(c, "name", nil)',
            2429: 'birthContext(c, "equal", sys.bcStack.Top().ToB())',
        },
    }
    path = tool / "instrument.py"
    src = path.read_text("utf-8")
    marker = "    for key, field, get, store, add, span in ["
    require(src.count(marker) == 1, "unknown observation layout")
    patch = "".join(f"    edits[{name!r}].update({lines!r})\n" for name, lines in taps.items())
    path.write_text(src.replace(marker, patch + marker), encoding="utf-8", newline="\n")


def modules(out):
    tool = out / "tools/R19E/root_schedule"
    sys.path[:0] = [str(tool), str(tool.parent / "five_case")]
    import prepare
    prepare.ROOT = ROOT
    import sample
    return sample, prepare


def stage(out, archives, cache):
    sample, prepare = modules(out)
    engine = out / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"], "engine")
    paths = {sample.sha(p): p for p in archives}
    sources = {}
    # The old stager verifies the ZIP inventory and resolves only DEF dependencies.
    # Reuse byte-identical D8 inputs in place. Never open these links for writing.
    def reuse(path, data):
        original = cache / path.relative_to(engine / "chars")
        require(original.is_file() and not original.is_symlink() and
                original.read_bytes() == data, "stale private input")
        path.parent.mkdir(parents=True, exist_ok=True)
        path.hardlink_to(original)

    write = sample.write_bytes
    try:
        sample.write_bytes = reuse
        for label, digest, definition, _, record in prepare.inventory():
            if label in (probe.ACTOR, probe.COUNTER, probe.PEER):
                sources[label] = sample.stage_case(engine, label, paths[digest], digest, definition, record)
    finally:
        sample.write_bytes = write
    for name in ("blank.def", "round.def"):
        write(engine / "data" / name, sample.fixed_text(name).encode("ascii"))
    probe.pause_peer(out, sample, sources)
    write(out / "sources.json", json.dumps(sources).encode("ascii"))


def run_case(out, case, side):
    sample, _ = modules(out)
    engine = out / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"], "engine")
    sources = json.loads((out / "sources.json").read_bytes())
    hud = engine / "data/round.def"
    expected = sample.fixed_text("round.def")
    if case == "shift":
        variant = expected.replace("start.waittime = 30", "start.waittime = 35")
        require(variant != expected, "unrecognized start wait")
        if not (hud.parent / "round-original.def").exists():
            require(hud.read_text("ascii") == expected, "unexpected HUD")
            hud.rename(hud.parent / "round-original.def")
            sample.write_bytes(hud, variant.encode("ascii"))
        expected = variant
    require(hud.read_text("ascii") == expected, "run shifted control last")
    spec = d8.control(side) if case in ("parent", "shift") else probe.plan(case, side)
    probe.run(out, sample, sources, case, side, **spec)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path)
    parser.add_argument("--libs", type=Path)
    parser.add_argument("--archives", type=Path, nargs=5)
    parser.add_argument("--cache", type=Path, default=ROOT / "build/d8focus/build/probe/chars")
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--case", choices=CASES)
    parser.add_argument("--side", type=int, choices=(1, 2))
    args = parser.parse_args()
    out = args.out.resolve()
    require((ROOT / "build").resolve() in out.parents, "use a fresh private build folder")
    if args.case:
        require(args.side, "physical seat")
        run_case(out, args.case, args.side)
    else:
        require(args.repo and args.libs and args.archives, "missing native build inputs")
        out.mkdir(parents=True)
        probe.build(out, args.repo, args.libs, extend=extend)
        stage(out, args.archives, args.cache.resolve())


if __name__ == "__main__":
    main()
