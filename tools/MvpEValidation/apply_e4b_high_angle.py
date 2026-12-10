"""Apply E4b MAX High Angle Geyser (State 3150 -> 3151 -> 3152) to the Terry profiles.

Original facts verified read-only before patching (Terry-H.cns / Terry.cmd / Terry.air):

* `[Statedef 3150]`: `poweradd = -1000`, `PowerAdd -2000` at time 0 when `var(40) = 0`,
  `varset var(40) = 0`, NotHitBy SCA until `AnimElemTime(6) < 0`, SuperPause 28/28,
  VelSet x=12.5 at AnimElem 4 with VelMul .86 afterwards, HitDef at AnimElem 6
  (`damage 13`, pausetime 44,46, ground.velocity 0, air.velocity -4.5,-6.5, ID 30),
  ChangeState 3151 at AnimTime=0.
* `[Statedef 3151]`: anim 3101, VelSet x=3,y=-6 at AnimElem 2, VelAdd y=.4 after,
  HitDef at AnimElem 1 (pausetime 11,13, velocity -2,-8) and AnimElem 2 with
  AnimElemTime 0/4/8 re-arms (pausetime 3,5, velocity -4.5,-6.5); exits to 3152
  when `Vel Y > 0 && Pos Y >= 0`.
* `[Statedef 3152]`: anim 3152, Helpers State 3160 at AnimElem 1..5 with pos
  16/32/48/64/80; State 3160 uses anim 3020, damage base 16, pausetime 0,5,
  velocity -4.5,-6.5, yaccel .5.
* Terry.air: Action 3150 = 48 ticks (elem6 at tick 35, elem4 at tick 30);
  Action 3101 = 28 ticks (elem1 tick 0, elem2 tick 3); Action 3152 = 67 ticks
  (elems 1..5 start at 0/5/10/15/20).

Single-move encoding (BattleCore has one phase timeline per move):
startup 35, airMotion takeoff 51 / landing 81 (vy 6, gravity .4), five attacks,
then five stationary geysers spawned at move ticks 81/86/91/96/101. The original
ground dash (12.5 * .86^k) is emitted as per-tick position steps 31..47.

Usage:
  python tools/MvpEValidation/apply_e4b_high_angle.py [--write]
"""

from __future__ import annotations

import argparse
import copy
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "local-mugen" / "stage26-native-engine" / "engine" / "chars" / "terry" / "B1.5泰利（98版）"

PROFILES = (
    (ROOT / "data" / "characters" / "terry98-mvp-d-default" / "default.fighter.json",
     ROOT / "data" / "characters" / "terry98-mvp-d-default" / "binding.json"),
    (ROOT / "data" / "characters" / "terry98-mvp-d-mode2" / "mode2.fighter.json",
     ROOT / "data" / "characters" / "terry98-mvp-d-mode2" / "binding.json"),
)

MOVE_ID = "TerryMaxHighAngleGeyser3150"
COMMAND_ID = "MaxHighAngleGeyser"
TOTAL_TICKS = 148
STARTUP = 35
TAKEOFF = 51
LANDING = 81
GEYSER_OFFSETS = (16, 32, 48, 64, 80)
GEYSER_TICKS = (81, 86, 91, 96, 101)


def frac(numerator: int, denominator: int = 1) -> dict:
    return {"numerator": numerator, "denominator": denominator}


def exact(value: float) -> dict:
    return frac(round(value * 1_000_000), 1_000_000)


def decode_cp932(path: Path) -> list[str]:
    return [line.rstrip("\r") for line in path.read_bytes().decode("cp932").splitlines()]


def statedef_block(cns: list[str], state: int) -> str:
    start = next(i for i, line in enumerate(cns) if line.strip().lower() == f"[statedef {state}]")
    end = next(i for i in range(start + 1, len(cns)) if re.match(r"^\s*\[statedef", cns[i], re.I))
    return "\n".join(cns[start:end])


