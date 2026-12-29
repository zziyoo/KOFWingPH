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


def verify_receiver(ir):
    """Check only the observed gates. No fallback for the earlier dynamic route."""
    rows = state(ir, -2)["controllers"]
    prefix = rows[7]
    require(prefix["type"] == "selfstate" and isinstance(parsed(prefix, "value"), tuple)
            and not prefix["stateDependencies"] and len(rows) == 249, "revisit dynamic prefix")
    pal = ("=", "palno", 12)
    hurt = ("=", "movetype", ("H",))
    lying = ("=", "statetype", ("L",))
    damage = ("gethitvar", "damage")
    prefix_guard = ("&&", ("&&", pal, "movereversed"), ("!", "ishelper"))
    require(tree(prefix["condition"]) == prefix_guard, "reversal domain")
    add, clear, select = rows[189:192]
    live_hit = ("&&", (">", "life", 0), ("&&", hurt, ("!=[]", "stateno", 120, 159)))
    attacking = ("=", "p2movetype", ("A",))
    release = ("||", ("!=", "movetype", ("H",)), ("=[]", "stateno", 120, 159))
    require(tree(add["condition"]) == ("&&", ("&&", ("&&", live_hit, attacking), pal), damage)
            and tree(clear["condition"]) ==
            ("&&", pal, ("||", ("||", ("||", release, ("=", "life", 0)), "ctrl"), lying)),
            "damage accumulator")
    threshold = lambda n: (">=", ("var", 8), ("ceil", ("/", "lifemax", n)))
    domain = ("&&", ("&&", pal, ("!=", "stateno", 5050)), ("&&", hurt, ("!=", "statetype", ("L",))))
    combo = ("&&", threshold(5), (">", ("gethitvar", "hitcount"), 20))
    require(tree(select["condition"]) == ("&&", domain, ("||", threshold(3), combo)) and
            select["stateDependencies"] == [5050] and "ctrl" not in dict(select["entries"]),
            "nonliteral or unverified escape")

    ground = state(ir, 5000)["controllers"]
    slide = state(ir, 5001)["controllers"]
    body = state(ir, 5050)["controllers"]
    escape = state(ir, 5200)["controllers"]
    for n in (5000, 5001, 5020, 5050, 5200):
        header = dict(state(ir, n)["entries"])
        require("anim" not in header and header["movetype"].upper() == "H", "hit header")
    require(parsed(ground[0], "value") == ("+", ("ifelse", ("=", ("gethitvar", "groundtype"), 1),
                                                  5000, 5010), ("gethitvar", "animtype"))
            and tree(ground[3]["condition"]) == (">", "time", 0) and parsed(ground[3], "value") == "anim"
            and parsed(ground[5], "value") == 5001 and tree(slide[1]["condition"]) == ("=", "animtime", 0),
            "ground clock")
    require(parsed(body[1], "value") == 5050 and parsed(body[3], "y") ==
            parsed(escape[1], "y") == ("gethitvar", "yaccel")
            and not any(a["action"] == 5060 for a in ir["actions"]), "unexpected AIR branch")
    command, = [dict(c["entries"]) for c in ir["commands"]
                if dict(c["entries"]).get("name", "").strip('"').lower() == "recovery"]
    require(command["command"] == "x+a" and command["time"] == "1", "unsupported chord")
    idle = unique(ir, "actions", "action", 0)
    require([f["time"] for f in idle["frames"]] == [10, 12, 55, 12, 10, 49] and
            idle["loop_start"] == 0, "neutral loop")


def victim(ir):
    verify_receiver(ir)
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


def verify_spacing(inputs, trace_root):
    """Cross-check source rectangles without feeding measured positions into Core."""
    import csv
    import gzip
    import hashlib
    from decimal import Decimal

    docs = DOC.parent / "r19-global-literal-hit-context"
    receipt = json.loads((docs / "native.json").read_bytes())

    def load(name, key):
        text = (docs / name).read_text("ascii")
        require(hashlib.sha256(text.encode("ascii")).hexdigest() == receipt["tables"][name], "projection")
        return {(r["case"], int(r[key])): r for r in csv.DictReader(text.splitlines())}

    hits = load("native.csv", "contact")
    clocks = load("native.clocks.csv", "t")
    count = 0
    for case in ("chain", "palette11", "recover"):
        for side in (1, 2):
            with gzip.open(trace_root / (case + str(side)) / "trace.gz", "rb") as stream:
                next(stream)
                n = 0
                for line in stream:
                    before = json.loads(line)
                    after = json.loads(next(stream), parse_float=Decimal)
                    t = before["t"]
                    if not 494 <= t <= 554 or (case, t) not in hits:
                        continue
                    row, strike = hits[case, t], inputs["strikes"][n]
                    event, = [e for e in after["events"] if e[0] == "contact"]
                    a, b = after["p2"], event[2][0]
                    require(before["begin"] == after["end"] and event[1][7] == int(row["id"]) and
                            strike["tick"] == t-462 and int(row["hit"]) == n+1, "impact timeline")
                    # Use receiver coordinates at impact and opposing root at tick end.
                    # Prove the entire interval, not just these two anchor readings.
                    gap = (b[13] - a[13]) * a[15]
                    drop = int(clocks[case, t]["endY100"])
                    require(a[15] == -b[15] and 26 <= gap <= 60 and abs(b[14]*100-drop) < 1,
                            "outside checked spacings")
                    action, element = int(row["contactAnim"]), int(row["contactElem"])
                    require(b[8:10] == [action, element] and element == int(row["contactDrawIndex"])+1,
                            "collision element")
                    left, top, right, bottom = strike["box"]
                    valid = []
                    for x1, y1, x2, y2 in inputs["hurt"][str(action)][element-1]:
                        # Target faces the opposite direction. Strict interior
                        # intersection avoids relying on edge-contact rounding.
                        if (y1-bottom)*100 < -drop-1 and (y2-top)*100 > -drop+1:
                            valid.append((left+x1, right+x2))
                    require(any(low < 26 and high > 60 for low, high in valid)
                            and all(high < 440 for _, high in valid), "spacing-dependent contact")
                    n += 1
                require(n == 23, "missing impact")
                count += n
    print(f"Checked {count} source intersections over gaps 26..60 and separation at 440.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archives", required=True, type=Path)
    parser.add_argument("--check-spacing", type=Path, help="check the local D6 traces without emitting boxes")
    args = parser.parse_args()
    try:
        require(args.check_spacing is not None or not sys.stdout.isatty(), "private pipe required")
        result = extract(args.archives)
        if args.check_spacing is not None:
            verify_spacing(result, args.check_spacing)
            sys.exit(0)
    except Exception:
        parser.exit(1, "Private hit inputs not verified.\n")
    print(json.dumps(result, separators=(",", ":")))
