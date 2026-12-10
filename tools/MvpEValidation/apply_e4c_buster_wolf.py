"""Apply E4c MAX Buster Wolf (State 3250 -> 3255) to the Terry profiles.

Original facts verified read-only before patching (Terry-H.cns / Terry.cmd / Terry.air):

* `[Statedef 3250]`: `poweradd = -1000`, `PowerAdd -2000` at time 0 when `var(40) = 0`,
  `varset var(40) = 0`, NotHitBy SCA until `AnimElemTime(12) < 0`, SuperPause 28/28,
  VelSet x=15 at AnimElem 11 with VelMul .892 afterwards, VelSet x=0 at AnimElem 17,
  HitDef window `AnimElemTime(11) >= 0 && AnimElemTime(17) < 0` (damage 42,
  pausetime 32,34, velocity -4.5,-6.5, ID 50), ChangeState 3255 on movecontact.
* `[Statedef 3255]`: anim 3205, HitDef at AnimElem 6 (damage 34, pausetime 11,32,
  velocity -4.5,-6.5), ends at AnimTime=0.
* Terry.air: Action 3250 = 78 ticks, elem11 starts at tick 35, elem17 at tick 56,
  Clsn1 (10,-94,53,-23) on elems 11..14; Action 3205 = 65 ticks, elem6 at tick 6,
  Clsn1 (-10,-145,128,0) on elems 6..9.

Single-move encoding: startup 35, rush HitDef ticks 35..55, explosion HitDef at
tick 44 (3205 starts at tick 38), total 103. Contact-gated 3255 is approximated by a
fixed tick switch; whiff still plays the explosion pose and can hit.

Usage:
  python tools/MvpEValidation/apply_e4c_buster_wolf.py [--write]
"""

from __future__ import annotations

import argparse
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

MOVE_ID = "TerryMaxBusterWolf3250"
COMMAND_ID = "MaxBusterWolf"
STARTUP = 35
FOLLOWUP_TICK = 38
EXPLOSION_TICK = 44
TOTAL_TICKS = FOLLOWUP_TICK + 65


def frac(numerator: int, denominator: int = 1) -> dict:
    return {"numerator": numerator, "denominator": denominator}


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

    assert 'command = ~D, DF, F, D, DF, F, x+y' in cmd
    assert re.search(r'name = "MAXバスターウルフ"\s*\n\s*command = ~D, DF, F, D, DF, F, x\+y\s*\n\s*time = 30', cmd)

    block = statedef_block(cns, 3250)
    assert re.search(r"poweradd\s*=\s*-1000", block, re.I)
    assert re.search(r"type\s*=\s*PowerAdd", block, re.I) and re.search(r"value\s*=\s*-2000", block, re.I)
    assert re.search(r"AnimElemTime\(12\)\s*<\s*0", block, re.I)
    assert re.search(r"type\s*=\s*SuperPause", block, re.I)
    assert re.search(r"\btime\s*=\s*28\b", block, re.I) and re.search(r"\bmovetime\s*=\s*28\b", block, re.I)
    assert re.search(r"x\s*=\s*15\b", block, re.I) and re.search(r"x\s*=\s*\.892", block, re.I)
    assert re.search(r"AnimElemTime\(11\)\s*>=\s*0\s*&&\s*AnimElemTime\(17\)\s*<\s*0", block, re.I)
    assert re.search(r"damage\s*=\s*floor\(\(ifelse\(var\(6\),42,34\)", block, re.I)
    assert re.search(r"pausetime\s*=\s*32\+\(Helper\(40000\),var\(0\)\),34", block, re.I)
    assert re.search(r"value\s*=\s*3255", block, re.I)

    followup = statedef_block(cns, 3255)
    assert re.search(r"anim\s*=\s*3205", followup, re.I)
    assert re.search(r"damage\s*=\s*floor\(\(34-var\(21\)\)", followup, re.I)
    assert re.search(r"pausetime\s*=\s*11,32\+helper\(40000\),var\(0\)", followup, re.I)

    durations, boxes = action(air, 3250)
    starts = [sum(durations[:i]) for i in range(len(durations))]
    assert len(durations) == 23 and sum(durations) == 78, (len(durations), sum(durations))
    assert (starts[10], starts[11], starts[16]) == (35, 37, 47), (starts[10], starts[11], starts[16])
    assert boxes[10] == (10, -94, 53, -23), boxes.get(10)

    followup_durations, followup_boxes = action(air, 3205)
    assert len(followup_durations) == 23 and sum(followup_durations) == 65
    assert followup_durations[:6] == [1, 1, 2, 2, 3, 3], followup_durations[:6]
    assert followup_boxes[5] == (-10, -145, 128, 0), followup_boxes.get(5)

    return {"elem11": starts[10], "elem12": starts[11], "elem17": starts[16],
            "followup_hit": 6, "followup_total": sum(followup_durations)}