def action(air: list[str], number: int) -> tuple[list[int], dict[int, tuple[int, int, int, int]]]:
    begin = next(i for i, line in enumerate(air) if re.match(rf"^\s*\[Begin Action {number}\]", line, re.I))
    durations: list[int] = []
    boxes: dict[int, tuple[int, int, int, int]] = {}
    current = -1
    pending = None
    for line in air[begin + 1:]:
        if re.match(r"^\s*\[Begin Action", line, re.I):
            break
        match = re.match(r"^\s*[-\d]+\s*,\s*[-\d]+\s*,\s*[-\d]+\s*,\s*[-\d]+\s*,\s*(\d+)", line)
        if match:
            current += 1
            durations.append(int(match.group(1)))
            if pending is not None:
                boxes[current] = pending
                pending = None
            continue
        box = re.match(r"^\s*Clsn1\[0\]\s*=\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)", line)
        if box:
            pending = tuple(int(box.group(i)) for i in range(1, 5))
    return durations, boxes


def verify_original() -> dict:
    cmd = "\n".join(decode_cp932(SOURCE / "Terry.cmd"))
    cns = decode_cp932(SOURCE / "Terry-H.cns")
    air = decode_cp932(SOURCE / "Terry.air")

    assert 'command = ~D, DF, F, D, DF, F, a+b' in cmd
    assert re.search(r'name = "MAXハイアングルゲイザー"\s*\n\s*command = ~D, DF, F, D, DF, F, a\+b\s*\n\s*time = 30', cmd)
    assert "value = 3150" in cmd
    assert "value = 3350" in cmd

    block = statedef_block(cns, 3150)
    assert re.search(r"poweradd\s*=\s*-1000", block, re.I)
    assert re.search(r"type\s*=\s*PowerAdd", block, re.I) and re.search(r"value\s*=\s*-2000", block, re.I)
    assert re.search(r"AnimElemTime\(6\)\s*<\s*0", block, re.I)
    assert re.search(r"type\s*=\s*SuperPause", block, re.I)
    assert re.search(r"\btime\s*=\s*28\b", block, re.I) and re.search(r"\bmovetime\s*=\s*28\b", block, re.I)
    assert re.search(r"type\s*=\s*VelSet", block, re.I) and re.search(r"x\s*=\s*12\.5", block, re.I)
    assert re.search(r"type\s*=\s*VelMul", block, re.I) and re.search(r"x\s*=\s*\.86", block, re.I)
    assert re.search(r"damage\s*=\s*floor\(\(13-var\(21\)\)", block, re.I)
    assert re.search(r"pausetime\s*=\s*44\+\(Helper\(40000\),var\(0\)\),46", block, re.I)
    assert re.search(r"air\.velocity\s*=\s*-4\.5-ifelse\(var\(40\),0\.5,0\),-6\.5", block, re.I)
    assert re.search(r"value\s*=\s*3151", block, re.I)

    rising = statedef_block(cns, 3151)
    assert re.search(r"type\s*=\s*VelSet", rising, re.I) and re.search(r"x\s*=\s*3\s*\n\s*y\s*=\s*-6", rising, re.I)
    assert re.search(r"type\s*=\s*VelAdd", rising, re.I) and re.search(r"y\s*=\s*\.4", rising, re.I)
    assert re.search(r"damage\s*=\s*floor\(\(\(11-var\(21\)\)/var\(23\)\)", rising, re.I)
    assert re.search(r"pausetime\s*=\s*11\+\(Helper\(40000\),var\(0\)\),13", rising, re.I)
    assert re.search(r"pausetime\s*=\s*3\+\(Helper\(40000\),var\(0\)\),5", rising, re.I)
    assert "value = 3152" in rising

    finisher = statedef_block(cns, 3152)
    assert re.search(r"stateno\s*=\s*3160", finisher, re.I)
    helper = statedef_block(cns, 3160)
    assert re.search(r"anim\s*=\s*3020", helper, re.I)
    assert re.search(r"damage\s*=\s*floor\(\(\(ifelse\(root,var\(6\),16,8\)", helper, re.I)
    assert re.search(r"pausetime\s*=\s*0\s*,\s*5", helper, re.I)
    assert re.search(r"air\.velocity\s*=\s*-4\.5-ifelse\(Root,var\(40\),0\.5,0\),-6\.5", helper, re.I)

    durations, boxes = action(air, 3150)
    starts = [sum(durations[:i]) for i in range(len(durations))]
    assert durations == [3, 4, 23, 2, 3, 7, 2, 2, 2], durations
    assert (starts[3], starts[5]) == (30, 35), (starts[3], starts[5])
    assert boxes[5] == (36, -68, 64, -20), boxes.get(5)

    rising_durations, rising_boxes = action(air, 3101)
    rising_starts = [sum(rising_durations[:i]) for i in range(len(rising_durations))]
    assert rising_durations == [3, 14, 2, 3, 3, 3], rising_durations
    assert rising_starts[1] == 3
    assert rising_boxes[0] == (12, -84, 56, -30) and rising_boxes[1] == (8, -36, 44, -124)

    finisher_durations, _ = action(air, 3152)
    assert finisher_durations == [5, 5, 5, 5, 5, 29, 6, 7], finisher_durations
    assert sum(finisher_durations) == 67

    return {"rising_total": sum(rising_durations), "finisher_total": sum(finisher_durations)}


