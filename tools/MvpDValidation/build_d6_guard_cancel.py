"""Add guard-cancel AB/CD entries to an existing runtime Terry profile.

Original evidence (Terry.cmd/Terry.cns, fixed 5dac5caf):
- forward/back guard cancel: states 700/710, command recovery + held direction,
  only from 150/152 after HitShakeOver, power >= 1000.
- guard cancel blowback: state 255, command blowback, only from 150/152 after HitShakeOver,
  power >= 1000.
- states 700/710/255 each PowerAdd -1000 at the first animation element; the entry check
  does not spend meter and the action spends it exactly once.
"""

from __future__ import annotations

import argparse
import copy
import json
from pathlib import Path

FORWARD = "TerryGuardCancelForward700"
BACK = "TerryGuardCancelBack710"
BLOWBACK = "TerryGuardCancelBlowback255"
COST = 1000
MIN_TICKS = 1
FORWARD_COMMAND = "DodgeForward"
BACK_COMMAND = "DodgeBack"
BLOWBACK_COMMAND = "GroundBlowback"


def _fraction(numerator: int, denominator: int = 1) -> dict:
    return {"denominator": denominator, "numerator": numerator}


def _base_move(move_id: str, command: str, startup: int, active: int, recovery: int) -> dict:
    return {
        "moveId": move_id,
        "commandId": command,
        "startupFrames": startup,
        "activeFrames": active,
        "recoveryFrames": recovery,
        "allowedFrom": "Standing",
        "attacks": [],
        "cancels": [],
        "reservedCancels": [],
        "projectiles": [],
        "throws": [],
        "guardCancel": {
            "commandId": command,
            "powerCost": COST,
            "minimumBlockstunTicks": MIN_TICKS,
        },
    }


def _dodge(move_id: str, command: str) -> dict:
    move = _base_move(move_id, command, 8, 17, 10)
    move["maximumStartBodyDistance"] = _fraction(300)
    move["invulnerableFrames"] = 0
    move["playerPushOffFromFrame"] = 1
    return move


def _blowback() -> dict:
    move = _base_move(BLOWBACK, BLOWBACK_COMMAND, 16, 12, 11)
    move["maximumStartBodyDistance"] = _fraction(300)
    attack = {
        "offsetForward": _fraction(63, 2),
        "offsetUp": _fraction(121, 2),
        "halfWidth": _fraction(63, 2),
        "halfHeight": _fraction(31, 2),
        "firstActiveFrame": 0,
        "lastActiveFrame": 11,
        "height": "Mid",
        "damage": 0,
        "dynamicDamage": {"normalBase": 7, "counterBase": 8, "useContactDivisor": False},
        "hitstunFrames": 21,
        "blockstunFrames": 22,
        "groundKnockback": _fraction(0),
        "groundKnockbackFriction": _fraction(63, 40),
        "blockKnockback": _fraction(21, 2),
        "launchVelocityX": _fraction(9, 2),
        "launchVelocityY": _fraction(13, 2),
        "launchGravity": _fraction(1, 2),
        "knockdownFrames": 17,
        "wakeupFrames": 25,
        "hitstopFrames": 13,
        "hitstopByOutcome": {
            "hit": {"attackerFrames": 11, "defenderFrames": 13},
            "block": {"attackerFrames": 11, "defenderFrames": 11},
        },
    }
    move["attacks"] = [attack]
    return move


def _command(command_id: str, directions: list[str], priority: int) -> dict:
    return {
        "commandId": command_id,
        "directions": directions,
        "buttons": ["LightPunch", "LightKick"] if "Forward" in directions or "Back" in directions
        else ["HeavyPunch", "HeavyKick"],
        "maxSequenceFrames": 1,
        "buttonToleranceFrames": 0,
        "priority": priority,
        "bufferLifetimeFrames": 2,
        "chargeHoldFrames": 0,
        "chargeReleaseToleranceFrames": 0,
    }


def patch(path: Path) -> None:
    data = json.loads(path.read_text(encoding="utf-8"))
    data["commands"] = [c for c in data["commands"]
                        if c.get("commandId") not in ("GuardCancelForward", "GuardCancelBack", "GuardCancelBlowback")]
    for move_id in (FORWARD, BACK, BLOWBACK):
        data["moves"] = [m for m in data["moves"] if m.get("moveId") != move_id]
    additions = [(_dodge(FORWARD, FORWARD_COMMAND), "TerryDodgeForward700"),
                 (_dodge(BACK, BACK_COMMAND), "TerryDodgeBack710"),
                 (_blowback(), "TerryGroundBlowback250")]
    for move, sibling in additions:
        index = next((i for i, m in enumerate(data["moves"]) if m.get("moveId") == sibling), len(data["moves"]))
        data["moves"].insert(index, move)
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def patch_binding(path: Path) -> None:
    data = json.loads(path.read_text(encoding="utf-8"))
    data["clips"]["state255"] = {"action": 255, "clock": "move", "loop": False}
    data["clips"]["guard_dodge_forward"] = {"action": 701, "clock": "move", "loop": False}
    data["clips"]["guard_dodge_back"] = {"action": 711, "clock": "move", "loop": False}
    data["moves"][FORWARD] = {"Startup": "guard_dodge_forward", "Active": "guard_dodge_forward",
                              "Recovery": "guard_dodge_forward"}
    data["moves"][BACK] = {"Startup": "guard_dodge_back", "Active": "guard_dodge_back",
                           "Recovery": "guard_dodge_back"}
    data["moves"][BLOWBACK] = {"Startup": "state255", "Active": "state255", "Recovery": "state255"}
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--target", required=True)
    parser.add_argument("--fighter", default="default.fighter.json")
    parser.add_argument("--binding", default="binding.json")
    args = parser.parse_args()
    target = Path(args.target)
    patch(target / args.fighter)
    patch_binding(target / args.binding)
    print(target)


if __name__ == "__main__":
    main()
