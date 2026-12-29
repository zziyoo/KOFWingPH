"""Read-only extensions to the two-seat root probe for real hit and AIR evidence."""
import subprocess
import sys
from native import AUDIT, ROOT, require, source

# Never write into c or sys. Snapshot scalar values, not mutable animation pointers.
DETAIL = """
func auditDetail(c *Char) []any {
    var times []int32
    if a := c.anim; a != nil {
        times = []int32{a.curtime, a.curelem, a.curelemtime, a.totaltime, a.drawidx}
    }
    other := sys.chars[1-watched][0]
    return []any{auditSnap(c), c.cnsvar[8], c.lifeMax, c.ghv.damage, c.ghv.hitcount,
        c.ss.sb.playerNo, c.gi().palno, c.vel[1], c.animPN, c.spritePN, times,
        other.ss.no, other.ss.moveType.TriggerValue(), other.controller, c.cnsvar[59],
        c.cnsvar[53], c.ghv.hittime, other.getPower(), c.ghv.guarded}
}
"""


def prepare(out):
    tool = source(out)
    helper = tool.parent / "five_case/prepare.py"
    helper.parent.mkdir()
    helper.write_bytes(subprocess.check_output(
        ["git", "show", AUDIT + ":tools/R19E/five_case/prepare.py"], cwd=ROOT))
    path = tool / "root_probe.go"
    code = path.read_text("utf-8")
    for old, new in [
        ('auditEvent("I", state, c.ss.sb.playerNo)', 'auditEvent("I", state, c.ss.sb.playerNo, auditDetail(c))'),
        ('sb.playerNo, sb.block.ignorehitpause)', 'sb.playerNo, sb.block.ignorehitpause, auditDetail(c))'),
        ('c.hitPauseTime, c.moveContact(), c.animTime())',
         'c.hitPauseTime, c.moveContact(), c.animTime(), auditDetail(c))'),
        ('auditEvent("G", auditContextNow.state, site, verdict)',
         '''if site == "ST1@2379" || site == "ST1@2388" || site == "ST1@2398" || auditContextNow.state == 5050 {
            auditEvent("G", auditContextNow.state, site, verdict, auditDetail(c))
        } else {
            auditEvent("G", auditContextNow.state, site, verdict)
        }'''),
        ('"p1": auditSnap(c)', '"detail": auditDetail(c), "p1": auditSnap(c)'),
    ]:
        require(code.count(old) == 1, "unexpected observer layout")
        code = code.replace(old, new)
    path.write_text(code + DETAIL, encoding="utf-8", newline="\n")
    return tool


def build(out, repo, libs):
    tool = prepare(out)
    subprocess.run([sys.executable, "-B", tool / "instrument.py", "--repo", repo.resolve(),
                    "--libs", libs.resolve(), "--engine", out / "build/probe"], check=True)
    return tool
