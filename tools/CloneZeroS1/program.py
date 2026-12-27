"""Build the hidden movement image from the pinned ZIP only. Keep this image private."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from CloneZeroS0.source import load_source, require
from CloneZeroS1.helpers import compile_helpers

STATES = (-3, -2, -1, 0, 10, 11, 12, 20, 40, 50, 52, 100, 101, 105, 106, 195)
ACTIONS = (0, 10, 11, 12, 20, 21, 40, 41, 44, 47, 100, 101, 105, 195)


def params(z):
    text = z.members["CNS"].lower().partition("[statedef")[0]
    values = {}
    for name in ("walk.fwd", "walk.back", "run.fwd", "run.back", "jump.neu", "jump.fwd",
                 "jump.back", "runjump.fwd", "runjump.back", "stand.friction", "crouch.friction", "yaccel"):
        raw, = re.findall(r"(?m)^\s*" + re.escape(name) + r"\s*=\s*([-\d., ]+)", text)
        numbers = [float(s) for s in raw.split(",")]
        if name in ("stand.friction", "crouch.friction", "yaccel"):
            values[name], = numbers
        else:
            for axis, num in zip("xy", numbers):
                values["velocity." + name + "." + axis] = num
    values["velocity.jump.y"] = values["velocity.jump.neu.y"]
    return values


def command_domain(z):
    names = {}
    for c in z.ir["commands"]:
        fields = dict(c["entries"])
        name = fields["name"].strip('"')
        pattern = fields["command"].replace(" ", "")
        if name.startswith("AI"):
            require(fields["time"] == "0" and "," in pattern, name)
            continue  # Multiple successive steps cannot finish at time zero.
        if re.search("[abcxyz]", pattern):
            continue  # At least one excluded button is needed.
        require(name not in names and fields.get("buffer.time", "1") == "1", name)
        names[name] = [pattern, int(fields["time"])]
    require(names == {k: [v, t] for k, v, t in (
        ("FF", "F,F", 10), ("BB", "B,B", 10), ("longjump", "D,$U", 18),
        ("up", "U", 1), ("down", "D", 1), ("fwd", "F", 1), ("back", "B", 1),
        ("holdup", "/$U", 1), ("holddown", "/$D", 1), ("holdfwd", "/$F", 1),
        ("holdback", "/$B", 1), ("start", "s", 1))}, names)
    return names


def row(c):
    fields = dict(c["entries"])
    args = {x["field"]: x["ast"] for x in c["expressions"]}
    op = c["type"]
    if op == "width":
        require((c["file"], c["line"], fields["edge"]) == ("ST1", 672, "5,0"), "width")
    slot = None
    value = args.get("value") if op in ("changestate", "changeanim", "ctrlset", "defencemulset") else None
    if op in ("varset", "varadd"):
        key, = [k for k in args if re.fullmatch(r"(?:f|sys)?var\(\d+\)", k)]
        bank, index = key[:-1].split("(")
        slot = int(index)
        value = args[key]
        op = bank + ("+" if op == "varadd" else "")
    return dict(site=f"{c['file']}@{c['line']}", op=op, guard=c["condition"], slot=slot, value=value,
                ctrl=int(fields["ctrl"]) if "ctrl" in fields else None,
                x=args.get("x") if op in ("velset", "velmul", "veladd") else None,
                y=args.get("y") if op in ("velset", "veladd", "posset") else None,
                kind=fields.get("statetype"), physics=fields.get("physics"),
                flag=fields.get("flag", "").lower())


def compile_image(z):
    states = {}
    for n in STATES:
        s = z.state(n)
        fields = dict(s["entries"])
        require(fields.get("velset", "0,0") == "0,0" and fields.get("movetype", "I") == "I", n)
        states[n] = dict(kind=fields.get("type"), physics=fields.get("physics"),
                         ctrl=int(fields["ctrl"]) if "ctrl" in fields else None,
                         anim=int(fields["anim"]) if "anim" in fields else None,
                         reset="velset" in fields, rows=[row(c) for c in s["controllers"]])
    require([len(states[n]["rows"]) for n in (-3, -2, -1)] == [117, 88, 42], "negative order")
    air = {}
    for n in ACTIONS:
        a = z.action(n)
        ticks = [f["time"] for f in a["frames"]]
        require(all(t > 0 for t in ticks[:-1]) and (ticks[-1] > 0 or ticks[-1] == -1), n)
        air[n] = dict(ticks=ticks, loop=a["loop_start"] or 0)
    image = dict(version=1, hidden=True, origin=z.receipt, commands=command_domain(z),
                 states=states, air=air, constants=params(z), helpers=compile_helpers(z))
    return json.dumps(image, sort_keys=True, separators=(",", ":")).encode("ascii")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("out", type=Path)
    args = parser.parse_args()
    data = compile_image(load_source(args.archive))
    with args.out.open("xb") as file:
        file.write(data)
    print(sha256(data).hexdigest(), len(data))
