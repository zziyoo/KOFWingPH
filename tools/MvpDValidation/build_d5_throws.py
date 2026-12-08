"""Build the MVP-D throw candidate from the frozen Stage 33 profile.

The only gameplay changes are the data-driven Terry 800/805 throws:
- close Back/Forward + HeavyPunch / HeavyKick commands with body-distance reservation
- one-tick move entry, then an authoritative ThrowTimeline (capture, bind, damage, tech, release)
- presentation clips from the original actions 800/810/815/820/825

No fixed damage is embedded: the timeline stores the original base (20/18), which is
evaluated with the character's damage script and multipliers at the measured damage tick.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import shutil
from pathlib import Path

THROW_PUNCH_COMMAND = "HeavyPunchThrow800"
THROW_KICK_COMMAND = "HeavyKickThrow805"
THROW_PUNCH_MOVE = "TerryHeavyPunchThrow800"
THROW_KICK_MOVE = "TerryHeavyKickThrow805"


def fraction(numerator: int, denominator: int = 1) -> dict:
    return {"denominator": denominator, "numerator": numerator}


def throw_command(command_id: str, button: str) -> dict:
    return {
        "bufferLifetimeFrames": 0,
        "bufferPolicy": {
            "helperHeldDecay": 1,
            "helperReleasedDecay": 1,
            "helperRunsDuringGlobalPause": True,
            "helperTicks": 3,
            "preserveDuringHitPause": True,
        },
        "buttonToleranceFrames": 0,
        "buttons": [button],
        "chargeHoldFrames": 0,
        "chargeReleaseToleranceFrames": 0,
        "commandId": command_id,
        "directions": ["Back", "Forward"],
        "groundReservationTarget": {
            "maximumBodyDistance": fraction(11),
            "requiresGroundedNonHitstun": True,
        },
        "maxSequenceFrames": 1,
        "priority": 5,
        "reserveGroundInput": True,
    }


def bind(first: int, last: int, x: int, y: int = 0) -> dict:
    return {
        "firstTick": first,
        "lastTick": last,
        "offsetX": fraction(x),
        "offsetY": fraction(y),
    }


def timeline_800() -> dict:
    return {
        "captureTicks": 28,
        "techWindowTicks": 9,
        "targetCaptureClip": "state815",
        "targetReleaseClip": "launch_Bounce",
        "attackerHoldClip": "state810",
        "techAttackerRecoveryFrames": 43,
        "binds": [bind(0, 3, 35), bind(4, 27, 36)],
        "damageEvents": [
            {
                "tick": 22,
                "damage": {
                    "normalBase": 20,
                    "counterBase": 20,
                    "useContactDivisor": False,
                    "useVariance": True,
                },
            }
        ],
        "attackerSteps": [],
        "release": {
            "velocityX": fraction(9, 2),
            "velocityY": fraction(13, 2),
            "gravity": fraction(1, 2),
            "knockdownFrames": 28,
            "wakeupFrames": 26,
        },
    }


def timeline_805() -> dict:
    return {
        "captureTicks": 48,
        "techWindowTicks": 9,
        "targetCaptureClip": "state825",
        "targetReleaseClip": "launch_Bounce",
        "attackerHoldClip": "state820",
        "techAttackerRecoveryFrames": 43,
        "binds": [
            bind(0, 3, 40),
            bind(4, 13, 52, 68),
            bind(14, 20, 36, 72),
            bind(21, 26, -8, 112),
            bind(27, 32, -40, 84),
            bind(33, 47, -112, 0),
        ],
        "damageEvents": [
            {
                "tick": 33,
                "damage": {
                    "normalBase": 18,
                    "counterBase": 18,
                    "useContactDivisor": False,
                    "useVariance": True,
                },
            }
        ],
        "attackerSteps": [
            {"tick": 48, "deltaX": fraction(-16)},
            {"tick": 54, "deltaX": fraction(-16)},
            {"tick": 58, "deltaX": fraction(-16)},
            {"tick": 61, "deltaX": fraction(-16)},
        ],
        "release": {
            "velocityX": fraction(9, 2),
            "velocityY": fraction(221, 40),
            "gravity": fraction(1, 2),
            "knockdownFrames": 26,
            "wakeupFrames": 27,
        },
    }


def throw_move(move_id: str, command_id: str, recovery: int, timeline: dict) -> dict:
    return {
        "moveId": move_id,
        "commandId": command_id,
        "startupFrames": 1,
        "activeFrames": 1,
        "recoveryFrames": recovery,
        "allowedFrom": "Standing",
        "maximumStartBodyDistance": fraction(11),
        "attacks": [],
        "cancels": [],
        "projectiles": [],
        "throws": [
            {
                "throwId": move_id + "Grab",
                "range": fraction(42),
                "firstActiveFrame": 0,
                "lastActiveFrame": 0,
                "damage": 0,
                "knockdownFrames": 12,
                "wakeupFrames": 8,
                "pushDistance": fraction(0),
                "hitstopFrames": 0,
                "targetStates": "Standing,Attacking",
                "techable": False,
                "timeline": timeline,
            }
        ],
    }


def patch_fighter(profile: Path) -> None:
    path = profile / "default.fighter.json"
    data = json.loads(path.read_text(encoding="utf-8"))
    commands = [c for c in data["commands"] if c.get("commandId") != "ReservedHeavyKickThrow"]
    insert_at = len(commands)
    for index, command in enumerate(commands):
        if command.get("commandId") == "ReservedGroundRecovery":
            insert_at = index + 1
            break
    commands[insert_at:insert_at] = [
        throw_command(THROW_PUNCH_COMMAND, "HeavyPunch"),
        throw_command(THROW_KICK_COMMAND, "HeavyKick"),
    ]
    data["commands"] = commands

    data["moves"] = [m for m in data["moves"]
                     if m.get("moveId") not in (THROW_PUNCH_MOVE, THROW_KICK_MOVE)]
    data["moves"].append(throw_move(THROW_PUNCH_MOVE, THROW_PUNCH_COMMAND, 56, timeline_800()))
    data["moves"].append(throw_move(THROW_KICK_MOVE, THROW_KICK_COMMAND, 64, timeline_805()))
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    mode2 = profile / "mode2.fighter.json"
    if mode2.exists():
        data2 = json.loads(mode2.read_text(encoding="utf-8"))
        # Mode 2 inherits the same throws; only load-time constants differ.
        data2["commands"] = commands
        data2["moves"] = [m for m in data2["moves"]
                          if m.get("moveId") not in (THROW_PUNCH_MOVE, THROW_KICK_MOVE)]
        data2["moves"].append(throw_move(THROW_PUNCH_MOVE, THROW_PUNCH_COMMAND, 56, timeline_800()))
        data2["moves"].append(throw_move(THROW_KICK_MOVE, THROW_KICK_COMMAND, 64, timeline_805()))
        mode2.write_text(json.dumps(data2, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def patch_binding(profile: Path) -> None:
    path = profile / "default.binding.json"
    data = json.loads(path.read_text(encoding="utf-8"))
    for name, action in (("state800", 800), ("state810", 810),
                         ("state815", 815), ("state820", 820), ("state825", 825)):
        data["clips"][name] = {"action": action, "clock": "phase", "loop": False}
    data["moves"][THROW_PUNCH_MOVE] = {
        "Startup": "state800", "Active": "state800", "Recovery": "state800"}
    data["moves"][THROW_KICK_MOVE] = {
        "Startup": "state800", "Active": "state800", "Recovery": "state800"}
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    mode2 = profile / "mode2.binding.json"
    if mode2.exists():
        data2 = json.loads(mode2.read_text(encoding="utf-8"))
        data2["clips"].update({k: v for k, v in data["clips"].items() if k.startswith("state8")})
        data2["moves"][THROW_PUNCH_MOVE] = data["moves"][THROW_PUNCH_MOVE]
        data2["moves"][THROW_KICK_MOVE] = data["moves"][THROW_KICK_MOVE]
        mode2.write_text(json.dumps(data2, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--parent", default="data/imported-characters/terry98-stage33-wave-r1")
    parser.add_argument("--output", default="data/imported-characters/terry98-mvp-d-throws-r1")
    args = parser.parse_args()

    parent = Path(args.parent)
    output = Path(args.output)
    if output.exists():
        shutil.rmtree(output)
    shutil.copytree(parent, output)

    patch_fighter(output)
    patch_binding(output)

    source = {
        "parentDirectory": parent.name,
        "parentSha256": {
            name: sha256(parent / name)
            for name in ("default.binding.json", "default.fighter.json",
                         "mode2.binding.json", "mode2.fighter.json")
        },
        "mode": "mvp-d-throws",
        "nativeEvidence": "docs/mvp-d/d5_throw800_native.json",
        "throwNative": {
            "punch800": {
                "entry": "F/B + HeavyPunch, p2bodydist X <= 11, target grounded non-hitstun",
                "states": "800 -> 810 (victim 815) -> 816 -> 5100 -> 5101 -> 5110 -> 5120",
                "damageTick": 22,
                "base": 20,
                "observedDamage": 142,
                "releaseTick": 28,
                "tech": "victim time < 9 with direction + HeavyPunch/HeavyKick",
            },
            "kick805": {
                "entry": "F/B + HeavyKick, p2bodydist X <= 11, target grounded non-hitstun",
                "states": "805 -> 820 (victim 825) -> 826 -> 5690 -> 5691 -> 5692 -> 5693",
                "damageTick": 33,
                "base": 18,
                "observedDamage": 119,
                "releaseTick": 48,
                "tech": "victim time < 9 with direction + HeavyPunch/HeavyKick",
            },
        },
    }
    (output / "source.json").write_text(json.dumps(source, ensure_ascii=False, indent=2) + "\n",
                                        encoding="utf-8")
    print(output)


if __name__ == "__main__":
    main()
