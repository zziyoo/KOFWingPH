"""Content-locked root 800. A fallback edge is a refusal, never an implicit strike."""
import json
import re
from decimal import Decimal

from .combat import archive_inputs
from .root_throw import require
from .root_throw_bind_schedule import lower_binds, observe, recovery_tail
from .root_throw_real import (_one, _action, _ctrl, _ticks, _element, _value, _compare, _int,
                              _payment, _recovery, _unique, FALL_Y)
from .root_throw_site import ARCHIVE, DEFINITION
from .source_ir import build_ir, selected_state
from .state200 import collision_boxes


def _compact(row):
    return [(k, re.sub(r"\s+", "", v).lower()) for k, v in row["entries"] if k.startswith("trigger")]


def _command(ir, number):
    row = _one(r for r in selected_state(ir, -1)["controllers"]
               if r["type"] == "changestate" and dict(r["entries"]).get("value") == str(number))
    gates = _compact(row)
    distance = re.fullmatch(r"p2bodydistx<=(\d+)", gates[3][1])
    require(distance and gates == [
        ("triggerall", '(command="holdfwd"||command="holdback")&&(command="y"||command="b")'),
        ("triggerall", "roundstate=2"), ("triggerall", "statetype!=a"),
        ("triggerall", distance[0]), ("triggerall", "stateno!=100"),
        ("triggerall", "!var(59)"), ("trigger1", "ctrl")], "unsupported normal input")
    for label, code in (("holdfwd", "/$F"), ("holdback", "/$B"), ("y", "y"), ("b", "b")):
        entry = _one(dict(c["entries"]) for c in ir["commands"] if dict(c["entries"])["name"] == f'"{label}"')
        require(entry["command"] == code and entry["time"] == "1", "unexpected button command")
    return int(distance[1])


def _entry(ir, state, idle):
    for i, button in enumerate(("y", "b")):
        row, _ = _ctrl(state, i, "varset")
        require(row["var(2)"] == str(i) and _compact(state["controllers"][i]) ==
                [("trigger1", f'command="{button}"')], "unsupported miss selector")
    fallback, _ = _ctrl(state, 3, "changestate")
    choice = re.fullmatch(r"ifelse\(var\(2\)=1,(\d+),(\d+)\)", fallback["value"].replace(" ", "").lower())
    require(choice and _value(state, 4) == int(choice[1]), "unresolved fallback")
    distance = _command(ir, state["number"])
    hit, _ = _ctrl(state, 2, "hitdef")
    require(_compact(state["controllers"][2]) == [
        ("triggerall", f"(abs(p2bodydistx)<={distance})"), ("trigger1", "time=0"),
        ("trigger1", "p2movetype!=h")], "unproved normal hit gate")
    require(set(hit) == {"type", "attr", "hitflag", "priority", "sparkno", "sprpriority", "p2facing",
                         "p1stateno", "p2stateno", "guard.dist", "fall", "fall.recover", "numhits"}
            and hit["attr"].replace(" ", "").upper() == "S,NT" and hit["hitflag"] == "M-"
            and hit["priority"].lower() == "1,miss", "unsupported normal HitDef")
    attack = _action(ir, int(dict(state["entries"])["anim"]))
    standing = collision_boxes(_action(ir, idle), 2)
    require(_ticks(attack) == [1] and standing[0] and all(x == standing[0] for x in standing),
            "unproved contact clock or stance")
    # The observer reports default HitDef ID zero separately from attr 129.
    return dict(Entry=state["number"], Attr=129, Id=0, Flag=hit["hitflag"], Priority=int(hit["priority"][0]),
                Distance=distance, Facing=int(hit["p2facing"]), GuardDistance=int(hit["guard.dist"]),
                Fall=int(hit["fall"]), Recover=int(hit["fall.recover"]), Hits=int(hit["numhits"]),
                Issuer=int(hit["p1stateno"]), Receiver=int(hit["p2stateno"]),
                Attack=_one(_one(collision_boxes(attack, 1))), Standing=standing[0],
                RefusedFallback=list(map(int, choice.groups())))