def attack(box: tuple[int, int, int, int], first: int, last: int, group: int, damage: int,
           hitstop: dict) -> dict:
    x0, y0, x1, y1 = box
    return {
        "offsetForward": frac((x0 + x1), 2),
        "offsetUp": frac((-y0 + -y1), 2),
        "halfWidth": frac((x1 - x0), 2),
        "halfHeight": frac(abs(y1 - y0), 2),
        "firstActiveFrame": first,
        "lastActiveFrame": last,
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
        "hitstopFrames": 0,
        "hitstopByOutcome": hitstop,
        "contactOnEdge": True,
        "contactGroup": group,
        "dynamicDamage": {"normalBase": damage, "counterBase": damage, "useContactDivisor": False},
        "launchGravity": frac(1, 2),
        "getPowerHit": 0,
        "getPowerGuard": 0,
        "givePowerHit": 15,
        "givePowerGuard": 15,
    }


def build_move(facts: dict) -> dict:
    rush = attack((10, -94, 53, -23), 0, facts["elem17"] - STARTUP - 1, 1, 42,
                  {"hit": {"attackerFrames": 32, "defenderFrames": 34},
                   "block": {"attackerFrames": 32, "defenderFrames": 32}})
    explosion = attack((-10, -145, 128, 0), EXPLOSION_TICK - STARTUP, EXPLOSION_TICK - STARTUP, 2, 34,
                       {"hit": {"attackerFrames": 11, "defenderFrames": 32},
                        "block": {"attackerFrames": 11, "defenderFrames": 11}})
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
        "positionSteps": [{"frame": STARTUP + 1, "x": frac(15)}],
        "returnsToCrouch": False,
        "walkOnCrouchRecovery": False,
        "faceOpponentOnStart": True,
        "deferCrouchOnNaturalExit": False,
        "airMotion": None,
        "invulnerableFrames": 0,
        "playerPushOffFromFrame": -1,
        "reversals": None,
        "contactResetTicks": None,
        "attacks": [rush, explosion],
        "cancels": [],
        "reservedCancels": None,
        "throws": [],
        "projectiles": [],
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
            {"firstFrame": 0, "lastFrame": facts["elem12"] - 1, "immunity": "All"},
        ],
    }


def install_profile(fighter_path: Path, binding_path: Path, facts: dict, write: bool) -> list[str]:
    changes: list[str] = []
    data = json.loads(fighter_path.read_text(encoding="utf-8-sig"))
    commands = data.setdefault("commands", [])
    moves = data.setdefault("moves", [])

    desired_command = {
        "commandId": COMMAND_ID,
        "directions": ["Down", "DownForward", "Forward", "Down", "DownForward", "Forward"],
        "buttons": ["LightPunch", "HeavyPunch"],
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

    desired = build_move(facts)
    index = next((i for i, m in enumerate(moves) if m.get("moveId") == MOVE_ID), None)
    if index is None:
        moves.append(desired)
        changes.append(f"{fighter_path.name}: move {MOVE_ID}")
    elif moves[index] != desired:
        moves[index] = desired
        changes.append(f"{fighter_path.name}: refresh move {MOVE_ID}")

    binding = json.loads(binding_path.read_text(encoding="utf-8-sig"))
    clips = binding.setdefault("clips", {})
    for state in (3250, 3205):
        clip = f"state{state}"
        if clip not in clips:
            clips[clip] = {"action": state, "loop": False}
            changes.append(f"{binding_path.name}: clip {clip} -> action {state}")
    timelines = binding.setdefault("moveTimelines", {})
    desired_timeline = [
        {"startTick": 0, "clip": "state3250"},
        {"startTick": FOLLOWUP_TICK, "clip": "state3205"},
    ]
    if timelines.get(MOVE_ID) != desired_timeline:
        timelines[MOVE_ID] = desired_timeline
        changes.append(f"{binding_path.name}: moveTimeline {MOVE_ID}")
    move_bindings = binding.setdefault("moves", {})
    if MOVE_ID not in move_bindings:
        move_bindings[MOVE_ID] = {"Startup": "state3250", "Active": "state3250", "Recovery": "state3205"}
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
    print(f"original: elem11={facts['elem11']} elem12={facts['elem12']} elem17={facts['elem17']} "
          f"followup hit=+{facts['followup_hit']}")
    changes: list[str] = []
    for fighter_path, binding_path in PROFILES:
        if not fighter_path.exists() or not binding_path.exists():
            print(f"skip missing profile: {fighter_path}")
            continue
        changes += install_profile(fighter_path, binding_path, facts, args.write)
    for change in changes:
        print(change)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
