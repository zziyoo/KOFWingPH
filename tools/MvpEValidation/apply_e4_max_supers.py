"""Apply E4 MAX super (State 3050 MAX Power Geyser) to the game Terry profiles.

Original facts verified read-only before patching (Terry-H.cns / Terry.cmd / Terry.air):

* `[Statedef 3050]`: `poweradd = -1000`; at `time = 0` a `PowerAdd -2000` fires only
  while `var(40) = 0`, then `varset var(40) = 0`.  Entry gate in Terry.cmd is
  `power >= 3000 && var(40) = 0` or `power >= 1000 && var(40) > 0`, so the SDM costs
  3000 outside MAX and 1000 during MAX, consuming the MAX timer either way.
* NotHitBy SCA while `AnimElemTime(1) >= 0 && AnimElemTime(7) < 0`; SuperPause
  `time = 28, movetime = 28`; `facep2 = 1`.
* Helpers in State 3060 (anim 3020): AnimElem 7 id 3000 pos 16,0; AnimElem 15 id 3000
  pos 80,0; AnimElem 25 id 3001 pos 144,0 (default `var(10) = 0` branch).
* Helper HitDefs: damage base `ifelse(Root,var(6),32,21)` (MAX branch = 32),
  pausetime `0,13`, helper 3000 air velocity `-4.5,-6.5` yaccel `.45`,
  helper 3001 air velocity `-6,-9` yaccel `.5`.
* Terry.air Action 3050: 28 elements, 145 ticks, AnimElem 7/15/25 start at ticks
  43/64/89, no Clsn1 (damage only from helpers).  Action 3020: 24 ticks,
  Clsn1 ages 2/3/4..10 rise to y 40/96/136.

MAX-only variants of the ordinary super commands (Terry.cmd 608-634) let the player
spend the 1000 remaining MAX power with the normal QCFx2+button inputs; those bind the
same state through `requiresMaxMode`.

Usage:
  python tools/MvpEValidation/apply_e4_max_supers.py [--write]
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

MOVE_ID = "TerryMaxPowerGeyser3050"
VARIANT_MOVES = (
    ("TerryMaxPowerGeyser3050Weak", "PowerGeyserWeak", "LightPunch"),
    ("TerryMaxPowerGeyser3050Strong", "PowerGeyserStrong", "HeavyPunch"),
)
PROJECTILES = (
    # (type id, spawn active frame, forward offset, launch x, launch y, gravity)
    ("TerryMaxGeyser3000A", 0, 16, (9, 2), (13, 2), (9, 20)),
    ("TerryMaxGeyser3000B", 21, 80, (9, 2), (13, 2), (9, 20)),
    ("TerryMaxGeyser3001", 46, 144, (6, 1), (9, 1), (1, 2)),
)
CLIP_STATE = "state3050"


def frac(numerator: int, denominator: int = 1) -> dict:
    return {"numerator": numerator, "denominator": denominator}


def decode_cp932(path: Path) -> list[str]:
    return [line.rstrip("\r") for line in path.read_bytes().decode("cp932").splitlines()]


def action(lines: list[str], number: int) -> tuple[list[int], list[tuple[int, tuple[int, int, int, int]]]]:
    begin = next(i for i, line in enumerate(lines) if re.match(rf"^\s*\[Begin Action {number}\]", line, re.I))
    durations: list[int] = []
    boxes: list[tuple[int, tuple[int, int, int, int]]] = []
    current = -1
    pending = None
    for line in lines[begin + 1:]:
        if re.match(r"^\s*\[Begin Action", line, re.I):
            break
        match = re.match(r"^\s*[-\d]+\s*,\s*[-\d]+\s*,\s*[-\d]+\s*,\s*[-\d]+\s*,\s*(\d+)", line)
        if match:
            current += 1
            durations.append(int(match.group(1)))
            if pending is not None:
                boxes.append((current, pending))
                pending = None
            continue
        box = re.match(r"^\s*Clsn1\[0\]\s*=\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)", line)
        if box:
            pending = tuple(int(box.group(i)) for i in range(1, 5))
    return durations, boxes


def statedef_block(cns: list[str], state: int) -> str:
    start = next(i for i, line in enumerate(cns) if line.strip().lower() == f"[statedef {state}]")
    end = next(i for i in range(start + 1, len(cns)) if re.match(r"^\s*\[statedef", cns[i], re.I))
    return "\n".join(cns[start:end])


def verify_original() -> dict:
    cmd = "\n".join(decode_cp932(SOURCE / "Terry.cmd"))
    cns = decode_cp932(SOURCE / "Terry-H.cns")
    air = decode_cp932(SOURCE / "Terry.air")

    assert 'command = ~D, B, F, x+y' in cmd
    assert re.search(r'name = "MAXパワーゲイザー"\s*\n\s*command = ~D, B, F, x\+y\s*\n\s*time = 21', cmd)
    assert 'power >= 3000 && var(40) = 0' in cmd
    assert 'power >= 1000 && var(40) > 0' in cmd
    assert "value = 3050" in cmd

    block = statedef_block(cns, 3050)
    assert re.search(r"poweradd\s*=\s*-1000", block, re.I)
    assert re.search(r"type\s*=\s*PowerAdd", block, re.I)
    assert re.search(r"value\s*=\s*-2000", block, re.I)
    assert re.search(r"trigger1\s*=\s*var\(40\)\s*=\s*0", block, re.I)
    assert re.search(r"v\s*=\s*40\s*\n\s*value\s*=\s*0", block, re.I)
    assert re.search(r"AnimElemTime\(7\)\s*<\s*0", block, re.I)
    assert re.search(r"type\s*=\s*SuperPause", block, re.I)
    assert re.search(r"\btime\s*=\s*28\b", block, re.I)
    assert re.search(r"\bmovetime\s*=\s*28\b", block, re.I)
    helper_map = {}
    for chunk in re.split(r"\n(?=\[State )", block):
        if not re.search(r"type\s*=\s*Helper", chunk, re.I) or not re.search(r"stateno\s*=\s*3060", chunk, re.I):
            continue
        pid = int(re.search(r"\bid\s*=\s*(\d+)", chunk, re.I).group(1))
        pos = int(re.search(r"\bpos\s*=\s*(-?\d+)\s*,", chunk, re.I).group(1))
        for elem in re.findall(r"AnimElem\s*=\s*(\d+)", chunk, re.I):
            helper_map[(int(elem), pid)] = pos
    assert helper_map.get((7, 3000)) == 16, helper_map
    assert helper_map.get((15, 3000)) == 80, helper_map
    assert helper_map.get((23, 3001)) == 144, helper_map

    helper = statedef_block(cns, 3060)
    assert re.search(r"anim\s*=\s*3020", helper, re.I)
    assert re.search(r"damage\s*=\s*floor\(\(\(ifelse\(root,var\(6\),32,21\)", helper, re.I)
    assert re.search(r"pausetime\s*=\s*0\s*,\s*13", helper, re.I)
    assert re.search(r"air\.velocity\s*=\s*-4\.5-ifelse\(Root,var\(40\),0\.5,0\),-6\.5", helper, re.I)
    assert re.search(r"air\.velocity\s*=\s*-6-ifelse\(Root,var\(40\),0\.5,0\),-9", helper, re.I)
    assert re.search(r"yaccel\s*=\s*\.45", helper, re.I)
    assert re.search(r"yaccel\s*=\s*\.5", helper, re.I)

    durations, _ = action(air, 3050)
    starts = [sum(durations[:i]) for i in range(len(durations))]
    assert len(durations) == 28 and sum(durations) == 145, (len(durations), sum(durations))
    assert (starts[6], starts[14], starts[24]) == (43, 64, 89), (starts[6], starts[14], starts[24])

    geyser_durations, geyser_boxes = action(air, 3020)
    assert geyser_durations == [1] * 9 + [2] * 6 + [3], geyser_durations
    assert sum(geyser_durations) == 24
    boxes = dict(geyser_boxes)
    assert boxes[2] == (28, -40, 107, -1) and boxes[3] == (28, -96, 99, -1) and boxes[4] == (28, -136, 99, -1)

    return {
        "total": sum(durations),
        "elem7": starts[6], "elem15": starts[14], "elem25": starts[24],
        "elem25_index": 24,
    }


def build_hit(template: dict, launch: tuple[tuple[int, int], tuple[int, int]]) -> dict:
    hit = copy.deepcopy(template)
    for key in ("hitstopByOutcome", "contactOnEdge", "counterDamage", "contactGroup", "dynamicDamage"):
        hit.pop(key, None)
    hit.update({
        "offsetForward": frac(16),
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
        "launchVelocityX": frac(*launch[0]),
        "launchVelocityY": frac(*launch[1]),
        "knockdownFrames": 20,
        "wakeupFrames": 25,
        "hitstopFrames": 13,
        "getPowerHit": 0,
        "getPowerGuard": 0,
        "givePowerHit": 15,
        "givePowerGuard": 15,
    })
    return hit


def build_projectile(template: dict, type_id: str, spawn_frame: int, offset: int,
                     launch: tuple[tuple[int, int], tuple[int, int]],
                     gravity: tuple[int, int]) -> dict:
    top = copy.deepcopy(template)
    top["projectileTypeId"] = type_id
    top["speedX"] = frac(0)
    top["speedY"] = frac(0)
    top["lifetimeFrames"] = 24
    top["maxAlive"] = 1
    top["spawnAtActiveFrame"] = spawn_frame
    top["edgeBound"] = None
    top["hit"] = build_hit(template["hit"], launch)
    top["hit"]["offsetForward"] = frac(offset)
    seg = build_hit(template["hit"], launch)
    seg["offsetForward"] = frac(offset)
    seg["hitstopByOutcome"] = {
        "hit": {"attackerFrames": 0, "defenderFrames": 13},
        "block": {"attackerFrames": 0, "defenderFrames": 11},
    }
    top["timeline"] = {
        "movementFrames": 24,
        "hitSpans": [
            {
                "firstFrame": 2, "lastFrame": 2,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(107), "maxY": frac(40)},
                "hit": copy.deepcopy(seg), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 32, "counterBase": 32, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(*gravity),
            },
            {
                "firstFrame": 3, "lastFrame": 3,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(99), "maxY": frac(96)},
                "hit": copy.deepcopy(seg), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 32, "counterBase": 32, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(*gravity),
            },
            {
                "firstFrame": 4, "lastFrame": 10,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(99), "maxY": frac(136)},
                "hit": copy.deepcopy(seg), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 32, "counterBase": 32, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(*gravity),
            },
        ],
        "requestPauseOnHit": False,
        "guardThreatFrames": 13,
        "contactOnSpawnFrame": False,
        "removeAfterFirstContact": False,
        "projectileClash": False,
        "latchesDynamicDamageAtSpawn": False,
        "respectsAirFollowupRestriction": False,
    }
    return top


def build_move(move_id: str, command_id: str, facts: dict, projectiles: list[dict],
               requires_max: bool) -> dict:
    return {
        "moveId": move_id,
        "commandId": command_id,
        "startupFrames": facts["elem7"],
        "activeFrames": facts["total"] - facts["elem7"] - 1,
        "recoveryFrames": 1,
        "allowedFrom": "GroundIdle",
        "minimumStartDistance": None,
        "maximumStartBodyDistance": None,
        "guardThreatFrames": None,
        "hurtboxTimeline": None,
        "positionSteps": None,
        "returnsToCrouch": False,
        "walkOnCrouchRecovery": False,
        "faceOpponentOnStart": True,
        "deferCrouchOnNaturalExit": False,
        "airMotion": None,
        "invulnerableFrames": 0,
        "playerPushOffFromFrame": -1,
        "reversals": None,
        "contactResetTicks": None,
        "attacks": [],
        "cancels": [],
        "reservedCancels": None,
        "throws": [],
        "projectiles": projectiles,
        "requiresNoActiveProjectiles": False,
        "guardCancel": None,
        "powerCost": 1000 if requires_max else 3000,
        "powerCostFrame": 0,
        "powerCostInMaxMode": 1000,
        "clearsMaxMode": True,
        "requiresMaxMode": requires_max,
        "requiresNoMaxMode": False,
        "superPause": {"time": 28, "movetime": 28},
        "invulnerabilityWindows": [
            {"firstFrame": 0, "lastFrame": facts["elem7"] - 1, "immunity": "All"},
        ],
    }


def install_profile(fighter_path: Path, binding_path: Path, facts: dict, write: bool) -> list[str]:
    changes: list[str] = []
    data = json.loads(fighter_path.read_text(encoding="utf-8-sig"))
    commands = data.setdefault("commands", [])
    moves = data.setdefault("moves", [])

    template_move = next((m for m in moves if m.get("projectiles")), None)
    assert template_move is not None, "PowerWave projectile template missing"
    template = template_move["projectiles"][0]

    desired_command = {
        "commandId": "MaxPowerGeyser",
        "directions": ["Down", "Back", "Forward"],
        "buttons": ["LightPunch", "HeavyPunch"],
        "maxSequenceFrames": 21,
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
    index = next((i for i, c in enumerate(commands) if c.get("commandId") == "MaxPowerGeyser"), None)
    if index is None:
        commands.append(desired_command)
        changes.append(f"{fighter_path.name}: command MaxPowerGeyser")
    elif commands[index] != desired_command:
        commands[index] = desired_command
        changes.append(f"{fighter_path.name}: refresh command MaxPowerGeyser")

    projectiles = [build_projectile(template, type_id, spawn, offset, launch, gravity)
                   for type_id, spawn, offset, launch, gravity in
                   [(P[0], P[1], P[2], (P[3], P[4]), P[5]) for P in PROJECTILES]]

    desired_moves = [
        (MOVE_ID, "MaxPowerGeyser", False),
        *[(move_id, command_id, True) for move_id, command_id, _ in VARIANT_MOVES],
    ]
    for move_id, command_id, requires_max in desired_moves:
        desired = build_move(move_id, command_id, facts, copy.deepcopy(projectiles), requires_max)
        index = next((i for i, m in enumerate(moves) if m.get("moveId") == move_id), None)
        if index is None:
            moves.append(desired)
            changes.append(f"{fighter_path.name}: move {move_id}")
        elif moves[index] != desired:
            moves[index] = desired
            changes.append(f"{fighter_path.name}: refresh move {move_id}")

    binding = json.loads(binding_path.read_text(encoding="utf-8-sig"))
    clips = binding.setdefault("clips", {})
    move_bindings = binding.setdefault("moves", {})
    if CLIP_STATE not in clips:
        clips[CLIP_STATE] = {"action": 3050, "loop": False}
        changes.append(f"{binding_path.name}: clip {CLIP_STATE} -> action 3050")
    for type_id, *_ in PROJECTILES:
        clip = f"projectile_{type_id}"
        if clip not in clips:
            clips[clip] = {"action": 3020, "loop": False}
            changes.append(f"{binding_path.name}: clip {clip} -> action 3020")
    for move_id, *_ in desired_moves:
        if move_id not in move_bindings:
            move_bindings[move_id] = {"Startup": CLIP_STATE, "Active": CLIP_STATE, "Recovery": CLIP_STATE}
            changes.append(f"{binding_path.name}: move {move_id}")

    if write and changes:
        fighter_path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
        binding_path.write_text(json.dumps(binding, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()

    facts = verify_original()
    print(f"original: state3050 total={facts['total']} helpers at {facts['elem7']}/"
          f"{facts['elem15']}/{facts['elem25']} (16/80/144)")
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