def lower_normal(ir, meta):
    require(meta["zipSha256"] == ARCHIVE and meta["definitionSha256"] == DEFINITION, "wrong source")
    def state(n, member="st"):
        s = selected_state(ir, n)
        require(s["file"] == meta["dependencies"][member], "wrong state library")
        return s
    def values(label):
        return _unique(_one(s for s in ir["otherSections"] if s["title"] == label)["entries"])
    def clock(n):
        return _ticks(_action(ir, n))
    def link(s, ordinal, kind):
        fields, gate = _ctrl(s, ordinal, kind)
        require(_compact(s["controllers"][ordinal]) == [("trigger1", "vely>0"), ("trigger1", "posy>=0")],
                "unverified touchdown")
        return int(fields["value"])
    state(-1, "cmd")
    state(-2, "st1")
    start = state(800)
    hit = _entry(ir, start, 0)
    require((hit["Issuer"], hit["Receiver"]) == (810, 820), "unproved state pair")
    actor, victim = state(hit["Issuer"]), state(hit["Receiver"])
    follow = state(link(victim, 4, "changestate"))
    floor = state(link(follow, 2, "selfstate"), "stcommon")
    for s, count in ((start, 5), (actor, 18), (victim, 5), (follow, 3)):
        require(len(s["controllers"]) == count, "unclassified controller")
    idle = _value(actor, 17)
    require(idle == 0 and _compare(_ctrl(actor, 17, "changestate")[1], "animtime") == 0
            and _compact(actor["controllers"][16]) == [("triggerall", "!win"), ("trigger1", "animtime=-1")]
            and _value(actor, 16, "ctrlset") == 1, "unexpected release of control")
    data, size = values("data"), values("size")
    life = int(data["life"])
    walk = Decimal(values("velocity")["walk.fwd"])*256
    require(walk == int(walk) and int(size["ground.front"]) > 0
            and size["xscale"] == size["yscale"] == "1", "unproved walk or scale")
    motion = dict(Life=life, Defense=int(data["defence"]), FallY=FALL_Y, Walk256=int(walk),
                  Front=int(size["ground.front"]), Back=int(size["ground.back"]))
    recovery, air = _recovery(ir, floor, motion, int(data["liedown.time"]), idle)
    require(floor["number"] == 5100, "wrong SelfState library target")
    for n in [idle, 20, *(recovery[k] for k in ("Bounce", "Knockdown", "Rise", "Knockout"))]:
        state(n, "stcommon")
    schedule = lower_binds(ir, victim["number"], actor["number"])
    observe(schedule)
    ticks = clock(int(dict(actor["entries"])["anim"]))
    width, always = _ctrl(actor, 4, "width")
    front, back = map(int, width["edge"].split(","))
    require(front == back and _int(always) == 1, "unproved Width")
    payment, debit = _payment(ir, actor, ticks, start["number"], life, ordinal=5, reset_trigger="trigger2")
    for s in (victim, follow):
        fields, gate = _ctrl(s, 0, "changeanim2")
        require(_compare(gate, "time") == 0 and int(fields["value"]) == s["number"], "wrong animation owner")
    turn = _element(_ctrl(victim, 1, "turn")[1], clock(victim["number"]))
    vel, at = _ctrl(victim, 3, "velset")
    screen, always = _ctrl(victim, 2, "screenbound")
    require(_element(at, clock(victim["number"])) == turn and _int(always) == 1
            and screen["movecamera"] == "1,0", "unsupported flight or camera")
    vx, vy = map(int, dict(follow["entries"])["velset"].split(","))
    gravity, always = _ctrl(follow, 1, "veladd")
    require(_int(always) == 1 and turn[1] >= schedule["Windows"][-1]["End"], "unsupported overlap")
    cues = []
    for i, kind in [(j, "playsnd") for j in range(4)] + [(13, "envshake"), (14, "explod"), (15, "explod")]:
        row, gate = _ctrl(actor, i, kind)
        cues.append(dict(Ordinal=i, Kind=kind, At=_element(gate, ticks)[1]))
    air.update(Idle=idle, Walk=_value(state(20, "stcommon"), 3, "changeanim"), Turn=5,
               Entry=int(dict(start["entries"])["anim"]), Issuer=int(dict(actor["entries"])["anim"]),
               Receiver=victim["number"], Follow=follow["number"])
    return dict(Format=1, Hidden=True, Archive=ARCHIVE, Definition=DEFINITION, Hit=hit, Motion=motion,
                Schedule=json.dumps(schedule, sort_keys=True, separators=(",", ":"))+"\n",
                Width=front, Payment=payment, DebitAt=debit, TurnAt=turn[1], ThrowX=int(vel["x"]),
                ThrowY=int(vel["y"]), Next=follow["number"], SpeedX=vx, SpeedY=vy, Gravity=float(gravity["y"]),
                Landing=floor["number"], Recovery=recovery, Tail=recovery_tail(ir), Cues=cues,
                Air={k: dict(Number=n, Ticks=clock(n)) for k, n in air.items()})


def compile_throw(archive, *, hidden=False, root_throw_800=False):
    require(hidden is True and root_throw_800 is True, "hidden 800 opt-in required")
    sources, air, missing, meta = archive_inputs(archive)
    require(not missing and meta["zipSha256"] == ARCHIVE, "unproved or incomplete archive")
    return lower_normal(build_ir(sources, air), meta)
