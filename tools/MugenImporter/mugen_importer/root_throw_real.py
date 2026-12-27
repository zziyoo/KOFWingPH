"""Closed conversion of one content-pinned, hidden two-root throw.

This module is reachable only through explicit opt-in. No roster, asset or
whole-character output is generated. The F5 source-site proof stays mandatory.
"""
from decimal import Decimal
from pathlib import Path
import re

from .combat import archive_inputs
from .expressions import parse_expression
from .root_throw import require
from .root_throw_site import compile_site
from .source_ir import build_ir, selected_state
from .state200 import collision_boxes


NATIVE = Path(__file__).resolve().parents[3] / "docs/r19-root-throw-contracts/native"
# Locked Ikemen HitDef default at 320 local coordinates, before HitFallVel.
FALL_Y = -4.5


def _one(items):
    items = list(items)
    require(len(items) == 1, "ambiguous or missing source definition")
    return items[0]


def _parts(node, kind, value, size):
    require(node and (node["kind"], node["value"], len(node["args"])) == (kind, value, size),
            "unsupported source expression")
    return node["args"]


def _symbol(node, name):
    _parts(node, "symbol", name, 0)


def _int(node):
    require(node["kind"] == "number" and re.fullmatch(r"[0-9]+", node["value"]), "integer literal required")
    return int(node["value"])


def _compare(node, symbol, operator="="):
    lhs, rhs = _parts(node, "binary", operator, 2)
    _symbol(lhs, symbol)
    return _int(rhs)


def _interval(node, symbol):
    lhs, low, high = _parts(node, "interval", "=[]", 3)
    _symbol(lhs, symbol)
    return _int(low), _int(high)


def _unique(entries):
    values = dict(entries)
    require(len(values) == len(entries), "repeated source field")
    return values


def _ctrl(state, ordinal, kind):
    row = state["controllers"][ordinal]
    require(row["type"] == kind and row["condition"] is not None, "unproved controller or order")
    values = _unique([(k, v) for k, v in row["entries"] if not k.startswith("trigger")])
    require("redirectid" not in values, "redirected controller")
    return values, row["condition"]


def _value(state, ordinal, kind="changestate", key="value"):
    return int(_ctrl(state, ordinal, kind)[0][key])


def _action(ir, number):
    row = _one(a for a in ir["actions"] if a["action"] == number)
    require(row["loop_start"] is None and all(not f["flip"] for f in row["frames"]), "unsupported AIR loop or flip")
    return row


def _ticks(action):
    ticks = [f["time"] for f in action["frames"]]
    require(ticks and all(t > 0 for t in ticks[:-1]) and (ticks[-1] > 0 or ticks[-1] == -1), "invalid AIR clock")
    return ticks


def _element(node, ticks):
    a, b = _parts(node, "legacy-animelem", "=", 2)
    element, age = _int(a), _int(b)
    require(1 <= element <= len(ticks) and age < ticks[element-1], "unreachable AIR trigger")
    return element, sum(ticks[:element-1]) + age


def _command(ir, state):
    # Resolve the local command symbol without exporting the name, AI route,
    # alternate button or cancels. Only the controlled ground branch is linked.
    row = selected_state(ir, -1)["controllers"][2]
    entries = row["entries"]
    require(row["type"] == "changestate" and int(dict(entries)["value"]) == state, "unresolved command state")
    tests = [v for k, v in entries if k == "triggerall"]
    require(len(tests) == 4 and _compare(parse_expression(tests[1]).document(), "roundstate") == 2,
            "unproved command gate")
    first = _one(v for k, v in entries if k == "trigger1")
    require(re.match(r"(?i)^ctrl\s*\|\|", first), "missing controlled command path")
    label = re.match(r'(?i)^command\s*=\s*("[^"]+")\s*\|\|', tests[0])
    require(label, "unresolved command label")
    commands = [dict(c["entries"]) for c in ir["commands"] if dict(c["entries"]).get("name") == label[1]]
    keys = _one(c for c in commands if c["command"].split(",")[-1].strip().lower() == "a")
    steps = [token.strip().lower() for token in keys["command"].split(",")]
    require(steps == ["~d", "db", "b", "a"], "unsupported directional sequence")
    direction = {"d": 2, "db": 6, "b": 4}
    return dict(Time=int(keys["time"]), Buffer=int(keys["buffer.time"]), ReleaseDown=steps[0].startswith("~"),
                Directions=[direction[s.lstrip("~")] for s in steps[:-1]], Button=16)


