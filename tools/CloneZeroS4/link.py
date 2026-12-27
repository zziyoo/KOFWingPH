"""Closed static link of the selected S0 IR. Never reads a replay or creates a fighter."""
from hashlib import sha256
import json
from typing import NamedTuple

from tools.CloneZeroS2 import e5
from .rules import Activation, Borrow, Return, Sensor, entry_seat, landing_delay, ordered_sites, payload, require

# A controller opcode is meaningful only at its reviewed site and in this exact order.
PREFIX = tuple((n, "changestate") for n in (477, 505, 533, 557, 581, 605, 629, 653))
BODIES = {
    1000: ("ST", 3175, (
        (3184, "velset"), (3190, "velset"), (3195, "attackdist"), (3200, "varset"),
        *((n, "varadd") for n in (3205, 3213, 3221, 3229, 3237)),
        (3245, "varset"), (3251, "varset"), (3257, "nothitby"), (3262, "width"),
        (3267, "playsnd"), (3272, "playsnd"),
        *((n, "hitdef") for n in (3277, 3313, 3349, 3385, 3421, 3457)),
        (3496, "targetstate"), (3505, "targetstate"), (3515, "targetstate"),
        (3525, "helper"), (3536, "ctrlset"), (3542, "changestate"))),
    1005: ("ST", 3550, ((3557, "turn"), (3561, "changeanim2"), (3566, "nothitby"),
                        (3571, "velset"), (3577, "veladd"), (3582, "selfstate"))),
    1006: ("ST", 3590, ((3596, "turn"), (3600, "envcolor"), (3607, "changeanim2"),
                        (3612, "velset"), (3617, "selfstate"))),
    1007: ("ST", 3625, ((3631, "turn"), (3635, "envcolor"), (3642, "changeanim2"),
                        (3647, "velset"), (3652, "selfstate"))),
    9000: ("ST0", 1155, ((1166, "hitby"), (1172, "hitoverride"), (1180, "destroyself"))),
    9001: ("ST0", 1189, ((1200, "nothitby"), (1206, "projectile"), (1244, "destroyself"))),
}
CANCEL_ONLY = (200, 205, 210, 215, 220, 225, 230, 235, 250, 265, 400, 410, 420, 430)
# Hash ordered fields AND their parsed meaning. No captions, sprite art, sound data or traces.
PINS = {
    "global": "9a13af9d930b51fe47345d696e07503c35c374a54883d648656e513bee24efa7",
    "dispatch": "8b23b9b176981d65677d85f6144141329d778129904f448c28977e348f7b34aa",
    "1000": "ffa5067057b1f82f36ee7a8c984f27ef9e6be6790abc6a056b06006c88a0cfd1",
    "1005": "e13b324027ca50a1bfaa1d696eb5cc1b7d6094f3a5f605ad8906eaae564b353c",
    "1006": "dbf8c0f6e68c5115626452f7e839b827ab91ea5341155400b5bb74cd943710e0",
    "1007": "f75a462e4cd79ed12e7bc3a14ece7a8712107d32be18550d4c67732c481ca18a",
    "9000": "0e68b8ce54459cca98a7c87de38b563f4578139262e5aa9635b6e06b63b058d3",
    "9001": "d69a9479bfa67c9e7c6eb41c25a5c84175bcf861dfe801c35f8093e4d99bfaf6",
    "transient": "25fc718826f3924ad66791fd7127ae4b37df658a102a275fbaf24373c462c12f",
    "air": "d4c6f97bc410a7cf285252b13762a922aa286ee600b4648fa888fe5b629fd204"
}


class Link(NamedTuple):
    ticks: int
    start_power: int
    activations: tuple[Activation, ...]
    damage: tuple[tuple[int, int], ...]
    power: tuple
    target_id: int
    targets: tuple[Borrow, ...]
    sensor: Sensor
    projectile: Return
    strike_box: tuple
    return_box: tuple
    origin: tuple


def _row(row):
    return {k: v for k, v in row.items() if k not in ("title", "controllers")}


def _body(z, number, bank, header, sites, *, prefix=False):
    state = z.state(number)
    require((state["file"], state["line"]) == (bank, header), f"state {number} provenance")
    rows = state["controllers"]
    if prefix:
        # Unrelated lower-priority commands and the rest of common 5000 are never linked.
        rows = rows[:len(sites)]
    ordered_sites(bank, rows, sites)
    return _row(state), [_row(row) for row in rows]


