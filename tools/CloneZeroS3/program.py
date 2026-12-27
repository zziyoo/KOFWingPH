"""Compile the private mirror battle program from the authorized archive. No reference recordings."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from CloneZeroS0.source import load_source, require
from CloneZeroS1.program import params
from mugen_importer.state200 import collision_boxes

# -1 links directly to SourceMotionProgram.Decide. The rest of the AI library
# has the mandatory var(59) guard, checked before it can be omitted.
STATES = (-3, -2, 0, 10, 11, 12, 20, 40, 50, 52, 100, 101, 105, 106, 120, 130, 131,
          140, 150, 151, 152, 153, 180, 181, 182, 190, 195,
          200, 205, 210, 215, 220, 225, 230, 231, 232, 235, 260, 265, 400, 410, 420, 430,
          *range(600, 640, 5), 5000, 5001, 5010, 5011, 5020, 5030, 5035, 5040, 5050,
          5070, 5071, 5100, 5101, 5110, 5120, 5150, 5900, 8000, 12000, 20000)


def physical(z):
    result = []
    for index, command in enumerate(z.ir["commands"]):
        d = dict(command["entries"])
        name, pattern = d["name"].strip('"'), d["command"].replace(" ", "")
        if name.startswith("AI"):
            require(name == f"AI{index}" and index < 51 and d["time"] == "0" and "," in pattern, "AI gate")
            continue
        result.append(dict(name=name, pattern=pattern, time=int(d["time"]), buffer=int(d.get("buffer.time", 1))))
    require(len(result) == 47 and len(z.ir["commands"]) == 98, "command domain")
    return result


def controller(c):
    fields = {k: v for k, v in c["entries"] if k != "type" and not k.startswith("trigger")}
    args = {e["field"]: e["ast"] for e in c["expressions"] if e["ast"] is not None}
    site = f"{c['file']}@{c['line']}"
    op = c["type"]
    require(c["condition"] is not None and fields.get("persistent", "1") in ("0", "1"), site)
    if op == "hitdef":
        require(fields["attr"] in ("S,NA", "A,NA", "C,NA") and fields["hitflag"] == "MAF" and
                fields["priority"].endswith(",Hit") and fields["guardflag"] in "HLM" and
                fields["ground.cornerpush.veloff"] == fields["air.cornerpush.veloff"] == "0" and
                fields.get("guard.cornerpush.veloff", "0") == "0", site)
        require(all(k in args for k in ("damage", "ground.velocity", "ground.slidetime",
                                         "ground.hittime", "guard.ctrltime", "yaccel")), site)
    elif op in ("varset", "varadd"):
        slot, = [key for key in args if re.fullmatch(r"(?:f|sys)?var\(\d+\)", key)]
        bank, number = slot[:-1].split("(")
        fields["bank"], fields["slot"] = bank, number
        args["value"] = args.pop(slot)
    return dict(site=site, op=op, fields=fields, args=args, guard=c["condition"],
                pause=fields.get("ignorehitpause") == "1", once=fields.get("persistent") == "0")


def state(z, number):
    body = z.state(number)
    d = dict(body["entries"])
    rows = body["controllers"]
    if number == -3:
        require(rows[0]["line"] == 4 and len(rows) == 117, "AI switch")
        for c in rows[1:]:
            terms = [v.lower().replace(" ", "") for k, v in c["entries"] if k == "triggerall"]
            require(terms[:2] == ["hitpausetime=0", "var(59)"], "unguarded AI")
        rows = rows[:1]
    require(d.get("poweradd", "0") == "0", number)
    return dict(kind=d.get("type", "S"), move=d.get("movetype", "I"), physics=d.get("physics", "N"),
                ctrl=int(d["ctrl"]) if "ctrl" in d else None, anim=int(d["anim"]) if "anim" in d else None,
                velocity=list(map(float, d["velset"].split(","))) if "velset" in d else None,
                face=d.get("facep2") == "1", rows=[controller(c) for c in rows])


def animation(action):
    frames = action["frames"]
    ticks = [f["time"] for f in frames]
    require(all(t > 0 for t in ticks[:-1]) and (ticks[-1] == -1 or ticks[-1] > 0), action["action"])
    require(all(f["flip"] in ("", "H") for f in frames), "unsupported flip")
    return dict(ticks=ticks, loop=action["loop_start"] or 0, flip=[f["flip"] == "H" for f in frames],
                attack=collision_boxes(action, 1, normalize_edges=True),
                hurt=collision_boxes(action, 2, normalize_edges=True))


def compile_image(z):
    constants = params(z)
    header = z.members["CNS"].lower().partition("[statedef")[0]
    for key in ("ground.front", "ground.back", "air.front", "air.back", "height", "attack.dist",
                "life", "attack", "defence", "power", "liedown.time", "fall.defence_up",
                "intpersistindex", "floatpersistindex", "xscale", "yscale"):
        value, = re.findall(r"(?m)^\s*" + re.escape(key) + r"\s*=\s*([\d.]+)", header)
        constants[key] = float(value)
    require(constants["intpersistindex"] == 0 and constants["floatpersistindex"] == 40 and
            constants["xscale"] == constants["yscale"] == 1, "round carry or geometry")
    air = {a["action"]: animation(a) for a in z.ir["actions"]
           if a["action"] <= 640 or 5000 <= a["action"] <= 5170 or a["action"] in (8500, 9999)}
    states = {n: state(z, n) for n in STATES}
    require(all(s["anim"] is None or s["anim"] in air for s in states.values()), "unbound AIR")
    image = dict(version=3, hidden=True, origin=z.receipt, states=states, air=air,
                 commands=physical(z), constants=constants)
    return json.dumps(image, sort_keys=True, separators=(",", ":")).encode("ascii")


if __name__ == "__main__":
    p = ArgumentParser(description=__doc__)
    p.add_argument("archive", type=Path)
    p.add_argument("output", type=Path)
    args = p.parse_args()
    blob = compile_image(load_source(args.archive))
    if args.output.exists():
        require(args.output.read_bytes() == blob, "different program already exists")
    else:
        with args.output.open("xb") as stream:
            stream.write(blob)
    print(sha256(blob).hexdigest(), len(blob))