def box_center_half(box: tuple[int, int, int, int]) -> tuple[dict, dict, dict, dict]:
    x0, y0, x1, y1 = box
    center_x = (x0 + x1) / 2
    center_y = (-y0 + -y1) / 2
    half_w = (x1 - x0) / 2
    half_h = abs(y1 - y0) / 2
    return exact(center_x), exact(center_y), exact(half_w), exact(half_h)


def build_attack(box: tuple[int, int, int, int], first: int, last: int, group: int, damage: int,
                 hitstop: dict, velocity: tuple[float, float], gravity: tuple[int, int],
                 launch_airborne_only: bool) -> dict:
    cx, cy, hw, hh = box_center_half(box)
    return {
        "offsetForward": cx,
        "offsetUp": cy,
        "halfWidth": hw,
        "halfHeight": hh,
        "firstActiveFrame": first,
        "lastActiveFrame": last,
        "height": "Mid",
        "damage": 0,
        "hitstunFrames": 17,
        "blockstunFrames": 17,
        "groundKnockback": frac(0),
        "groundKnockbackFriction": frac(0),
        "blockKnockback": frac(0),
        "launchVelocityX": exact(velocity[0]),
        "launchVelocityY": exact(velocity[1]),
        "knockdownFrames": 20,
        "wakeupFrames": 25,
        "hitstopFrames": 0,
        "hitstopByOutcome": hitstop,
        "contactOnEdge": True,
        "contactGroup": group,
        "dynamicDamage": {"normalBase": damage, "counterBase": damage, "useContactDivisor": False},
        "launchGravity": frac(*gravity),
        "launchOnAirborneOnly": launch_airborne_only,
        "getPowerHit": 0,
        "getPowerGuard": 0,
        "givePowerHit": 15,
        "givePowerGuard": 15,
    }


def build_geyser(template: dict, type_id: str, spawn_tick: int, offset: int) -> dict:
    top = copy.deepcopy(template)
    top["projectileTypeId"] = type_id
    top["speedX"] = frac(0)
    top["speedY"] = frac(0)
    top["lifetimeFrames"] = 24
    top["maxAlive"] = 1
    top["spawnAtActiveFrame"] = spawn_tick - STARTUP
    top["edgeBound"] = None
    hit = copy.deepcopy(template["hit"])
    for key in ("hitstopByOutcome", "contactOnEdge", "counterDamage", "contactGroup", "dynamicDamage"):
        hit.pop(key, None)
    hit.update({
        "offsetForward": frac(offset),
        "offsetUp": frac(0),
        "halfWidth": frac(40),
        "halfHeight": frac(68),
        "firstActiveFrame": 0,
        "lastActiveFrame": 0,
        "height": "Mid",
        "damage": 0,
        "hitstunFrames": 17,
        "blockstunFrames": 17,
        "groundKnockback": frac(0),
        "groundKnockbackFriction": frac(0),
        "blockKnockback": frac(0),
        "launchVelocityX": frac(9, 2),
        "launchVelocityY": frac(13, 2),
        "knockdownFrames": 20,
        "wakeupFrames": 25,
        "hitstopFrames": 5,
        "getPowerHit": 0,
        "getPowerGuard": 0,
        "givePowerHit": 15,
        "givePowerGuard": 15,
    })
    top["hit"] = hit
    span = copy.deepcopy(hit)
    span["offsetForward"] = frac(offset)
    span["hitstopByOutcome"] = {
        "hit": {"attackerFrames": 0, "defenderFrames": 5},
        "block": {"attackerFrames": 0, "defenderFrames": 3},
    }
    top["timeline"] = {
        "movementFrames": 24,
        "hitSpans": [
            {
                "firstFrame": 2, "lastFrame": 2,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(107), "maxY": frac(40)},
                "hit": copy.deepcopy(span), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 16, "counterBase": 16, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(1, 2),
            },
            {
                "firstFrame": 3, "lastFrame": 3,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(99), "maxY": frac(96)},
                "hit": copy.deepcopy(span), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 16, "counterBase": 16, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(1, 2),
            },
            {
                "firstFrame": 4, "lastFrame": 10,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(99), "maxY": frac(136)},
                "hit": copy.deepcopy(span), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 16, "counterBase": 16, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(1, 2),
            },
        ],
        "requestPauseOnHit": False,
        "guardThreatFrames": 5,
        "contactOnSpawnFrame": False,
        "removeAfterFirstContact": False,
        "projectileClash": False,
        "latchesDynamicDamageAtSpawn": False,
        "respectsAirFollowupRestriction": False,
    }
    return top