def _motion(ir, flight):
    def section(name):
        return _unique(_one(s for s in ir["otherSections"] if s["title"] == name)["entries"])
    data, size, speed, movement = map(section, ("data", "size", "velocity", "movement"))
    require("localcoord" not in ir["sourceInfo"] and int(size["xscale"]) == int(size["yscale"]) == 1,
            "unproved source coordinate scale")
    def walk(key):
        v = Decimal(speed[key])*256
        require(v == int(v), "walk not on source grid")
        return int(v)
    vel, at = _ctrl(flight, 0, "velset")
    require(_compare(at, "time") == 0, "late launch")
    gravity, after = _ctrl(flight, 7, "veladd")
    pause, gate = _ctrl(flight, 6, "pause")
    common, phase = _parts(gate, "group", "&&", 2)
    round_gate, window = _parts(common, "group", "&&", 2)
    lo, hi = _interval(window, "time")
    require(lo == 0 and hi >= lo, "invalid pause window")
    modulo, remainder = _parts(phase, "binary", "=", 2)
    clock, period = _parts(modulo, "binary", "%", 2)
    _symbol(clock, "gametime")
    motion = dict(Life=int(data["life"]), Defense=int(data["defence"]), Attack=int(data["attack"]),
                  LocalCoord=320, XScale=int(size["xscale"]), YScale=int(size["yscale"]),
                  Walk256=walk("walk.fwd"), Back256=walk("walk.back"),
                  Front=int(size["ground.front"]), Back=int(size["ground.back"]),
                  StandFriction=float(movement["stand.friction"]), FallDefenseUp=int(data["fall.defence_up"]),
                  FallY=FALL_Y, GravityAfter=_compare(after, "time", ">"),
                  PauseRound=_compare(round_gate, "roundstate"), PauseModulus=_int(period),
                  PauseRemainder=_int(remainder))
    return motion, dict(FlightSpeed=-float(vel["x"]), Launch=float(vel["y"]), Gravity=float(gravity["y"]),
                        PauseWindow=hi+1, PauseLength=int(pause["time"])), int(data["liedown.time"])


def _entry(ir, state, motion, idle):
    hit, trigger = _ctrl(state, 4, "hitdef")
    exclude, fire = _parts(trigger, "group", "&&", 2)
    low, high = _interval(_parts(exclude, "unary", "!", 1)[0], "p2stateno")
    number = int(dict(state["entries"])["anim"])
    action = _action(ir, number)
    ticks = _ticks(action)
    element, startup = _element(fire, ticks)
    active = ticks[element-1]
    attack_frames = collision_boxes(action, 1)
    attack = _one(attack_frames[element-1])
    require(not any(attack_frames[element:]), "unexpected later attack box")
    standing = collision_boxes(_action(ir, idle), 2)
    require(standing and all(boxes == standing[0] for boxes in standing), "variable standing hurt boxes")
    # Fixed Ikemen RectIntersectAABB accepts zero overlap. Report the inclusive
    # last point on the 1/256 grid, without widening by a whole world unit.
    reach = max(attack[2] + box[2] for box in standing[0] if
                max(attack[1], box[1]) <= min(attack[3], box[3]))
    max_gap = reach * motion["XScale"] * 256
    priority, mode = hit["priority"].split(",")
    require(hit["attr"].upper() == "S,ST" and mode.lower() == "miss" and hit["hitflag"] == "M" and
            not set(hit).intersection(("damage", "guardflag", "p2getp1state", "fall.yvelocity")),
            "unproved hit type or overrides")
    entry = dict(State=state["number"], Attr=1025, HitFlag=hit["hitflag"], Priority=int(priority), Miss=True,
                 Damage=0, Element=element, ExcludedLow=low, ExcludedHigh=high, P2GetP1State=True,
                 P2Facing=int(hit["p2facing"]), Fall=bool(int(hit["fall"])),
                 FallRecover=bool(int(hit["fall.recover"])), GuardDistance=int(hit["guard.dist"]),
                 NumHits=int(hit["numhits"]), Attack=attack, Standing=standing[0])
    route = dict(Hit=int(hit["id"]), Startup=startup, Active=active, Range256=max_gap,
                 Action=int(hit["p1stateno"]), Borrowed=int(hit["p2stateno"]), Recovery=sum(ticks)-startup-active)
    return entry, route, number

