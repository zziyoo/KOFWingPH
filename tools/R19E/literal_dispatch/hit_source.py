"""Private, read-only collision input for the D6 contact tests.

Supply the authorized ZIP directory and consume stdout only through a private
pipe. Coordinates are unscaled local AIR units, positive Y down. Never persist
the response. No frame from the native evidence drives the returned program.
"""
import argparse
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import batch_blocker_matrix as d
from batch_blocker_matrix import require
from mugen_importer.expressions import parse_expression
from mugen_importer.state200 import collision_boxes

DOC = d.ROOT / "docs/r19-global-literal-real-source"
START = 462  # First action tick of the real match, relative ticks in the pipe.
NORMAL = {"persistent": "1", "ignorehitpause": "0"}


def unique(ir, table, key, value):
    row, = [r for r in ir[table] if r[key] == value]
    return row


def state(ir, n):
    return unique(ir, "states", "number", n)


def source(directory, case, receipt):
    pin = receipt["source"]["inputs"][case]
    path, = [p for p in directory.iterdir() if p.suffix.lower() == ".zip" and p.is_file()
             and d.batch.digest(p) == pin["archiveSha256"]]
    d.verify_zip(path, case, pin)
    sources, air, missing, provenance = d.batch.archive_inputs(path)
    require(not missing and provenance["zipSha256"] == pin["archiveSha256"] and
            provenance["definitionSha256"] == pin["definitionSha256"], "unverified archive")
    ir = d.build_ir(sources, air)
    size = dict(unique(ir, "otherSections", "title", "size")["entries"])
    require(not ir["airDiagnostics"] and all(float(size[k]) == 1 for k in ("xscale", "yscale")),
            "unexpected AIR or scale")
    return ir


def boxes(action, group):
    require(all(not f["flip"] for f in action["frames"]), "unexpected transform")
    return collision_boxes(action, group, normalize_edges=True)


def tree(expr):
    """Preserve ordered groups and operator arity in the importer's inert AST."""
    if expr["kind"] == "number":
        return float(expr["value"])
    if expr["kind"] == "symbol":
        return expr["value"]
    return (expr["value"], *(tree(a) for a in expr["args"]))


def parsed(ctrl, key):
    field, = [e for e in ctrl["expressions"] if e["field"] == key]
    return tree(field["ast"])


def verify_scaling(rows):
    require(rows[3]["type"] == "varset" and tree(rows[3]["condition"]) == ("=", "time", 0)
            and parsed(rows[3], "var(6)") == 0, "counter entry")
    for i, row in enumerate(rows[4:33]):
        require(row["type"] == "varadd" and parsed(row, "var(6)") == 1 and
                row["semantics"] == {"persistent": "0", "ignorehitpause": "1"} and
                tree(row["condition"]) == ("&&", ("numtarget", 2000+i), "movecontact"),
                "contact counter")
    scale = ("floor", ("*", ("+", 22, ("var", 5)), ("**", .5, ("var", 6))))
    for row, op, value in zip(rows[37:39], (">=", "<"), (scale, 1)):
        require(row["type"] == "varset" and tree(row["condition"]) == (op, scale, 1)
                and parsed(row, "fvar(2)") == value, "damage scaling")


def attacks(ir):
    root = state(ir, 2000)
    rows = root["controllers"]
    data = dict(unique(ir, "otherSections", "title", "data")["entries"])
    require(int(data["attack"]) == 100 and not ir["parseIssues"] and
            dict(root["entries"])["movetype"].upper() == "A", "attack context")
    verify_scaling(rows)
    action = unique(ir, "actions", "action", 2000)
    hit = boxes(action, 1)
    times = [f["time"] for f in action["frames"]]
    require(action["loop_start"] is None and all(t > 0 for t in times[:36]), "attack clock")
    elements = [i+1 for i, group in enumerate(hit[:36]) if group]
    require(len(elements) == 23 and elements[-1] == 36, "attack elements")
    strikes = []
    for i, elem in enumerate(elements):
        row = rows[53+i]
        fields = {k: "".join(v.lower().split()) for k, v in row["entries"]}
        require(row["type"] == "hitdef" and row["semantics"] == NORMAL and
                tree(row["condition"]) == ("&&", ("!", ("var", 9)), ("=", elem, 0))
                and row["condition"]["args"][1]["kind"] == "legacy-animelem"
                and parsed(row, "id") == 2000+i, "ordered hit window")
        require((fields["attr"], fields["animtype"], fields["air.animtype"],
                 fields["ground.type"], fields["hitflag"]) == ("s,ha", "hard", "back", "high", "maf")
                and fields["pausetime"] == "0,1" and parsed(row, "ground.hittime") == 19
                and parsed(row, "air.hittime") == 600 and fields["ground.velocity"] == "0,0"
                and fields["air.velocity"] == "-6,-6" and parsed(row, "yaccel") == .55
                and parsed(row, "air.fall") == 1 and parsed(row, "fall.recover") == 0
                and "p2stateno" not in fields, "unsupported contact")
        raw, guard = fields["damage"].split(",")
        for value, factor in ((raw, 1000), (guard, 500)):
            require(tree(parse_expression(value).document()) ==
                    ("ceil", ("/", ("*", ("fvar", 2), factor), 145)), "damage formula")
        box, = hit[elem-1]
        strikes.append({"tick": sum(times[:elem-1]), "box": box})
    return strikes


