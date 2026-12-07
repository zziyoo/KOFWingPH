"""Add KOF '98 Terry air normals and air CD to the imported fighter/binding data.

Source contract (stage33-dual-engine/chars/terry, State 600/610/630/640/650):
  * startup from AIR element durations before the HitDef window;
  * active frames from `AnimElemTime` HitDef triggers;
  * hitbox geometry from Clsn1 and hurtboxes from Clsn2 of the same AIR entries;
  * landing recovery 5 frames from common State 52/53 with animation 47 (2+3).
The script is idempotent: running it twice leaves the documents unchanged.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

F = lambda n, d=1: {"numerator": n, "denominator": d}


def box(min_x, min_y, max_x, max_y):
    return {"minX": F(min_x), "minY": F(min_y), "maxX": F(max_x), "maxY": F(max_y)}


def span(frames, *boxes):
    return {"frames": frames, "boxes": list(boxes)}


AIR_MOVES = [
    {
        "moveId": "TerryAirLightPunch600",
        "commandId": "AirA",
        "startup": 4, "active": 7,
        "box": (40, 65, 24, 12),
        "damage": (6, 7),
        "reaction": "CrouchingLight",
        "hurt": [span(4, box(-20, 33, 19, 96)),
                 span(7, box(-20, 33, 19, 96), box(8, 45, 39, 84)),
                 span(1, box(-20, 33, 19, 96))],
        "clip": "air_light_punch",
    },
    {
        "moveId": "TerryAirLightKick610",
        "commandId": "AirB",
        "startup": 4, "active": 9,
        "box": (28, 53, 28, 12),
        "damage": (7, 8),
        "reaction": "LightLow",
        "hurt": [span(4, box(-20, 33, 19, 96)),
                 span(9, box(-20, 33, 19, 96), box(0, 41, 39, 80)),
                 span(1, box(-20, 33, 19, 96))],
        "clip": "air_light_kick",
    },
    {
        "moveId": "TerryAirHeavyPunch630",
        "commandId": "AirC",
        "startup": 3, "active": 8,
        "box": (40, 77, 32, 12),
        "damage": (12, 14),
        "reaction": "CrouchingLight",
        "hurt": [span(3, box(-28, 45, 11, 100)),
                 span(2, box(-28, 45, 11, 100), box(-8, 49, 55, 80)),
                 span(2, box(-28, 45, 11, 100), box(-8, 49, 55, 80)),
                 span(2, box(-28, 45, 11, 100), box(-8, 49, 55, 80)),
                 span(2, box(-28, 45, 11, 100), box(-8, 49, 55, 80)),
                 span(1, box(-28, 45, 11, 100))],
        "clip": "air_heavy_punch",
    },
    {
        "moveId": "TerryAirHeavyKick640",
        "commandId": "AirD",
        "startup": 4, "active": 7,
        "box": (40, 49, 36, 12),
        "damage": (15, 17),
        "reaction": "Heavy",
        "hurt": [span(4, box(-20, 33, 19, 96)),
                 span(7, box(-20, 45, 19, 100), box(-8, 41, 63, 80)),
                 span(1, box(-20, 33, 19, 96))],
        "clip": "air_heavy_kick",
    },
    {
        "moveId": "TerryAirBlowback650",
        "commandId": "AirCD",
        "startup": 16, "active": 4,
        "box": (40, 45, 28, 12),
        "damage": (18, 20),
        "reaction": None,
        "height": "Mid",
        "blowback": True,
        "hurt": [span(11, box(-28, 37, 11, 100)),
                 span(5, box(-32, 49, 7, 96)),
                 span(4, box(-32, 33, 7, 96), box(-20, 41, 59, 80)),
                 span(1, box(-28, 37, 11, 100))],
        "clip": "air_blowback",
    },
]

COMMANDS = [
    ("AirA", ["LightPunch"], 4),
    ("AirB", ["LightKick"], 3),
    ("AirC", ["HeavyPunch"], 2),
    ("AirD", ["HeavyKick"], 1),
    ("AirCD", ["HeavyPunch", "HeavyKick"], 9),
]

DODGE_COMMANDS = [
    ("DodgeNeutral", [], 8),
    ("DodgeForward", ["Forward"], 10),
    ("DodgeBack", ["Back"], 10),
]

DODGE_STEPS = [{"frame": f, "x": F(5)} for f in range(8, 25)]

DODGES = [
    ("TerryDodgeForward700", "DodgeForward", DODGE_STEPS, "dodge_forward"),
    ("TerryDodgeForward700N", "DodgeNeutral", DODGE_STEPS, "dodge_forward"),
    ("TerryDodgeBack710", "DodgeBack", [{"frame": s["frame"], "x": F(-5)} for s in DODGE_STEPS],
     "dodge_back"),
]


def attack(move):
    off_f, off_up, half_w, half_h = move["box"]
    normal, counter = move["damage"]
    data = {
        "offsetForward": F(off_f),
        "offsetUp": F(off_up),
        "halfWidth": F(half_w),
        "halfHeight": F(half_h),
        "firstActiveFrame": 0,
        "lastActiveFrame": move["active"] - 1,
        "height": move.get("height", "High"),
        "damage": 0,
        "dynamicDamage": {"normalBase": normal, "counterBase": counter, "useContactDivisor": False},
        "hitstunFrames": 12 if move.get("blowback") else 9,
        "blockstunFrames": 11,
        "groundKnockback": F(9, 2) if move.get("blowback") else F(6),
        "groundKnockbackFriction": F(9, 10),
        "blockKnockback": F(9, 2) if move.get("blowback") else F(4),
        "launchVelocityX": F(0),
        "launchVelocityY": F(0),
        "groundHitReaction": move["reaction"],
        "hitstopFrames": 13,
        "hitstopByOutcome": {
            "block": {"attackerFrames": 11, "defenderFrames": 11},
            "hit": {"attackerFrames": 11, "defenderFrames": 13},
        },
        "contactOnEdge": True,
        "knockdownFrames": 17 if move.get("blowback") else 0,
        "wakeupFrames": 25 if move.get("blowback") else 0,
    }
    if move.get("blowback"):
        data.update({
            "launchOnAirborneOnly": False,
            "launchVelocityX": F(9, 2),
            "launchVelocityY": F(13, 2),
            "respectsAirFollowupRestriction": True,
        })
    return data


def add_commands(fighter):
    existing = {c["commandId"] for c in fighter["commands"]}
    for command_id, buttons, priority in COMMANDS:
        if command_id in existing:
            continue
        fighter["commands"].append({
            "commandId": command_id,
            "directions": [],
            "buttons": buttons,
            "maxSequenceFrames": 1,
            "buttonToleranceFrames": 0,
            "priority": priority,
            "bufferLifetimeFrames": 2,
            "chargeHoldFrames": 0,
            "chargeReleaseToleranceFrames": 0,
        })


def add_moves(fighter):
    existing = {m["moveId"] for m in fighter["moves"]}
    for move in AIR_MOVES:
        if move["moveId"] in existing:
            continue
        fighter["moves"].append({
            "moveId": move["moveId"],
            "commandId": move["commandId"],
            "startupFrames": move["startup"],
            "activeFrames": move["active"],
            "recoveryFrames": 1,
            "allowedFrom": "Airborne",
            "attacks": [attack(move)],
            "hurtboxTimeline": move["hurt"],
        })


def add_dodges(fighter):
    existing = {c["commandId"] for c in fighter["commands"]}
    for command_id, directions, priority in DODGE_COMMANDS:
        if command_id in existing:
            continue
        fighter["commands"].append({
            "commandId": command_id,
            "directions": directions,
            "buttons": ["LightPunch", "LightKick"],
            "maxSequenceFrames": 1,
            "buttonToleranceFrames": 0,
            "priority": priority,
            "bufferLifetimeFrames": 2,
            "chargeHoldFrames": 0,
            "chargeReleaseToleranceFrames": 0,
            "matchHeldDirection": directions != [],
        })
    existing = {m["moveId"] for m in fighter["moves"]}
    for move_id, command_id, steps, _ in DODGES:
        if move_id in existing:
            # State 700/710 keep PlayerPush off from AnimElemTime(1) until the state exits.
            next(m for m in fighter["moves"] if m["moveId"] == move_id)["playerPushOffFromFrame"] = 1
            continue
        fighter["moves"].append({
            "moveId": move_id,
            "commandId": command_id,
            "startupFrames": 8,
            "activeFrames": 17,
            "recoveryFrames": 8,
            "allowedFrom": "GroundIdle",
            # 原版 State 700/710：移动 17 帧、5 单位/帧；投技不受 NotHitBy 保护。
            "invulnerableFrames": 25,
            "playerPushOffFromFrame": 1,
            "positionSteps": steps,
            "attacks": [],
        })


def add_binding(binding):
    binding.setdefault("clips", {})["landing"] = {"action": 47, "loop": False}
    binding["clips"]["dodge_forward"] = {"action": 700, "clock": "move", "loop": False}
    binding["clips"]["dodge_back"] = {"action": 710, "clock": "move", "loop": False}
    for move in AIR_MOVES:
        binding["clips"][move["clip"]] = {
            "action": int(move["moveId"][-3:]),
            "clock": "move",
            "loop": False,
        }
        binding.setdefault("moves", {})[move["moveId"]] = {
            "Startup": move["clip"],
            "Active": move["clip"],
            "Recovery": move["clip"],
        }
    for move_id, _, _, clip in DODGES:
        binding["moves"][move_id] = {"Startup": clip, "Active": clip, "Recovery": clip}
    binding.setdefault("states", {})["Landing"] = "landing"
    # Air attack clips resolve by moveId; a state-level jump override would hide them.
    binding["states"].pop("AirAttack", None)


def update_character(fighter_path: Path, binding_path: Path) -> bool:
    fighter = json.loads(fighter_path.read_text(encoding="utf-8"))
    before = json.dumps(fighter, sort_keys=True)
    add_commands(fighter)
    add_moves(fighter)
    add_dodges(fighter)
    changed = json.dumps(fighter, sort_keys=True) != before
    if changed:
        fighter_path.write_text(json.dumps(fighter, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    binding = json.loads(binding_path.read_text(encoding="utf-8"))
    before = json.dumps(binding, sort_keys=True)
    add_binding(binding)
    if json.dumps(binding, sort_keys=True) != before:
        binding_path.write_text(json.dumps(binding, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        changed = True
    return changed


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--characters", type=Path, default=ROOT / "data" / "characters")
    args = parser.parse_args()
    for folder, fighter in [("terry98-stage32-default", "default.fighter.json"),
                            ("terry98-stage33-mode2", "mode2.fighter.json")]:
        changed = update_character(args.characters / folder / fighter, args.characters / folder / "binding.json")
        print(folder, "updated" if changed else "unchanged")


if __name__ == "__main__":
    main()