def _payment(ir, issuer, ticks, entry, life, *, ordinal=8, reset_trigger="trigger8"):
    fields, guard = _ctrl(issuer, ordinal, "targetlifeadd")
    require(set(fields) == {"type", "value"}, "unexpected payment overrides")
    element, at = _element(guard, ticks)
    value = parse_expression(fields["value"]).document()
    ceil, = _parts(value, "unary", "-", 1)
    amount, = _parts(ceil, "call", "ceil", 1)
    scaled, divisor = _parts(amount, "binary", "/", 2)
    product, factor = _parts(scaled, "binary", "*", 2)
    added, multiplier = _parts(product, "binary", "*", 2)
    base, bonus = _parts(added, "binary", "+", 2)
    i = _int(_parts(bonus, "call", "var", 1)[0])
    j = _int(_parts(multiplier, "call", "fvar", 1)[0])
    global_state = selected_state(ir, -2)
    # The separate projectile debit cannot run on an admitted throw path.
    other = global_state["controllers"][24]
    require(other["type"] == "targetlifeadd" and any(
        k == "trigger1" and re.fullmatch(r"(?i)stateno\s*=\s*2100", v)
        for k, v in other["entries"]), "unproved global debit")
    reset, _ = _ctrl(global_state, 25, "varset")
    reset_on = _one(v for k, v in global_state["controllers"][25]["entries"] if k == reset_trigger)
    require(_compare(parse_expression(reset_on).document(), "stateno") == entry, "missing entry reset")
    scale, normal = _ctrl(global_state, 7, "varset")
    flags = _parts(normal, "binary", "&&", 2)
    require([_int(_parts(_parts(f, "unary", "!", 1)[0], "call", "var", 1)[0]) for f in flags] == [12, 13],
            "unknown scale branch")
    defenses = []
    upper = life
    for ix in range(8, 19):
        row, gate = _ctrl(global_state, ix, "defencemulset")
        if ix == 8:
            require(_int(gate) == 1, "missing base defense")
            floor = _interval(_ctrl(global_state, ix+1, "defencemulset")[1], "life")[1]+1
        else:
            floor, high = _interval(gate, "life")
            require(0 < floor <= high == upper, "defense bands must be contiguous")
        percent = Decimal(row["value"])*100
        require(0 < percent <= 100 and percent == int(percent), "invalid defense factor")
        defenses.append(dict(MinLife=floor, Percent=int(percent)))
        upper = floor-1
    require(upper == 0, "unproved low life")
    return dict(Element=element, Base=_int(base), IntSlot=i, FloatSlot=j, Numerator=_int(factor),
                Divisor=_int(divisor), Bonus=int(reset[f"var({i})"]), Scale=int(scale[f"fvar({j})"]),
                Kill=True, Absolute=False, Defense=defenses), at


def _landing(gate, kind):
    speed, position = _parts(gate, kind, "&&", 2)
    require(_compare(speed, "vel y", ">") == 0, "fall gate requires descent")
    return _compare(position, "pos y", ">=")


