"""Compile the swept HitDef subset without executing it or inventing defaults.

The contract preserves expressions for the live owner variable bank, literal
source fields, and whether optional parameters were authored. It is not a
complete character import and grants no runtime contact or payment authority.
"""
from mugen_importer.combat_profile import split_values
from mugen_importer.ground_body_product import fields, expr, literal, require

TEXT = {
    "attr", "ground.type", "guardflag", "hitflag", "priority", "sparkno",
    "guard.sparkno", "hitsound", "guardsound", "animtype",
}
SCALAR = {
    "damage", "ground.hittime", "ground.slidetime", "guard.slidetime",
    "guard.ctrltime", "air.hittime", "fall", "fall.recover", "fall.recovertime",
    "yaccel", "guard.velocity", "ground.cornerpush.veloff",
    "guard.cornerpush.veloff", "air.cornerpush.veloff", "id",
}
PAIR = {
    "pausetime", "guard.pausetime", "ground.velocity", "air.velocity",
    "sparkxy", "getpower", "givepower",
}
REQUIRED = {
    "attr", "ground.type", "guardflag", "hitflag", "damage", "pausetime",
    "ground.velocity", "ground.hittime", "ground.slidetime", "fall",
    "fall.recover", "yaccel", "guard.velocity",
}


def compile_hitdef(site):
    require(site["type"] == "hitdef", "not a HitDef")
    p, all_, groups = fields(site)
    require(REQUIRED <= p.keys() <= TEXT | SCALAR | PAIR, "unlinked sweep fields")
    require(p["attr"].replace(" ", "").upper() == "C,NA" and
            p["ground.type"].lower() == "trip" and p["guardflag"].upper() == "L" and
            p["hitflag"].upper() == "MAF", "unsupported sweep contact")
    require(literal(p["fall"]) == 1 and literal(p["fall.recover"]) in (0, 1),
            "unsupported sweep fall policy")
    # The native scheduler must supply defaults only after the original
    # parameter presence is known; especially preserve absent get/givepower,
    # air.velocity, guard.pausetime, and recover time.
    compiled = {}
    for k, v in p.items():
        if k in TEXT:
            compiled[k] = v
        elif k in SCALAR:
            compiled[k] = expr(v)
        else:
            parts = split_values(v)
            require(len(parts) == 2, "expected source parameter pair: " + k)
            compiled[k] = [expr(part) for part in parts]
    return dict(line=site["line"], all=all_, groups=groups, fields=compiled)


def select_sweeps(ir, unresolved_targets):
    """Return owner-local unlinked Trip state numbers in command order."""
    require(len(set(unresolved_targets)) == len(unresolved_targets),
            "duplicate unlinked command")
    result = []
    for number in unresolved_targets:
        bodies = [s for s in ir["states"] if s["number"] == number]
        require(len(bodies) == 1, "missing or ambiguous owner-local body")
        hits = [c for c in bodies[0]["controllers"] if c["type"] == "hitdef"]
        trip = [c for c in hits if any(k == "ground.type" and v.lower() == "trip"
                                    for k, v in c["entries"])]
        if not trip:
            continue
        require(len(hits) == len(trip) == 1, "unlinked mixed HitDef sweep")
        compile_hitdef(trip[0])
        result.append(number)
    return result


def generate(archives, engine, products, exchange_path):
    """Build the two-source private product from the Q269 linked owner banks."""
    from hashlib import sha256
    from pathlib import Path
    import json
    import sys
    root = Path(__file__).resolve().parents[2]
    sys.path.insert(0, str(root / "tools/Q269"))
    from exchange import base, product, unresolved_routes, SESSION
    commands = product(products, "commands")
    normals = product(products, "normals")
    contact = product(products, "session", SESSION)["contact"]
    body = exchange_path.read_bytes()
    require(sha256(body).hexdigest() ==
            "8ac83b99605ecbf355b9b68d636af421cc2f48903735fb51888f1b9b7b3b96a4",
            "unexpected preceding exchange")
    extension = json.loads(body)
    result = []
    for key, owner, digest in (
        ("peer", commands["owners"][1], base.PEER),
        ("owned", commands["owners"][0], base.PACKS["CloneZero2000"]),
    ):
        path, = [p for p in archives.glob("*.zip") if sha256(p.read_bytes()).hexdigest() == digest]
        source, air, missing, provenance = base.archive_inputs(
            path, ikemen_root=engine if key == "peer" else None)
        require(not missing and provenance["zipSha256"] == digest, "incomplete original source")
        ir = base.build_ir(source, air)
        targets = unresolved_routes(owner, normals[key], contact[key])
        if key == "peer":
            linked = {x["state"] for x in extension["moves"]}
            targets = [n for n in targets if n not in linked]
        for n in select_sweeps(ir, targets):
            state, = [s for s in ir["states"] if s["number"] == n]
            hit, = [c for c in state["controllers"] if c["type"] == "hitdef"]
            result.append(dict(archive=digest, state=n, hit=compile_hitdef(hit)))
    require(len(result) == 2 and len({x["archive"] for x in result}) == 2,
            "expected one linked sweep contract from each owner")
    return json.dumps(result, sort_keys=True, separators=(",", ":")).encode()


if __name__ == "__main__":
    from argparse import ArgumentParser
    from pathlib import Path
    from hashlib import sha256
    parser = ArgumentParser(description=__doc__)
    for name in ("archives", "engine", "products", "exchange", "out"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[2]
    require(not args.out.resolve().is_relative_to(root), "private source output only")
    wire = generate(args.archives, args.engine, args.products, args.exchange)
    with args.out.open("xb") as f:
        f.write(wire)
    print("sweep source only", len(wire), sha256(wire).hexdigest())