def dash_steps() -> list[dict]:
    steps = []
    value = 12.5
    for tick in range(31, 48):
        value *= 0.86
        steps.append({"frame": tick, "x": exact(value)})
    return steps


def build_move(projectiles: list[dict]) -> dict:
    hitstop_first = {"hit": {"attackerFrames": 44, "defenderFrames": 46},
                     "block": {"attackerFrames": 32, "defenderFrames": 32}}
    hitstop_rising = {"hit": {"attackerFrames": 11, "defenderFrames": 13},
                      "block": {"attackerFrames": 32, "defenderFrames": 32}}
    hitstop_repeat = {"hit": {"attackerFrames": 3, "defenderFrames": 5},
                      "block": {"attackerFrames": 3, "defenderFrames": 3}}
    attacks = [
        build_attack((36, -68, 64, -20), 0, 0, 1, 13, hitstop_first, (4.5, 6.5), (1, 2), True),
        build_attack((12, -84, 56, -30), 48 - STARTUP, 48 - STARTUP, 2, 11, hitstop_rising, (2, 8), (1, 2), False),
        build_attack((8, -36, 44, -124), 51 - STARTUP, 51 - STARTUP, 3, 11, hitstop_repeat, (4.5, 6.5), (1, 2), False),
        build_attack((8, -36, 44, -124), 55 - STARTUP, 55 - STARTUP, 4, 11, hitstop_repeat, (4.5, 6.5), (1, 2), False),
        build_attack((8, -36, 44, -124), 59 - STARTUP, 59 - STARTUP, 5, 11, hitstop_repeat, (4.5, 6.5), (1, 2), False),
    ]
    return {
        "moveId": MOVE_ID,
        "commandId": COMMAND_ID,
        "startupFrames": STARTUP,
        "activeFrames": TOTAL_TICKS - STARTUP - 1,
        "recoveryFrames": 1,
        "allowedFrom": "GroundIdle",
        "minimumStartDistance": None,
        "maximumStartBodyDistance": None,
        "guardThreatFrames": None,
        "hurtboxTimeline": None,
        "positionSteps": dash_steps(),
        "returnsToCrouch": False,
        "walkOnCrouchRecovery": False,
        "faceOpponentOnStart": True,
        "deferCrouchOnNaturalExit": False,
        "airMotion": {
            "takeoffFrame": TAKEOFF,
            "landingFrame": LANDING,
            "forwardVelocity": frac(3),
            "upwardVelocity": frac(6),
            "gravity": frac(2, 5),
            "horizontalRetention": frac(1),
        },
        "invulnerableFrames": 0,
        "playerPushOffFromFrame": -1,
        "reversals": None,
        "contactResetTicks": None,
        "attacks": attacks,
        "cancels": [],
        "reservedCancels": None,
        "throws": [],
        "projectiles": projectiles,
        "requiresNoActiveProjectiles": False,
        "guardCancel": None,
        "powerCost": 3000,
        "powerCostFrame": 0,
        "powerCostInMaxMode": 1000,
        "clearsMaxMode": True,
        "requiresMaxMode": False,
        "requiresNoMaxMode": False,
        "superPause": {"time": 28, "movetime": 28},
        "invulnerabilityWindows": [
            {"firstFrame": 0, "lastFrame": STARTUP - 1, "immunity": "All"},
        ],
    }