def _motion(z, number):
    a = z.action(number)
    return (number, a["loop_start"], [(f["time"], f["flip"]) for f in a["frames"]],
            e5.collision_boxes(a, 1, normalize_edges=True),
            e5.collision_boxes(a, 2, normalize_edges=True))


def _digest(data):
    encoded = json.dumps(data, sort_keys=True, separators=(",", ":"), allow_nan=False)
    return sha256(encoded.encode("ascii")).hexdigest()


def _writers(z):
    # Existing S3 -2 program. Do not whitelist unrelated global logic.
    state = z.state(-2)
    require((state["file"], state["line"]) == ("ST1", 2), "global provenance")
    slots = {"var(5)", "var(6)", "var(9)", "fvar(1)", "fvar(2)"}
    rows = [r for r in state["controllers"] if any(k in slots for k, _ in r["entries"])]
    sites = (74, 80, 141, 151, 158, 165, 172, 190, 247, 274)
    ordered_sites("ST1", rows, tuple((n, "varset") for n in sites))
    return _digest([_row(r) for r in rows])


def _scope(z):
    require(not z.ir["parseIssues"] and not z.ir["airDiagnostics"], "source diagnostics")
    command, = [c for c in z.ir["commands"] if c["line"] == 259]
    require(command["file"] == "CMD", "236A command bank")
    prefix = _body(z, -1, "CMD", 475, PREFIX, prefix=True)
    require([e5.expr(c, "value") for c in prefix[1]]
            == [2100, 2000, 1500, 1400, 1300, 1200, 1100, 1000], "winner priority")
    windows = []
    for n in CANCEL_ONLY:
        s = z.state(n)
        anim = int(dict(s["entries"])["anim"])
        windows.append((s["file"], s["line"], n, anim, e5.durations(z, anim)))
    return {
        "global": _writers(z),
        "dispatch": _digest((_row(command), prefix, windows)),
        **{str(n): _digest(_body(z, n, *spec)) for n, spec in BODIES.items()},
        "transient": _digest(_body(z, 5000, "STCOMMON", 1251, ((1257, "destroyself"),), prefix=True)),
        "air": _digest([_motion(z, n) for n in (*BODIES, 9002)]),
    }


def _channel(expr):
    match expr:
        case ("ceil", ("/", ("*", base, numerator), denominator)):
            return base, int(numerator), int(denominator)
        case _:
            raise ValueError("unsupported damage channel")


def _activate(z, times):
    adds = e5.controllers(z, 1000, "varadd")
    init, scale, minimum = e5.controllers(z, 1000, "varset")
    require(e5.expr(init, "var(6)") == 0, "initial counter")
    match e5.expr(scale, "fvar(2)"):
        case ("floor", ("*", ("+", base, ("var", 5)), ("**", 0.5, ("var", 6)))):
            base = int(base)
        case _:
            raise ValueError("unsupported damage scaling")
    floor = int(e5.expr(minimum, "fvar(2)"))
    rows, amounts, power = [], [], []
    for i, hit in enumerate(e5.controllers(z, 1000, "hitdef")):
        ident = int(e5.expr(hit, "id"))
        _, gate, (op, elem, offset) = e5.ast(hit["condition"])
        require(gate == ("!", ("var", 9)) and op == "elem=", "activation guard")
        tick = sum(times[:int(elem)-1]) + int(offset)
        add = None
        if i < len(adds):
            row = adds[i]
            require(e5.ast(row["condition"]) == ("&&", ("numtarget", ident), "movecontact")
                    and row["semantics"] == dict(persistent="0", ignorehitpause="1"),
                    "one matching contact")
            add = row["line"]
        rows.append(Activation(ident, tick, hit["line"], add))
        # Zero var(5), unit fvar(1), all prior segments made contact.
        _, normal, guard = e5.expr(hit, "damage")
        channels = (_channel(normal), _channel(guard))
        require(all(a == ("*", ("fvar", 2), ("fvar", 1)) for a, _, _ in channels), "damage basis")
        amounts.append(tuple(payload(base, floor, i, n, d) for _, n, d in channels))
        fields = dict(hit["entries"])
        power.append(tuple(tuple(map(int, fields[k].split(","))) for k in ("getpower", "givepower")))
    return tuple(rows), tuple(amounts), tuple(power)