def _recovery(ir, floor, motion, down_ticks, idle):
    bounce = selected_state(ir, _value(floor, 14))
    down = selected_state(ir, _value(bounce, 6))
    require(_value(floor, 9) == down["number"] == 5110, "unexpected knockdown")
    # Ikemen's stock get-up edge from 5110 is engine-owned; the body is in stcommon.
    rise = selected_state(ir, 5120)
    ko = selected_state(ir, _value(down, 13))
    require(_value(rise, 8) == idle and _compare(_ctrl(rise, 8, "changestate")[1], "animtime") == 0,
            "missing controllable idle return")
    require(_compare(_ctrl(floor, 14, "changestate")[1], "animtime") == 0 and
            _int(_ctrl(floor, 13, "posfreeze")[1]) == 1, "missing frozen floor window")
    require(_compare(_ctrl(bounce, 3, "hitfallvel")[1], "time") == 0, "missing fall velocity")
    anim = dict(Landing=_value(floor, 4, "changeanim"), Bounce=_value(bounce, 1, "changeanim"),
                Impact=_value(down, 3, "changeanim"), Down=_value(down, 12, "changeanim"),
                Rise=_value(rise, 1, "changeanim"), Knockout=_value(ko, 4, "changeanim"))
    # The mirror has no numbered 5102 landing or 5140 KO alternative.
    require(not any(a["action"] in (5102, 5140) for a in ir["actions"]), "unproved own animation branch")
    def duration(label):
        return sum(_ticks(_action(ir, anim[label])))
    threshold = _landing(_ctrl(bounce, 6, "changestate")[1], "group")
    y = _value(bounce, 4, "posset", "y")
    gravity = Decimal(_ctrl(bounce, 5, "veladd")[0]["y"])
    # The first bounce tick sets y and adds gravity while the last floor freeze
    # still applies. Later ticks integrate the new velocity before the next gate.
    velocity = Decimal(str(motion["FallY"])) + gravity
    speed = velocity
    pos = Decimal(y)
    for count in range(1, 120):
        if speed > 0 and pos >= threshold:
            break
        speed += gravity
        pos += speed
    else:
        raise ValueError("unbounded bounce")
    recovery = dict(FloorTicks=duration("Landing"), Bounce=bounce["number"], BounceTicks=count,
                    BounceY=y, BounceSpeed=float(velocity), BounceGravity=float(gravity), BounceEnd=threshold,
                    Knockdown=down["number"], SlideScale=float(_ctrl(floor, 8, "velmul")[0]["x"]),
                    Friction=float(_ctrl(down, 15, "velmul")[0]["x"]), DownTicks=down_ticks,
                    DeadTicks=duration("Impact"), Rise=rise["number"], RiseTicks=duration("Rise"),
                    Knockout=ko["number"])
    return recovery, anim


def _events(issuer, flight, ticks):
    events = []
    for i, kind in ((4, "PlaySnd"), (5, "PlaySnd"), (6, "PlaySnd"), (7, "PlaySnd"),
                    (9, "EnvColor"), (10, "EnvShake"), (11, "Explod"), (8, "EnvShake")):
        state = flight if i == 8 else issuer
        row, condition = _ctrl(state, i, kind.lower())
        if state is flight:
            require(_landing(condition, "binary") == 0, "unproved landing event")
            at = -1
        elif i == 5:
            at = _compare(condition, "time")
        else:
            _, at = _element(condition, ticks)
        if kind == "PlaySnd":
            require(row["value"].startswith("S"), "foreign sound")
            args = list(map(int, row["value"][1:].split(",")))
            if "volume" in row:
                args.append(int(row["volume"]))
        elif kind == "EnvColor":
            args = [int(row["time"]), *map(int, row["value"].split(",")), int(row["under"])]
        elif kind == "EnvShake":
            args = [int(row[k]) for k in ("time", "ampl", "freq") if k in row]
        else:
            require(row["postype"].upper() == "P1", "unproved presentation origin")
            args = [int(row["anim"]), *map(int, row["pos"].split(",")), int(row["sprpriority"]), int(row["ownpal"])]
        events.append(dict(State=state["number"], Ordinal=i, Kind=kind, At=at, Args=args))
    return events


def _neutral_actions(ir, idle):
    stand = selected_state(ir, idle)
    walk = selected_state(ir, 20)
    crouch = [selected_state(ir, n) for n in (10, 11, 12)]
    require(_value(stand, 1, "changeanim") == idle and
            _value(crouch[0], 3) == crouch[1]["number"] and _value(crouch[2], 0) == idle,
            "unexpected neutral entry or crouch exit")
    return {idle, *(int(dict(s["entries"])["anim"]) for s in crouch),
            _value(walk, 3, "changeanim"), _value(walk, 4, "changeanim")}


