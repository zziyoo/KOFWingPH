"""Read-only D12 meter, damage, shake and projectile retirement observations."""
import argparse
import json
from pathlib import Path

import command_shot_probe as d11
from native import ROOT, PIN, require

CASES = ("parent", "late", "miss", "guard", "near", "control", "pause", "super", "nearGuard")

# All positions are BEFORE original lines in 5dac5ca.
TAPS = {
    2836: 'if shotObserved(p) { auditEvent("retire", p.ownerId, p.hitanim, a.totaltime) }',
    2867: 'if shotObserved(p) { auditEvent("spent", p.ownerId, p.status, p.remvelocity) }',
    2892: 'if shotObserved(p) { auditEvent("free", p.ownerId, p.status, p.time) }',
    9058: 'if auditOpen { auditEvent("meter", auditWho(c), auditContextNow.state, auditContextNow.site, c.getPower(), add) }',
    12012: 'if auditOpen && hitResult > 0 { impactRead(c,"queued"); impactRead(getter,"queued") }',
    12551: 'impactRead(c, "damage")',
    12588: 'impactRead(c, "shake")',
    12658: 'impactRead(c, "give")',
    12662: 'impactRead(c, "get")',
    12665: 'impactRead(c, "committed")',
}

GO = """
func impactRead(c *Char, phase string) {
    if auditOpen && c.helperIndex == 0 {
        auditEvent("settle", auditWho(c), phase, c.id, c.life, c.getPower(), c.ghv.damage,
                   c.ghv.power, c.mhv.power, c.ghv.hitshaketime, c.hitPauseTime, c.ghv.guarded,
                   c.pcid, c.pctime, c.pctype, c.ss.no, c.ss.time, c.stchtmp)
    }
}
"""


def extend(tool):
    d11.extend(tool)
    path = tool / "root_probe.go"
    path.write_text(path.read_text("utf-8") + GO, encoding="utf-8", newline="\n")
    path = tool / "instrument.py"
    code = path.read_text("utf-8")
    marker = "    for key, field, get, store, add, span in ["
    require(code.count(marker) == 1, "unexpected instrument")
    patch = f"    edits['char.go'].update({TAPS!r})\n"
    path.write_text(code.replace(marker, patch + marker), encoding="utf-8", newline="\n")


def plan(case, side):
    base = {"miss": "parent", "nearGuard": "near"}.get(case, case)
    spec = d11.plan(base, side)
    if case == "nearGuard":
        spec["moves"].append(dict(Side=3-side, From=33, To=72, Keys="R" if side == 1 else "L"))
    if case == "miss":
        spec["moves"].append(dict(Side=3-side, From=40, To=47, Keys="U"))
    spec["stop"] = {"parent": 115, "late": 72}.get(case, 180)
    return spec


def run(out, case, side, tail=0):
    sample, _ = d11.birth.modules(out)
    engine = out / "build/probe"
    proof = json.loads((engine / "fingerprint.json").read_bytes())
    require(proof["pin"] == PIN and sample.sha(engine / sample.BINARY) == proof["binary"], "engine")
    sources = json.loads((out / "sources.json").read_bytes())
    require((engine / "data/round.def").read_text("ascii") == sample.fixed_text("round.def"), "HUD")
    spec = plan(case, side)
    require(0 <= tail <= 1200, "invalid extension")
    if tail:
        # Never replace the short observation. Only the time limit changes.
        spec["stop"] += tail
        case = f"{case}-tail{tail}-"
    d11.birth.probe.run(out, sample, sources, case, side, **spec, timeout=1800)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path)
    parser.add_argument("--libs", type=Path)
    parser.add_argument("--archives", type=Path, nargs=5)
    parser.add_argument("--cache", type=Path, default=ROOT / "build/d8focus/build/probe/chars")
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--case", choices=CASES)
    parser.add_argument("--side", type=int, choices=(1, 2))
    parser.add_argument("--tail", type=int, default=0, help="Additional ticks to observe draw-dependent release")
    args = parser.parse_args()
    out = args.out.resolve()
    require((ROOT / "build").resolve() in out.parents, "fresh private build folder required")
    if args.case:
        require(args.side, "physical seat")
        run(out, args.case, args.side, args.tail)
    else:
        require(args.repo and args.libs and args.archives, "missing native build inputs")
        out.mkdir(parents=True)
        d11.birth.probe.build(out, args.repo, args.libs, extend=extend)
        d11.birth.stage(out, args.archives, args.cache.resolve())
