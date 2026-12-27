"""Lower only the witnessed, post-launch single-root transaction. No package writer."""
import argparse
import hashlib
import json
import re
import subprocess
import sys

from native import AUDIT, CASES, HERE, PIN, ROOT, fixture, require

sys.path.insert(0, str(HERE.parent))
import batch_blocker_matrix as d
import global_literal_audit as d2

NORMAL = CASES[:5]
WITNESSES = {
    "2dc1f4e17bc7e35e5018bfd7d56579858dcc78386d09d087ec9224e4b17645af",
    "27d0249f28c45812c5227f25ffc45f1e740c909450fd539acc2476a91464a212",
    "8914e323f4f6b5de7fbb5d17da25c9487f22afcac5e770217ec757311fdadd17",
    "807ffcfd039daeae2f33e946ab7b7be802b0aec4d19da3adc9d2d1d8beaee21f",
    "e9d070004ee75b459b2e58a0a47e4556f658f3c17133817ec87bd2051ed1df38",
}


def air():
    return subprocess.check_output(
        ["git", "show", AUDIT + ":tools/R19E/root_schedule/fixture/contact.air"],
        cwd=ROOT).decode("ascii").replace("\r\n", "\n")


def baseline(st, cmd):
    sources = {"root.cns": st, "root.cmd": cmd}
    actions = air()
    ir = d.build_ir(sources, actions)
    _, _, report = d.batch.compile_character(
        sources, actions, d.read("tests/fixtures/generic-import/policy.json"), "Dispatch", "dispatch",
        source_domain=d.read("tests/fixtures/whole-import/domain.json"))
    return ir, d2.register(ir, report), report["phaseCoverage"]


def compile_probe(st, cmd, *, engine, version, team, opt_in=False):
    require(opt_in is True and engine == PIN and version == "1.0" and team == "single", "unproved host")
    ir, sites, coverage = baseline(st, cmd)
    require(not ir["parseIssues"] and not ir["airDiagnostics"], "source diagnostics")
    states = {s["number"]: s for s in ir["states"]}
    require(len(states) == len(ir["states"]) and {-2, -1, 410} <= states.keys(), "ambiguous root")
    require(len(sites) == 2 and all(s["effectiveDefinitions"] == 1 and s["rawDefinitions"] == 1
            and s["ignoreHitPause"] == "0" for s in sites), "unknown, ambiguous or paused target")

    # Closed-world bound on the entire source, including the definitions, -3,
    # CMD suffix, HitDef, AIR reference and all unvisited controllers.
    digest = hashlib.sha256((st + "\0" + cmd).encode("ascii")).hexdigest()
    require(digest in WITNESSES, "outside native witness")
    require(not coverage["finalLinked"]["root"], "review E20 link policy")
    # The launch command is unreachable on the active source and every
    # destination. Its Ctrl/StateNo=0 guard precedes the command read.
    launch = states[-1]["controllers"][-1]
    require(dict(launch["entries"])["trigger1"].startswith("StateNo = 0 && Ctrl && "), "launch")
    origin = launch["stateDependencies"][0]
    positive = {s["target"] for s in sites} | set(ir["stateDependencies"]["-1"]) - {origin}
    require(0 not in positive and origin not in positive, "unproved -1 suffix")
    blocks = {-2: states[-2]["controllers"], -1: states[-1]["controllers"][:-1]}
    for target in sorted(positive):
        state = states[target]
        require(state["entries"] == [("type", "S"), ("movetype", "I"), ("physics", "N"), ("anim", "0")],
                "unproved header")
        blocks[target] = state["controllers"]
    # At Time>=1 the previous HitDef (Time=0 only) cannot run again.
    attack, outgoing = states[origin]["controllers"]
    require(dict(attack["entries"])["trigger1"] == "Time = 0", "outgoing")
    blocks[origin] = [outgoing]
    return dict(Origin=origin, Blocks={k: [instruction(c) for c in rows] for k, rows in blocks.items()})


def number(expr):
    require(expr["kind"] == "number" and re.fullmatch("[0-9]{1,7}", expr["value"]), "integer literal")
    return int(expr["value"])


def operand(expr):
    if expr["kind"] == "symbol" and expr["value"] in ("stateno", "time", "ctrl", "alive"):
        return expr["value"]
    require(expr["kind"] == "call" and expr["value"] == "var" and len(expr["args"]) == 1, "operand")
    return "v" + str(number(expr["args"][0]))


def predicates(expr):
    op, args = expr["value"], expr["args"]
    if expr["kind"] in ("group", "binary") and op == "&&":
        for child in args:
            yield from predicates(child)
    elif expr["kind"] == "binary" and op == "=":
        yield dict(Key=operand(args[0]), Low=number(args[1]), High=number(args[1]))
    elif expr["kind"] == "interval" and op == "=[]":
        yield dict(Key=operand(args[0]), Low=number(args[1]), High=number(args[2]))
    elif expr["kind"] == "number":
        yield dict(Key="true", Low=number(expr), High=number(expr))
    else:
        yield dict(Key=operand(expr), Low=1, High=1)


def instruction(row):
    guards = list(predicates(row["condition"]))
    fields = dict(row["entries"])
    if row["type"] == "changestate":
        require(fields.get("ctrl") == "1" and fields.get("ignorehitpause", "0") == "0" and
                re.fullmatch("[0-9]{1,7}", fields["value"]), "nonliteral or paused selection")
        return dict(When=guards, Target=int(fields["value"]))
    require(row["type"] in ("varset", "varadd"), "unsupported effect")
    write, = [e for e in row["expressions"] if e["field"].startswith("var(")]
    src, offset = None, 0
    expr = write["ast"]
    if expr["kind"] == "number":
        offset = number(expr)
    elif expr["kind"] == "binary" and expr["value"] == "+":
        src, offset = operand(expr["args"][0]), number(expr["args"][1])
    else:
        src = operand(expr)
    return dict(When=guards, Slot="v" + write["field"][4:-1], Source=src,
                Offset=offset, Add=row["type"] == "varadd")


def emit(case, opt_in):
    st, cmd = fixture(case)
    if opt_in:
        return compile_probe(st, cmd, engine=PIN, version="1.0", team="single", opt_in=True)
    _, sites, coverage = baseline(st, cmd)
    return dict(Linked=coverage["finalLinked"]["root"], Registered=[s["target"] for s in sites],
                Blocks={-2: [s for s in sites if s["dispatch"] != "blocked"]})


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--experimental-literal-dispatch", action="store_true")
    opts = p.parse_args()
    print(json.dumps({k: emit(k, opts.experimental_literal_dispatch) for k in NORMAL}))