def _targets(z, last):
    targets = []
    for outcome, row in zip(("hit", "stand", "crouch"),
                            e5.controllers(z, 1000, "targetstate"), strict=True):
        state = int(e5.expr(row, "value"))
        require(row["receiverStateTransfer"] == dict(
            receiver="retainedTargets", library="executingStateOwner", entry="deferBody",
            status="literal", id=last, index=-1, state=state), "receiver transfer")
        anim, = e5.controllers(z, state, "changeanim2")
        leave, = e5.controllers(z, state, "selfstate")
        require(e5.expr(anim, "value") == state, "borrowed AIR")
        kind = dict(z.state(state)["entries"])["type"]
        times = e5.durations(z, state)
        if outcome == "hit":
            launch, = e5.controllers(z, state, "velset")
            gravity, = e5.controllers(z, state, "veladd")
            elem = int(e5.ast(launch["condition"])[1])
            duration = landing_delay(sum(times[:elem-1]), dict(launch["entries"])["y"],
                                     dict(gravity["entries"])["y"])
        else:
            duration = sum(times)
        targets.append(Borrow(outcome, row["line"], state, int(e5.expr(leave, "value")),
                              kind, duration))
    return tuple(targets)


def _objects(z, times):
    creator, = e5.controllers(z, 1000, "helper")
    fields = dict(creator["entries"])
    require("id" not in fields and fields["ownpal"] == "1" and fields["keyctrl"] == "0",
            "helper identity")
    birth = sum(times[:int(e5.ast(creator["condition"])[1])-1])
    by, override, expiry = z.state(9000)["controllers"]
    require(dict(by["entries"])["value"].replace(" ", "") == dict(override["entries"])["attr"]
            == "SCA,AP" and e5.expr(override, "stateno") == 9001, "override")
    require(e5.ast(z.state(5000)["controllers"][0]["condition"]) == "ishelper",
            "transient common state")
    edges = e5.chain("||", e5.ast(expiry["condition"]))
    _, parent, (op, stop_element, offset) = edges[1]
    require((parent, op, offset) == ("parent", "elem=", 0), "sensor deadline")
    stop = sum(times[:int(stop_element)-1])
    boxes = tuple(tuple(e5.box(b)) for b, t in zip(e5.collision_boxes(z.action(9000), 2),
                                                   e5.durations(z, 9000), strict=True)
                  for _ in range(t))
    require(len(boxes) == stop - birth, "parent expiry")
    immune, fire, end = z.state(9001)["controllers"]
    require(e5.expr(immune, "time") == 2 and e5.ast(fire["condition"]) == ("=", "time", 0),
            "return issuance")
    op, clock, duration = e5.ast(end["condition"])
    require((op, clock) == ("=", "time"), "return expiry")
    sensor = Sensor(birth, boxes, int(duration))
    fields = dict(fire["entries"])
    kind = int(fields["projid"])
    require(kind == int(fields["projanim"]) and fields["projremove"] == "1", "single return")
    speed, vy = map(int, fields["velocity"].split(","))
    require(vy == 0, "horizontal return")
    _, normal, _ = e5.expr(fire, "damage")
    basis, n, d = _channel(normal)
    match basis:
        case ("*", ("+", base, ("redirect", "parent", ("var", 5))),
              ("redirect", "parent", ("fvar", 1))):
            amount = payload(int(base), 1, 0, n, d)
        case _:
            raise ValueError("unsupported parent snapshot")
    projectile = Return(kind, int(fields["projhitanim"]), speed, amount)
    x, y = map(int, fields["offset"].split(","))
    box, = {tuple(e5.box(b)) for b in e5.collision_boxes(z.action(kind), 1)}
    return sensor, projectile, box, (x, -y)


def inspect(z, winner, *, hidden=False):
    """Bind the exact source sites to a read-only offline plan. Never lift S3 denial."""
    entry_seat(winner, hidden=hidden)
    try:
        for key, digest in _scope(z).items():
            require(PINS[key] == digest, f"unreviewed {key} fields, AST or timing")
        times = e5.durations(z, 1000)
        activations, amounts, power = _activate(z, times)
        targets = _targets(z, activations[-1].ident)
        sensor, projectile, box, origin = _objects(z, times)
        strike = tuple(e5.box(e5.collision_boxes(z.action(1000), 1)[7]))
        head = dict(z.state(1000)["entries"])
        required_id = int(e5.expr(e5.controllers(z, 1000, "targetstate")[0], "id"))
        return Link(sum(times), int(head["poweradd"]), activations, amounts, power, required_id, targets,
                    sensor, projectile, strike, box, origin)
    except (KeyError, IndexError, TypeError, AttributeError, OverflowError) as exc:
        raise ValueError("incomplete or malformed S0 IR") from exc