def _program(ir, meta, site):
    def member(name):
        return meta["memberSha256"][meta["dependencies"][name]]
    source = dict(ArchiveSha256=meta["zipSha256"], DefinitionSha256=meta["definitionSha256"],
                  CnsSha256=member("st"), CommonSha256=member("stcommon"), GlobalSha256=member("st1"),
                  CommandSha256=member("cmd"), AnimationSha256=member("anim"), SiteSha256=site["siteSha256"])
    # No precedence guess for st and st0. Each executable body must be unique
    # in the unsuppressed inventory and belong to the selected DEF member.
    for role, numbers in (("st", (1500, 1501, 1502, 1406)), ("cmd", (-1,)), ("st1", (-2,)),
                          ("stcommon", (0, 10, 11, 12, 20, 5100, 5101, 5110, 5120, 5150))):
        for number in numbers:
            require(selected_state(ir, number)["file"] == meta["dependencies"][role], "state library mismatch")
    start = selected_state(ir, 1500)
    idle = _value(start, 6)
    issuer = selected_state(ir, site["controller"]["state"])
    require(_compare(_ctrl(start, 6, "changestate")[1], "animtime") == 0 and idle == 0,
            "entry recovery must return to standing")
    send, condition = _ctrl(issuer, 12, "targetstate")
    edge = issuer["controllers"][12]["receiverStateTransfer"]
    require(edge["status"] == "literal" and edge["id"] == edge["index"] == -1 and
            edge["library"] == "executingStateOwner", "target state ownership")
    flight = selected_state(ir, int(send["value"]))
    motion, launch, down_ticks = _motion(ir, flight)
    entry, route, entry_anim = _entry(ir, start, motion, idle)
    require(route["Action"] == issuer["number"] and _value(issuer, 14) == idle and
            _compare(_ctrl(issuer, 14, "changestate")[1], "animtime") == 0, "issuer return")
    hold = selected_state(ir, route["Borrowed"])
    guard = _ctrl(hold, 4, "changestate")[1]
    require(_compare(guard, "p2stateno", "!=") == issuer["number"] and
            _value(hold, 4) == flight["number"], "unproved active interruption guard")
    issuer_anim = int(dict(issuer["entries"])["anim"])
    ticks = _ticks(_action(ir, issuer_anim))
    payment, debit = _payment(ir, issuer, ticks, entry["State"], motion["Life"])
    element, transfer = _element(condition, ticks)
    require(debit < transfer < sum(ticks), "unproved ordered timing")
    width, always = _ctrl(issuer, 2, "width")
    front, back = map(int, width["edge"].split(","))
    require(_int(always) == 1 and back == 0, "unproved edge width")
    bind = site["controller"]
    require(bind["ordinal"] > 2 and bind["triggerTime"] == 0 and bind["time"] == 1,
            "unproved width-to-bind ordering")
    own, landing = _ctrl(flight, 9, "selfstate")
    require(_landing(landing, "binary") == 0, "unproved self-state gate")
    floor = selected_state(ir, int(own["value"]))
    recovery, own_animations = _recovery(ir, floor, motion, down_ticks, idle)
    route.update(Transfer=flight["number"], Own=floor["number"], Width=front, Offset=bind["x"],
                 PaymentTick=debit, TransferTick=transfer, EndTick=sum(ticks), **launch,
                 Idle=idle, RecoveryBody=recovery)
    require(_compare(_ctrl(hold, 2, "changeanim2")[1], "time") == 0, "late borrowed animation")
    sequence = dict(BindAt=bind["triggerTime"], BindDuration=bind["time"], BindY=bind["y"],
                    BindId=bind["id"], BindIndex=bind["index"], TargetElement=element, Entry=entry_anim,
                    Issuer=issuer_anim, Borrowed=_value(hold, 2, "changeanim2"),
                    BorrowedNext=_value(hold, 3, "changeanim2"),
                    BorrowedAt=_compare(_ctrl(hold, 3, "changeanim2")[1], "time"),
                    Flight=_value(flight, 2, "changeanim"), **own_animations)
    events = _events(issuer, flight, ticks)
    actions = {*_neutral_actions(ir, idle), entry_anim, issuer_anim, sequence["Borrowed"],
               sequence["BorrowedNext"], sequence["Flight"], *own_animations.values(),
               *(e["Args"][0] for e in events if e["Kind"] == "Explod")}
    animations = [dict(Number=n, Ticks=_ticks(_action(ir, n))) for n in sorted(actions)]
    return dict(Format=1, Hidden=True, Source=source, Route=route, Entry=entry, Motion=motion,
                Command=_command(ir, start["number"]), Payment=payment, Sequence=sequence,
                Animations=animations, Events=events)


def compile_real(archive: Path, *, hidden=False, root_throw_1500=False):
    require(hidden is True and root_throw_1500 is True, "explicit hidden root-throw opt-in required")
    site = compile_site(archive, NATIVE)
    sources, air, missing, meta = archive_inputs(archive)
    require(not missing and meta["zipSha256"] == site["archiveSha256"] and
            meta["definitionSha256"] == site["definitionSha256"], "changed archive or unresolved dependencies")
    return _program(build_ir(sources, air), meta, site)
