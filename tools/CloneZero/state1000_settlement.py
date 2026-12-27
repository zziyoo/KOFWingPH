"""Offline State 1000 projection. No runtime entities or state library."""
import json
from fractions import Fraction
from math import ceil
from pathlib import Path

HERE = Path(__file__).resolve().parent / "State1000Route"
RULES = json.loads((HERE / "settlement.json").read_text(encoding="utf-8"))
START = json.loads((HERE / "route.json").read_text(encoding="utf-8"))["move"]
ACTION = RULES["action"]
REDIRECT = RULES["redirect"]
OBSERVED = RULES["observed"]


def base(v5, v6):
    d = RULES["damage"]
    return max(d["minimum"], (d["base"] + v5) // (1 << v6))


def damage(fv2, fv1):
    d = RULES["damage"]
    return [ceil(fv2 * Fraction(fv1) * n / d["denominator"]) for n in d["numerators"]]


def activate(tick, fv2, fv1, v9):
    if v9:
        return None
    for s in RULES["segments"]:
        start = sum(ACTION["durations"][:s["element"]-1])
        if tick == start + s["offset"]:
            return RULES["common"] | s.get("override", {}) | {
                "id": s["id"], "element": s["element"], "damage": damage(fv2, fv1)}


def advance_decay(seen, received, contact):
    # Each NumTarget(ID) controller is persistent=0 for this attack instance.
    if contact and any(s["id"] == received and s["increment"] for s in RULES["segments"]):
        seen.add(received)
    return len(seen)


def redirect(target_id, hit, guarded, posture, current):
    if target_id != REDIRECT["targetId"]:
        return None
    desired = None
    if hit:
        desired = REDIRECT["hit"]
    elif guarded:
        desired = REDIRECT["guard"].get(posture)
    return desired if desired != current else None


def waypoint(sequence, elapsed):
    return next(state for start, state in reversed(sequence) if elapsed >= start)


def projection(mode, seat, direction, length, button=12, guard_start=14, guard_end=99):
    """One before-command row per tick. Scenario supplies collision class, not CSV values."""
    if mode not in ("hit", "stand", "crouch", "whiff", "clash"):
        raise ValueError(mode)
    trade = mode == "clash"
    guard = mode in ("stand", "crouch")
    crouch = mode == "crouch"
    durations = ACTION["durations"]
    elements = [i for i, n in enumerate(durations, 1) for _ in range(n)]
    a_id, b_id = 56+seat, 57-seat
    life, power, other = 1500, 0, 0
    seen = set()
    fv2 = v9 = contact = 0
    received, target, latched, pending = -1, None, None, None
    borrowed = landing = interrupted = released = None
    age = y = vx = vy = 0
    body = 0
    for rel in range(length):
        tick = rel - button
        live = 1 <= tick <= len(elements) and interrupted is None
        a_state = 1000 if live else 0
        if -3 <= tick <= 0:
            a_state = 10 if tick == -3 else 11
        if interrupted is not None:
            a_state = waypoint(OBSERVED["clashReaction"], rel-interrupted)
        # Counter context first appears one tick earlier on P2 in both native trades.
        counter_tick = OBSERVED["clashCounterTickBySeat"][seat]
        v5 = 8 if trade and tick >= counter_tick and interrupted in (None, rel) else 0
        if live:
            fv2 = base(v5, len(seen))
        if tick == 1:
            power += START["powerGainOnStart"]
            if trade:
                other += START["powerGainOnStart"]
        if not live and interrupted != rel:
            latched = None
            contact = 0

        # Common-state waypoints observed in these inputs. No generic reaction simulation.
        if trade:
            body = a_state
            if interrupted is not None and body == 0:
                received, target = 0, None
        elif landing is not None:
            body = waypoint(OBSERVED["landingReaction"], rel-landing)
            if body == 5120:
                received, target = 0, None
        elif released is not None:
            if crouch:
                if rel == released or rel >= guard_end+2:
                    body = 0
                elif rel == released+1:
                    body = 10
                else:
                    body = 11 if rel <= guard_end else 12
            else:
                body = 20 if released < rel <= guard_end else 0
        elif borrowed is None:
            if guard and rel in (guard_start+1, guard_start+3):
                body = 120 if rel == guard_start+1 else 130 + int(crouch)
            if contact == 3 and live:
                body = 130 + int(crouch) if guard else 5001
                if guard:
                    received, target = 0, None

        row = dict(rel=rel, aId=a_id, bId=b_id, aState=a_state, aPower=power, bPower=other,
                   bLife=life, v5=v5, fv1=1, v6=len(seen), fv2=fv2, v9=v9, contact=contact,
                   hit=0 if guard else contact, guarded=contact if guard else 0,
                   target=target, received=received, shake=int(pending is not None),
                   stateOwner=seat+1 if borrowed else 2-seat, hitDef=latched["id"] if latched else 0,
                   edge=20 if live and tick <= sum(durations[:ACTION["edgeBefore"]-1]) else 0,
                   dist=0 if live and tick > sum(durations[:ACTION["zeroDistanceFrom"]-1]) else 150,
                   aCtrl=int(a_state in (0, 10, 11) or tick == len(elements)))
        row["damage"], row["guardDamage"] = latched["damage"] if latched else [0, 0]
        if rel > 0:
            row["aFacing"] = direction
        if live:
            row.update(aTime=tick, aElem=elements[tick % len(elements)],
                       notHitBy=int(tick <= sum(durations[:ACTION["protectedBefore"]-1])))
        if borrowed:
            row.update(bTime=age, bAnim=body, bVx=vx, bVy=vy, bY=y)
        row["bState"] = body
        row["bCtrl"] = int(body in (0, 10, 11, 12, 20))
        yield row

        if pending:
            idx = int(guard)
            life -= pending["damage"][idx]
            gain, give = pending["get"][idx], pending["give"][idx]
            power += gain + (give if trade else 0)
            other += give + (gain if trade else 0)
            pending = None

        v9 = int(body == REDIRECT["hit"])
        if live:
            advance_decay(seen, received if target else None, contact)
            # 1007 declares type S. On the following tick the standing controller wins.
            posture = "C" if body == 152 else "S"
            dest = redirect(received if target else None, contact and not guard, contact and guard, posture, body)
            if dest:
                borrowed = body = dest
                age = vx = vy = y = 0
                v9 = int(dest == REDIRECT["hit"])
            if contact:
                contact += 1
            hd = activate(tick, base(v5, len(seen)), 1, v9)
            if hd:
                latched = hd
                if mode != "whiff" and (not trade or hd["element"] >= ACTION["protectedBefore"]):
                    pending = hd
                    received, target, contact = hd["id"], b_id, 1
                    body = (152 if crouch else 150) if guard else 5000
                    if trade:
                        interrupted = rel + 1

        if borrowed == REDIRECT["hit"]:
            if vy > 0 and y >= 0:
                borrowed, landing = None, rel + 1
            else:
                if age == REDIRECT["hitLaunchTime"]:
                    vx, vy = REDIRECT["hitVelocity"]
                if age >= REDIRECT["hitLaunchTime"]:
                    vy += REDIRECT["gravity"]
                    y += vy
                age += 1
        elif borrowed:
            spans = REDIRECT["guardDurations"]
            if age == sum(spans):
                released = rel + 1
                borrowed, body, received, target = None, 0, 0, None
            else:
                if sum(spans[:2]) <= age < sum(spans[:4]):
                    vx = REDIRECT["guardVelocity"]
                age += 1