def victim(ir):
    data = dict(unique(ir, "otherSections", "title", "data")["entries"])
    require(int(data["life"]) == 1000 and int(data["defence"]) == 200, "defence")
    route = state(ir, -2)["controllers"][189:192]
    require([c["line"] for c in route] == [2379, 2388, 2398] and
            [c["type"] for c in route] == ["varadd", "varset", "changestate"]
            and parsed(route[0], "var(8)") == ("gethitvar", "damage") and
            parsed(route[1], "var(8)") == 0 and parsed(route[2], "value") == 5050 and
            [c["semantics"]["ignorehitpause"] for c in route] == ["0", "0", "1"], "route")
    require([c["type"] for c in state(ir, 5050)["controllers"]] ==
            ["nothitby", "changeanim", "changeanim", "veladd", "selfstate", "selfstate", "selfstate"]
            and parsed(state(ir, 5050)["controllers"][4], "value") == 5200 and
            "anim" not in dict(state(ir, 5200)["entries"]), "recovery")
    verify_minus_one(ir)
    result = {}
    for n, times in ((0, None), (5002, [1, 4]), (5007, [4, 4, -1]), (5050, [-1])):
        action = unique(ir, "actions", "action", n)
        if times is not None:
            require([f["time"] for f in action["frames"]] == times and action["loop_start"] is None,
                    "hurt clock")
        result[str(n)] = boxes(action, 2)
        require(all(result[str(n)]), "missing hurt box")
    return result


def excluded(expr, *, zero51):
    """A one-sided proof for local -1 guards. Unknown subtrees prove nothing."""
    if expr.kind == "symbol":
        return expr.value == "ctrl"  # Ctrl = 0 at the -1 entry under examination
    if expr.kind == "call":
        return (zero51 and expr.value == "var" and len(expr.args) == 1 and
                expr.args[0].kind == "number" and expr.args[0].value == "51")
    if expr.kind == "binary" and expr.value in ("&&", "||"):
        # One false conjunct suffices. A disjunction needs both arms false.
        test = any if expr.value == "&&" else all
        return test(excluded(a, zero51=zero51) for a in expr.args)
    if expr.kind not in ("binary", "interval"):
        return False
    left, *bounds = expr.args
    if (left.kind != "symbol" or left.value != "stateno" or
            any(a.kind != "number" or not a.value.isdecimal() for a in bounds)):
        return False
    states = (5000, 5001, 5050, 5200)
    if expr.kind == "binary" and expr.value == "=":
        return int(bounds[0].value) not in states
    if expr.kind == "interval" and expr.value in ("=[]", "=[)"):
        # Over-approximate a half-open interval by including its upper bound.
        low, high = (int(a.value) for a in bounds)
        return low <= high and all(n < low or n > high for n in states)
    return False


def verify_minus_one(ir):
    """For these four states, prove the 57 choices dead given Ctrl=0 AND v51=0.

    The latter fact must be witnessed separately at the native -1 entry.
    This checks static sufficiency only and never supplies a variable value.
    """
    rows = state(ir, -1)["controllers"]
    require(len(rows) == 57, "unexpected -1 size")
    conditional = []
    count = 0
    for ordinal, row in enumerate(rows, 1):
        require(row["type"] == "changestate" and row["condition"] is not None and
                len(row["stateDependencies"]) == 1 and all(":=" not in v for _, v in row["entries"]),
                "unsupported -1 controller")
        groups = {}
        for key, value in row["entries"]:
            # Ignore triggerall entirely. A false numbered group suffices
            # regardless of the shared guards or any command match.
            if key.startswith("trigger") and key != "triggerall":
                groups.setdefault(int(key[7:]), []).append(parse_expression(value))
        require(groups and sorted(groups) == list(range(1, len(groups)+1)), "invalid -1 groups")
        for index, terms in groups.items():
            count += 1
            if any(excluded(term, zero51=False) for term in terms):
                continue
            require(any(excluded(term, zero51=True) for term in terms), "live -1 group")
            conditional.append((ordinal, index))
    require(count == 269 and conditional == [(12, 11), (13, 11), (17, 11), (18, 11)],
            "unexpected v51 dependence")


def extract(directory):
    receipt = json.loads((DOC / "receipt.json").read_bytes())
    strikes = attacks(source(directory, "CloneZero2000", receipt))
    hurt = victim(source(directory, "Rugal2002", receipt))
    return {"strikes": strikes, "hurt": hurt}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", required=True, type=Path)
    args = parser.parse_args()
    try:
        require(not sys.stdout.isatty(), "private pipe required")
        result = extract(args.archives)
    except Exception:
        parser.exit(1, "Private hit inputs not verified.\n")
    print(json.dumps(result, separators=(",", ":")))
