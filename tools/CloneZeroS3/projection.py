"""Strict S2 frame schema. Convert wire shape only. Numeric types and object order are compared."""
import struct
from scenarios import require, same

WORLD = """Round Phase Wins Finish Winner Timer Seed MatchTime Intro Slow LastId Combo Draws
           NextBits Pause Projectiles SuperPause Tick TickBits""".split()
ACTOR = """Seat Id Helper State Prev Time Pending Owner Ctrl Kind Move Physics Life Power Facing
           PosBits VelBits Anim AnimOwner Elem Age Draw AnimTime AnimClock Loops Vars FloatBits
           SysVars Commands Contact MoveHit MoveGuarded HitCount GuardCount Counter PendingDamage
           Guarded Guard GivenPower EarnedPower DownTime InGuardDist KO Pause HitPause Targets
           Attack Bind BindBits Children ContactFrame ContactTime ContactType Flip Hit Index KeyCtrl
           LifeMax NumProj Parent PauseMove RedLife ScaleBits SuperMove SysFloatBits X Y""".split()
HIT = """Id HitTime Shake Slide CtrlTime VelocityBits Fall Hits Guards Received Attr Chip Damage
         Frame Kill Source TargetedBy""".split()
DEF = """Id Damage Chip Priority HitPause GuardPause P2State Targets Attr Contact GuardFlag
         HitFlag P1State P2GetP1State""".split()
EFFECT = "Seat Owner Id Time Anim AnimOwner PosBits ScaleXBits ScaleYBits".split()
EVENT = "Kind Seat Helper State Time Site Anim AnimOwner".split()
CAMERA = "XBits ScaleBits MinimumBits MaximumBits".split()
FILES = {"Zero2k0.cns": "ST", "Zero2k0_Helper.cns": "ST0", "Zero2k0_-2.cns": "ST1",
         "Zero2k0_AI.txt": "ST2", "Zero2k0_common.cns": "STCOMMON", "CMD": "CMD"}


def select(value, keys, other=()):
    if not isinstance(value, dict) or set(value) != set(keys).union(other):
        raise ValueError(f"unexpected fields: {sorted(value) if isinstance(value, dict) else type(value)}")
    return {k: value[k] for k in keys}


def normalize_events(events, native):
    result = []
    for event in events:
        if native:
            row = list(event)
            require(len(row) == (6 if row[0] == "site" else 7), "unexpected event length")
            if row[0] == "site":
                name, line = row[3].rsplit("@", 1)
                row[3] = FILES[name] + "@" + line
        else:
            select(event, EVENT)
            row = [event[k] for k in ("Kind", "Seat", "Helper")]
            if event["Kind"] == "site":
                row += [event["Site"], event["State"], event["Time"]]
            else:
                require(event["Site"] == "", "unexpected site")
                row.extend(event[k] for k in ("State", "Time", "Anim", "AnimOwner"))
        require(row[0] in ("request", "anim", "init", "site"), row)
        result.append(row)
    return result


def command_buffer(buffer, native):
    result = select(buffer, ("Ages", "Previous", "Reader"), ("Active",))
    select(result["Reader"], ("SocdAllow", "SocdFirst", "ButtonAssistBuffer"))
    fields = ("Group", "Index", "Remaining", "Age", "StepAge", "Complete", "Completed", "Timers")
    result["Active"] = [array(p, fields, native) for p in buffer["Active"]]
    return result


def array(value, fields, native):
    if not native:
        return list(select(value, fields).values())
    require(isinstance(value, list) and len(value) == len(fields), "unexpected tuple shape")
    return value


def actor(value, native):
    result = select(value, ACTOR, ("HitDef", "GetHit", "Buffer"))
    result["HitDef"] = select(value["HitDef"], DEF)
    result["GetHit"] = select(value["GetHit"], HIT)
    if value["Helper"] in (0, 20000):
        result["Buffer"] = command_buffer(value["Buffer"], native)
    else:
        # The DTO carries an explicit empty buffer for helpers without an input reader.
        same(value["Buffer"], {} if native else dict(Ages=[], Previous=[], Reader=None, Active=[]),
             "unexpected helper input")
        result["Buffer"] = {}
    # JSON printers can spell 1f as 1, 1.0 or 1e0. Check the float32 coordinates against
    # their independent signed raw bits and keep both. JSON integer -0 is parsed as 0.
    for i, key in enumerate(("X", "Y")):
        number = result[key]
        require(type(number) in (float, int), "non-numeric position")
        bits, = struct.unpack("<i", struct.pack("<f", number))
        raw = result["PosBits"][i]
        require(type(raw) is int and (bits == raw or number == 0 and raw == -2147483648),
                "incoherent position")
        result[key] = float(number)
    return result


def projection(raw, native):
    header = select(raw, ("Frame", "Input", "Done"), ("End", "Events"))
    end = raw["End"]
    extra = ["Roots", "Helpers", "Explods"]
    if not native:
        extra.append("Camera")
        select(end["Camera"], CAMERA)
    world = select(end, WORLD, extra)
    require(len(end["Roots"]) == 2, "seat count")
    for key in ("Roots", "Helpers"):
        world[key] = [actor(x, native) for x in end[key]]
    require(end["Projectiles"] == [], "outside non-projectile domain")
    world["Explods"] = [array(e, EFFECT, native) for e in end["Explods"]]
    return dict(**header, End=world, Events=normalize_events(raw["Events"], native))


def compare(expected, actual, where):
    same(expected, actual, where)
