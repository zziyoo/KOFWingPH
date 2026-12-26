"""Check source dependencies separately from the native observations. No runtime publisher."""
from collections import Counter
import re
import sys
from native import HERE, require

sys.path.insert(0, str(HERE.parent))
import global_literal_audit as ledger
from mugen_importer.sff import read_sff

d = ledger.d
ACTOR = "Rugal2002"
PEER = "CloneZero2000"
TARGETS = (5000, 5020, 5050, 5100, 5200, 5210)


def unique(ir, number):
    state, = (s for s in ir["states"] if s["number"] == number)
    return state


def rugal(sources, air, ir, pins):
    states = {n: unique(ir, n) for n in (-3, -2, -1, *TARGETS)}
    global_rows = states[-2]["controllers"]
    before, jump, tail = global_rows[:191], global_rows[191], global_rows[192:]
    require([c["type"] for c in before[-2:]] == ["varadd", "varset"] and
            [c["line"] for c in global_rows[189:192]] == [2379, 2388, 2398] and
            ledger.literal(jump) == 5050 and "ctrl" not in dict(jump["entries"]) and
            jump["semantics"] == {"persistent": "1", "ignorehitpause": "1"}, "edge")
    cmds = states[-1]["controllers"]
    require(len(cmds) == 57 and all(c["type"] == "changestate" and ledger.literal(c) is not None
                                  for c in cmds), "command transitions")
    body = states[5050]
    require(body["line"] == 1825 and dict(body["entries"]) ==
            {"type": "A", "movetype": "H", "physics": "N"}, "5050 header")
    require([c["type"] for c in body["controllers"]] ==
            ["nothitby", "changeanim", "changeanim", "veladd", "selfstate", "selfstate", "selfstate"]
            and [ledger.literal(c) for c in body["controllers"][-3:]] == [5200, 5210, 5100],
            "5050 body")
    unparsed = sorted((s["number"], c["line"]) for s in ir["states"] for c in s["controllers"]
                      if any(i["file"] == c["file"] and i["line"] == c["line"] for i in ir["parseIssues"]))
    require(unparsed == [(2850, 11823), (2850, 11828), (2851, 11986), (2851, 11991)] and
            len(ir["parseIssues"]) == 4, "unexpected parse issues")
    # Check actual AIR durations and sprite keys. A present but empty AIR is not a usable action.
    sprites = read_sff(sources.sprite_source[1])
    keys = Counter((s.group, s.image) for s in sprites)
    actions = {}
    for i in (5002, 5050, 5060, 5100, 5200, 5210):
        matches = [a["frames"] for a in ir["actions"] if a["action"] == i]
        require(len(matches) == int(i != 5060), "action cardinality")
        frames = matches[0] if matches else []
        require(all(keys[f["group"], f["image"]] == 1 for f in frames), "sprite key")
        actions[str(i)] = dict(definitions=len(matches), durations=[f["time"] for f in frames],
                               framesWithUniqueSpriteKey=len(frames))
    require(actions["5002"]["durations"] == [1, 4] and actions["5050"]["durations"] == [-1] and
            not actions["5210"]["durations"], "AIR timeline")
    ordered = {
        "unmapped ordered source condition: hitshakeover": "ordered-hitshakeover",
        "unmapped ordered source condition: gethitvar": "ordered-gethitvar",
        "unsupported ChangeState attributes for ordered route": "ordered-change-attributes",
    }
    outcomes = {}
    for mode in d.MODES:
        fighter, binding, report = d.batch.compile_character(
            sources, air, d.policy_for(ACTOR), ACTOR, ACTOR.lower(), source_domain=d.domain_for(mode))
        d.batch.apply_archive_gaps(fighter, binding, report, [])
        require(all(pins[mode][ACTOR][k] == v for k, v in d.batch.measure(report).items()), "matrix")
        require(not report["installedInFighter"] and not fighter["moves"], "installation")
        row, = ledger.register(ir, report)
        require(row["order"] == 192 and row["resolution"] == "defined-unclosed" and
                row["rawDefinitions"] == row["effectiveDefinitions"] == 1, "root")
        gaps = {}
        for n in TARGETS:
            g = next(g for g in report["gaps"] if g.get("state") == n)
            phases = [int(n in report["phaseCoverage"][phase]["root"]) for phase in d.PHASES]
            require(phases == [1, 0, 0, 0], "dependency changed")
            gaps[str(n)] = dict(phases=phases, first=ordered.get(g["reason"]) or d.diagnostic(g), line=g["line"])
        outcomes[mode] = gaps
    return dict(caseId=ACTOR, sourceVersion=ir["sourceInfo"].get("mugenversion"),
                phaseOrder=list(d.PHASES), modes=outcomes, air=actions, parseIssues=unparsed,
                prefix=dict(controllers=len(before), dynamicSelfState=[
                    i for i, c in enumerate(before, 1) if c["type"] == "selfstate" and ledger.literal(c) is None],
                    helpers=sum(c["type"] == "helper" for c in before),
                    random=sum(c["type"] == "varrandom" for c in before)),
                tail=len(tail), minusOne=len(cmds), targetBody=[c["type"] for c in body["controllers"]])


def review(paths):
    pins = d.references()
    archives = {d.batch.digest(p): p for p in paths}
    require(len(archives) == 5, "five archives required")
    identities, air823, terry = [], 0, []
    for label, pin in pins["standard"].items():
        path = archives[pin["archiveSha256"]]
        d.verify_zip(path, label, pin)
        sources, air, missing, origin = d.batch.archive_inputs(path)
        require(origin["definitionSha256"] == pin["definitionSha256"], "definition")
        ir = d.build_ir(sources, air)
        identities.append(tuple(sources.root_identity[k].strip('"').casefold() for k in ("name", "authorName")))
        air823 += sum(a["action"] == 823 for a in ir["actions"])
        if label == "Terry98":
            for i in (180, 183):
                row = unique(ir, -2)["controllers"][i-1]
                names = re.findall(r'"([^"]+)"', next(v for k, v in row["entries"] if k == "triggerall"))
                require(len(names) == 2, "identity operands")
                terry.append(tuple(s.casefold() for s in names))
        elif label == ACTOR:
            require(not missing, "missing input")
            out = rugal(sources, air, ir, pins)
    require(not air823 and len(terry) == 2 and not set(terry).intersection(identities), "review Terry")
    inputs = {name: {k: pins["standard"][name][k] for k in ("archiveSha256", "definitionSha256")}
              for name in (ACTOR, PEER)}
    return dict(inputs=inputs, actor=out, terryPeerMatches=[identities.count(x) for x in terry], air823=air823)
