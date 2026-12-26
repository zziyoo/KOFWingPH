"""D8 extra read-only taps for six hit windows and one parent/target control per seat."""
import sys

import real_duel
import reversal_observer as probe
from hit_observer import options
from native import ROOT, require


def extend(tool):
    # Line numbers in the unmodified pinned source. Record the existing return
    # values only. In particular never invoke Random() or any trigger here.
    taps = {
        "common.go": {36: 'if auditOpen { prefixTap("rng", nil, 0, sys.randseed) }'},
        "char.go": {
            6039: 'prefixTap("effect", c, id, total)',
            6191: 'prefixTap("helper", c, id, count)',
            6240: 'prefixTap("target", c, id, n)',
        },
    }
    instrument = tool / "instrument.py"
    src = instrument.read_text("utf-8")
    marker = "    for key, field, get, store, add, span in ["
    require(src.count(marker) == 1, "unknown observation layout")
    patch = "".join(f"    edits.setdefault({name!r}, {{}}).update({lines!r})\n" for name, lines in taps.items())
    instrument.write_text(src.replace(marker, patch + marker), encoding="utf-8", newline="\n")

    path = tool / "root_probe.go"
    code = path.read_text("utf-8")
    for hook, extra in [
        ('func auditGate(c *Char, site string, verdict string) {', """
    if auditOpen && site != "" && c.playerNo == watched {
        if c.helperIndex > 0 && auditContextNow.state == 12000 {
            auditEvent("child", auditWho(c), site, verdict)
        }
        if auditBody(c) && auditContextNow.state == -2 && site == "ST1@2187" {
            auditEvent("relation", c.cnsvar[45], append([]int32(nil), c.targets...),
                       append([]int32(nil), sys.chars[1-watched][0].targets...), c.id)
        }
    }"""),
        ('func auditCommand(c *Char, name string, accepted bool) {', """
    if auditOpen && auditBody(c) && auditContextNow.state == 12000 && accepted {
        auditEvent("childCommand", auditWho(auditContextNow.actor), auditContextNow.site)
    }"""),
        ("auditOpen = false", 'auditEvent("endSeed", sys.randseed)\n    auditOpen = false'),
    ]:
        require(code.count(hook) == 1, "unexpected root probe")
        code = code.replace(hook, extra if hook == "auditOpen = false" else hook + extra)
    path.write_text(code + """
func prefixTap(kind string, c *Char, id int32, value int32) {
    a := auditContextNow
    if auditOpen && (kind == "rng" || auditBody(a.actor)) {
        auditEvent("dep", a.state, a.site, auditWho(a.actor), kind, auditWho(c), id, value)
    }
}
""", encoding="utf-8", newline="\n")


def control(side):
    # Keep the late counter. During normal hitstop enter D, DF, F, x via
    # physical keys to exercise the real command helper, without setting v12.
    spec = probe.plan("late", side)
    forward = "R" if side == 1 else "L"
    for tick, keys in enumerate(("D", "D"+forward, forward, "x"), 15):
        spec["moves"].append(dict(Side=side, From=tick, To=tick, Keys=keys))
    return spec


def main(args):
    from reversal_prefix import publish

    out = args.out.resolve()
    require((ROOT / "build").resolve() in out.parents, "use a fresh private build directory")
    out.mkdir(parents=True)
    tool = probe.build(out, args.repo, args.libs, extend=extend)
    sample, sources, proof = probe.stage(out, tool, args.archives)
    for case in ("parent", *real_duel.CASES):
        for side in (1, 2):
            spec = control(side) if case == "parent" else probe.plan(case, side)
            probe.run(out, sample, sources, case, side, **spec)
    publish(out, sample, proof, args.archives, args.check)


if __name__ == "__main__":
    try:
        main(options())
    except Exception as exc:
        sys.exit(f"D8 dependency check failed ({type(exc).__name__}). Inspect private logs.")
