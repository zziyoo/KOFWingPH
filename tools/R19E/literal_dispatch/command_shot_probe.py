"""Build a private D11 observation binary. Only insert read-only taps in the pinned engine."""
import argparse
import json
from pathlib import Path

import command_birth_probe as birth
from native import ROOT, PIN, require

CASES = ("parent", "late", "near", "guard", "control", "pause", "super")

# Before the corresponding lines in 5dac5ca. Copy the results and transformed
# boxes already used in the collision check, never issue a second hit query.
TAPS = {
    7475: 'if auditOpen && auditBody(c) { auditEvent("effectBorn", auditContextNow.state, auditContextNow.site, c.id, i, e.playerno, e.ownerId, e.id, e.animNo, e.time, e.pos, e.facing, e.bindtime, e.removetime, e.scale, e.sprpriority, e.ownpal) }',
    7967: 'shotBorn(c, p, pt, offx, offy, offz)',
    2796: 'if shotObserved(p) { shotPhase(p, "initial"); defer shotPhase(p, "updated") }',
    3174: 'if shotObserved(p) { shotPhase(p, "preTick"); defer shotPhase(p, "postTick") }',
    10815: 'if shotObserved(p) { auditEvent("boxes", auditWho(c), c.id, fromHitdef, pbox, cbox, p.pos, p.localscl, p.facing, shotBoxes(boxes1), c.pos, c.localscl, c.facing, c.offsetX(), c.offsetY(), shotBoxes(boxes2), overlap) }',
    14369: 'if shotObserved(p) { auditEvent("candidate", i, j, p.id, p.ownerId, auditWho(c), auditWho(getter), getter.id) }',
    14491: 'if shotObserved(p) { auditEvent("eligible", auditWho(getter), getter.id, p.time, p.pos, p.pauseBool, p.status) }',
    14495: 'if shotObserved(p) { auditEvent("overlap", auditWho(getter), getter.id) }',
    14507: 'if shotObserved(p) { auditEvent("impact", auditWho(c), c.id, c.pcid, c.pctime, c.pctype, hitResult, p.hitpause, p.contactflag, auditWho(getter), getter.id, getter.ghv.damage, getter.ghv.guarded, getter.ghv.hitshaketime, getter.life, c.hitPauseTime) }',
}

GO = """
func shotObserved(p *Projectile) bool {
    return auditOpen && p.playerno == watched && p.id == 1100
}

func shotPhase(p *Projectile, tag string) {
    var clock []int32
    if p.anim != nil { clock = []int32{p.anim.curtime, p.anim.curelem, p.anim.curelemtime} }
    auditEvent("projectile", tag, p.playerno, p.ownerId, p.id, p.time, p.pos, p.facing, p.animNo,
               clock, p.hits, p.status, p.hitpause, p.pauseBool, p.contactflag, p.velocity)
}

func shotBoxes(boxes []ClsnFinal) []any {
    result := make([]any, 0, len(boxes))
    for _, b := range boxes { result = append(result, []any{b.rect, b.angle, b.pivot}) }
    return result
}

func shotBorn(c *Char, p *Projectile, pt PosType, x, y, z float32) {
    if auditOpen && c.playerNo == watched {
        h := &p.hitdef
        auditEvent("shotBorn", auditContextNow.state, auditContextNow.site, auditWho(c), c.id, c.pos,
                   c.facing, pt, x, y, z, p.playerno, p.ownerId, p.id, p.time, p.pos, p.facing,
                   p.velocity, p.animNo, p.hitanim, p.hits, p.status, p.anim != nil, h.hitdamage,
                   h.guarddamage, h.hitgetpower, h.guardgetpower, h.hitgivepower, h.guardgivepower,
                   h.pausetime, h.guard_pausetime, p.parentAttackMul, p.scale, p.clsnScale)
    }
}
"""


def extend(tool):
    birth.extend(tool)
    path = tool / "root_probe.go"
    code = path.read_text("utf-8")
    marker = 'func auditGate(c *Char, site string, verdict string) {'
    require(code.count(marker) == 1, "unexpected gate")
    code = code.replace(marker, marker + """
    if auditOpen && site != "" && c.playerNo == watched && c.helperIndex > 0 && c.helperId == 21250 {
        auditEvent("ai", auditWho(c), auditContextNow.state, site, verdict)
    }""")
    marker = 'auditEvent("endSeed", sys.randseed)'
    require(code.count(marker) == 1, "unexpected ending")
    code = code.replace(marker, """
    for _, p := range sys.projs[watched] {
        if shotObserved(p) { shotPhase(p, "end") }
    }
    for i, e := range sys.explods[watched] {
        if e.id != IErr { auditEvent("effectEnd", i, e.ownerId, e.id, e.animNo, e.time, e.pos, e.bindtime, e.removetime) }
    }
    """ + marker)
    path.write_text(code + GO, encoding="utf-8", newline="\n")
    path = tool / "instrument.py"
    code = path.read_text("utf-8")
    marker = "    for key, field, get, store, add, span in ["
    require(code.count(marker) == 1, "unexpected instrument")
    patch = f"    edits['char.go'].update({TAPS!r})\n"
    path.write_text(code.replace(marker, patch + marker), encoding="utf-8", newline="\n")


def plan(case, side):
    spec = birth.probe.plan("late", side) if case == "late" else birth.d8.control(side)
    spec["stop"] = 72
    if case in ("pause", "super", "control"):
        spec["peer"] = "control"
        spec["moves"] = [m for m in spec["moves"] if m["Side"] == side]
        if case != "control":
            spec["moves"].append(dict(Side=3-side, From=51, To=51, Keys="b" if case == "pause" else "c"))
    if case == "near":
        spec["gap"] = 50
    if case == "guard":
        spec["moves"].append(dict(Side=3-side, From=38, To=72, Keys="R" if side == 1 else "L"))
    return spec


def run(out, case, side):
    sample, _ = birth.modules(out)
    engine = out / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"], "engine")
    sources = json.loads((out / "sources.json").read_bytes())
    require((engine / "data/round.def").read_text("ascii") == sample.fixed_text("round.def"), "HUD")
    birth.probe.run(out, sample, sources, case, side, **plan(case, side), timeout=1800)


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
        run(out, args.case, args.side)
    else:
        require(args.repo and args.libs and args.archives, "missing native build inputs")
        out.mkdir(parents=True)
        birth.probe.build(out, args.repo, args.libs, extend=extend)
        birth.stage(out, args.archives, args.cache.resolve())


if __name__ == "__main__":
    main()
