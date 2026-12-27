"""Fixed common schema. Select required fields explicitly on both sides; never intersect key sets."""
from scenarios import require, same

WORLD = "Round Phase Wins Finish Winner Timer Seed MatchTime Intro Slow LastId".split()
ACTOR = """Seat Id Helper State Prev Time Pending Owner Ctrl Kind Move Physics Life Power Facing
           PosBits VelBits Anim AnimOwner Elem Age Draw AnimTime AnimClock Loops Vars FloatBits
           SysVars Commands Contact MoveHit MoveGuarded HitCount GuardCount Counter PendingDamage
           Guarded Guard GivenPower EarnedPower DownTime InGuardDist KO Pause HitPause Targets""".split()
HIT = "Id HitTime Shake Slide CtrlTime VelocityBits Fall Hits Guards Received".split()
DEF = "Id Damage Chip Priority HitPause GuardPause P2State Targets".split()
FILES = {"Zero2k0.cns": "ST", "Zero2k0_Helper.cns": "ST0", "Zero2k0_-2.cns": "ST1",
         "Zero2k0_AI.txt": "ST2", "Zero2k0_common.cns": "STCOMMON", "CMD": "CMD"}


def select(value, keys):
    return {k: value[k] for k in keys}


def normalize_events(events, native):
    result = []
    for event in events:
        if native:
            row = list(event)
            if row[0] == "site":
                name, line = row[3].rsplit("@", 1)
                row[3] = FILES[name] + "@" + line
        else:
            row = [event[k] for k in ("Kind", "Seat", "Helper")]
            if event["Kind"] == "site":
                row += [event["Site"], event["State"], event["Time"]]
            else:
                row.extend(event[k] for k in ("State", "Time", "Anim", "AnimOwner"))
        require(row[0] in ("request", "anim", "init", "site"), row)
        result.append(row)
    return result


def command_buffer(buffer, native):
    result = select(buffer, ("Ages", "Previous", "Reader"))
    fields = ("Group", "Index", "Remaining", "Age", "StepAge", "Complete", "Completed", "Timers")
    result["Active"] = buffer["Active"] if native else [[p[k] for k in fields] for p in buffer["Active"]]
    return result


def actor(value, native):
    result = select(value, ACTOR)
    result["HitDef"] = select(value["HitDef"], DEF)
    result["GetHit"] = select(value["GetHit"], HIT)
    if value["Helper"] in (0, 20000):
        result["Buffer"] = command_buffer(value["Buffer"], native)
    return result


def projection(raw, native):
    end = raw["End"]
    world = select(end, WORLD)
    require(len(end["Roots"]) == 2, "seat count")
    for key in ("Roots", "Helpers"):
        world[key] = [actor(x, native) for x in end[key]]
    if native:
        require(end["Projectiles"] == [], "source left the non-projectile domain")
    return dict(**select(raw, ("Frame", "Input", "Done")), End=world,
                Events=normalize_events(raw["Events"], native))


def compare(expected, actual, where):
    same(expected, actual, where)
