"""Compile a private, finite, empty-input round-entry program from the authorized ZIP.

No native capture is an input. Out-of-scope guards trap if reached. The image
contains source expressions and AIR data and must stay in a private directory.
"""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import re

if __package__:
    from .source import load_source, require
else:
    from source import load_source, require
from mugen_importer.expressions import parse_expression

ROOTS = (-3, -2, -1, 5900, 190, 191, 0)


def controller(number, row):
    site = f"{row['file']}@{row['line']}"
    fields = dict(row["entries"])
    guard = row["condition"]
    op = row["type"]
    arg = slot = None
    value = None
    # Preserve a *necessary* prefix. Never install an AI or command body.
    # Even if additional conditions would fail, passing this gate aborts S0.
    if number == -1 or (number == -3 and row["line"] != 4):
        gates = [v for k, v in row["entries"] if k == "triggerall"]
        if number == -3:
            require([x.lower().replace(" ", "") for x in gates[:2]] ==
                    ["hitpausetime=0", "var(59)"], site)
            guard = dict(kind="group", value="&&",
                         args=[parse_expression(v).document() for v in gates[:2]])
        else:
            require(gates and "command" in gates[0].lower(), site)
            guard = parse_expression(gates[0]).document()
        op = "reject"
    elif op == "palfx" and number == -2 and row["line"] in (373, 395):
        # GameTime includes the menu clock. Both pure conjunctions are
        # impossible for either parity while the corresponding timer is zero.
        key = 12 if row["line"] == 373 else 13
        terms = [v for k, v in row["entries"] if k == "trigger1"]
        require(terms == ["(GameTime%2) = 0", f"Var({key}) > 0"], site)
        guard = parse_expression(terms[-1]).document()
        op = "reject"
    elif op == "varset":
        writes = [(x["field"], x["ast"]) for x in row["expressions"]
                  if re.fullmatch(r"f?var\(\d+\)", x["field"])]
        if len(writes) == 1:
            target, value = writes[0]
            slot = int(re.search(r"\d+", target)[0])
            op = "float" if target.startswith("f") else "integer"
        else:
            op = "reject"
    elif op == "varrangeset":
        require(set(fields) in ({"type", "trigger1", "fvalue"}, {"type", "trigger1", "value"})
                and fields.get("fvalue", fields.get("value")) == "0", site)
        op = "clearFloat" if "fvalue" in fields else "clearInt"
    elif op in ("changestate", "changeanim"):
        require("ctrl" not in fields, site)
        arg = int(fields["value"])
    elif op == "helper":
        if fields.get("id") in ("8000", "20000"):
            require(fields["id"] == fields["stateno"], site)
            arg = int(fields["id"])
        else:
            op = "reject"
    elif op == "assertspecial":
        arg = int(fields["flag"].lower() == "intro")
    elif op == "velset":
        if any(fields.get(k, "0") != "0" for k in ("x", "y")):
            op = "reject"
    elif op == "defencemulset":
        if fields["value"] != "1.0":
            op = "reject"
    elif op not in ("playsnd", "stopsnd", "null"):
        op = "reject"
    return dict(site=site, guard=guard, op=op, arg=arg, slot=slot, value=value)


def compile_image(z):
    states = {}
    for n in ROOTS:
        source = z.state(n)
        entries = dict(source["entries"])
        require(entries.get("velset", "0,0") == "0,0" and entries.get("type", "S") == "S",
                f"unsupported motion at {n}")
        states[n] = dict(site=f"{source['file']}@{source['line']}",
                         anim=int(entries["anim"]) if "anim" in entries else None,
                         ctrl=int(entries["ctrl"]) if "ctrl" in entries else None,
                         rows=[controller(n, c) for c in source["controllers"]])
    helpers = {n: int(dict(z.state(n)["entries"])["anim"]) for n in (8000, 20000)}
    air = {}
    for n in (0, 190, 191, *helpers.values()):
        action = z.action(n)
        ticks = [f["time"] for f in action["frames"]]
        require(action["loop_start"] is None and
                (ticks == [-1] or (ticks and min(ticks) > 0)), f"AIR {n}")
        air[n] = ticks
    constants = {k.lower(): int(v) for k, v in re.findall(
        r"(?im)^\s*(life|intpersistindex|floatpersistindex)\s*=\s*(\d+)", z.members["CNS"])}
    require(constants == dict(life=1500, intpersistindex=0, floatpersistindex=40), "round data")
    program = dict(version=1, hidden=True, origin=z.receipt, states=states,
                   air=air, helpers=helpers, life=constants["life"])
    return json.dumps(program, sort_keys=True, separators=(",", ":")).encode("ascii")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    image = compile_image(load_source(args.archive))
    with args.output.open("xb") as stream:
        stream.write(image)
    print(sha256(image).hexdigest(), len(image))