def install_profile(fighter_path: Path, binding_path: Path, write: bool) -> list[str]:
    changes: list[str] = []
    data = json.loads(fighter_path.read_text(encoding="utf-8-sig"))
    commands = data.setdefault("commands", [])
    moves = data.setdefault("moves", [])

    desired_command = {
        "commandId": COMMAND_ID,
        "directions": ["Down", "DownForward", "Forward", "Down", "DownForward", "Forward"],
        "buttons": ["LightKick", "HeavyKick"],
        "maxSequenceFrames": 30,
        "buttonToleranceFrames": 3,
        "priority": 25,
        "bufferLifetimeFrames": 2,
        "chargeHoldFrames": 0,
        "chargeReleaseToleranceFrames": 0,
        "matchHeldMotion": False,
        "matchCompletedMotion": False,
        "matchInitialCardinalRelease": False,
        "reserveGroundInput": False,
        "reserveOnEdgeDirection": False,
    }
    index = next((i for i, c in enumerate(commands) if c.get("commandId") == COMMAND_ID), None)
    if index is None:
        commands.append(desired_command)
        changes.append(f"{fighter_path.name}: command {COMMAND_ID}")
    elif commands[index] != desired_command:
        commands[index] = desired_command
        changes.append(f"{fighter_path.name}: refresh command {COMMAND_ID}")

    template_move = next((m for m in moves if m.get("projectiles")), None)
    assert template_move is not None, "PowerWave projectile template missing"
    template = template_move["projectiles"][0]
    projectiles = [
        build_geyser(template, f"TerryMaxHighAngleGeyser3160{i}", tick, offset)
        for i, (tick, offset) in enumerate(zip(GEYSER_TICKS, GEYSER_OFFSETS), start=1)
    ]

    desired = build_move(projectiles)
    index = next((i for i, m in enumerate(moves) if m.get("moveId") == MOVE_ID), None)
    if index is None:
        moves.append(desired)
        changes.append(f"{fighter_path.name}: move {MOVE_ID}")
    elif moves[index] != desired:
        moves[index] = desired
        changes.append(f"{fighter_path.name}: refresh move {MOVE_ID}")

    binding = json.loads(binding_path.read_text(encoding="utf-8-sig"))
    clips = binding.setdefault("clips", {})
    for state in (3150, 3101, 3152):
        clip = f"state{state}"
        if clip not in clips:
            clips[clip] = {"action": state, "loop": False}
            changes.append(f"{binding_path.name}: clip {clip} -> action {state}")
    for projectile in projectiles:
        clip = f"projectile_{projectile['projectileTypeId']}"
        if clip not in clips:
            clips[clip] = {"action": 3020, "loop": False}
            changes.append(f"{binding_path.name}: clip {clip} -> action 3020")
    timelines = binding.setdefault("moveTimelines", {})
    desired_timeline = [
        {"startTick": 0, "clip": "state3150"},
        {"startTick": 48, "clip": "state3101"},
        {"startTick": LANDING, "clip": "state3152"},
    ]
    if timelines.get(MOVE_ID) != desired_timeline:
        timelines[MOVE_ID] = desired_timeline
        changes.append(f"{binding_path.name}: moveTimeline {MOVE_ID}")
    move_bindings = binding.setdefault("moves", {})
    if MOVE_ID not in move_bindings:
        move_bindings[MOVE_ID] = {"Startup": "state3150", "Active": "state3150", "Recovery": "state3152"}
        changes.append(f"{binding_path.name}: move {MOVE_ID}")

    if write and changes:
        fighter_path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
        binding_path.write_text(json.dumps(binding, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()

    facts = verify_original()
    print(f"original: rising={facts['rising_total']} ticks, finisher={facts['finisher_total']} ticks")
    changes: list[str] = []
    for fighter_path, binding_path in PROFILES:
        if not fighter_path.exists() or not binding_path.exists():
            print(f"skip missing profile: {fighter_path}")
            continue
        changes += install_profile(fighter_path, binding_path, args.write)
    for change in changes:
        print(change)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
