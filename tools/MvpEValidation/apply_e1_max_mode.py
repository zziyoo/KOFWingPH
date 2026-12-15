"""Apply E1 MAX activation (State 750) to the game Terry profiles.

The pinned original is read-only; values are verified before patching:

* Terry.cmd : command "MAX発動" = x+a+y and c; entry 750 requires
  power >= 1000, var(40) = 0, statetype != A, var(9) = 0.
* Terry.cns : State 750 (anim 750) applies PowerAdd -1000 and var(40) = 1200
  on AnimElem = 3.
* Terry.air : Action 750 lasts 4/2/14/3/4 ticks, so the third element starts
  at effective move tick 6 and the move is 27 ticks long.

Only the local game profiles under data/characters are patched (ignored by Git).
The frozen stage32/stage33 reference profiles are never modified.

Usage:
  python tools/MvpEValidation/apply_e1_max_mode.py [--write]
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

MOVE_ID = "TerryMaxActivate750"
COMMAND_ID = "MaxActivate"

# The player-facing v2 schema supplies the shared cut-in default. Keep historical v1 untouched.
PLAYER_FIGHTER_SCHEMA_VERSION = 2
# AIR 7000 still contains eleven single ticks and a two-tick final sprite.
ACTIVATION_EFFECT_SOURCE_FRAMES = 13


def upgrade_player_schema(fighter: dict) -> bool:
    if fighter.get("schemaVersion") != 1:
        return False
    fighter["schemaVersion"] = PLAYER_FIGHTER_SCHEMA_VERSION
    # Only the two formal Terry configurations had an old explicit five-tick default.
    # A v2 authoring override (including zero) is never stripped.
    for move in fighter.get("moves", []):
        if move.get("moveId") == MOVE_ID and move.get("maxMode", {}).get("activationEffectFrames") == 5:
            del move["maxMode"]["activationEffectFrames"]
    return True


def decode_cp932(path: Path) -> list[str]:
    return [line.rstrip("\r") for line in path.read_bytes().decode("cp932").splitlines()]


def verify_original() -> tuple[int, int, int]:
    cmd = decode_cp932(SOURCE / "Terry.cmd")
    cns = decode_cp932(SOURCE / "Terry.cns")
    air = decode_cp932(SOURCE / "Terry.air")

    commands = []
    for index, line in enumerate(cmd):
        if line.strip().lower() != "[command]":
            continue
        block: list[str] = []
        for follow in cmd[index + 1:index + 6]:
            if follow.strip().lower() == "[command]":
                break
            block.append(follow)
        text = "\n".join(block)
        if 'name = "MAX発動"' in text:
            commands.append(text)
    assert any("command = x+a+y" in block for block in commands), commands
    assert any("command = c" in block for block in commands), commands

    entry = "\n".join(cmd)
    assert "value = 750" in entry
    assert "power >= 1000 && var(40) = 0" in entry, "MAX gate changed"
    assert "statetype != A" in entry
    assert "var(9) = 0" in entry

    state_start = next(i for i, line in enumerate(cns) if line.strip().lower() == "[statedef 750]")
    state_end = next(i for i in range(state_start + 1, len(cns)) if re.match(r"^\s*\[statedef", cns[i], re.I))
    state = "\n".join(cns[state_start:state_end])
    assert "anim     = 750" in state
    assert re.search(r"type\s*=\s*PowerAdd", state, re.I)
    assert re.search(r"value\s*=\s*-1000", state, re.I)
    assert re.search(r"var\(40\)\s*=\s*1200", state, re.I)

    begin = next(i for i, line in enumerate(air) if re.match(r"^\s*\[Begin Action 750\]", line, re.I))
    durations: list[int] = []
    for line in air[begin + 1:]:
        if re.match(r"^\s*\[Begin Action", line, re.I):
            break
        match = re.match(r"^\s*([-\d]+)\s*,\s*([-\d]+)\s*,\s*[-\d]+\s*,\s*[-\d]+\s*,\s*(\d+)", line)
        if match:
            durations.append(int(match.group(3)))
    assert durations == [4, 2, 14, 3, 4], durations
    total = sum(durations)
    cost_frame = sum(durations[:2])
    assert total == 27 and cost_frame == 6, (total, cost_frame)
    return total, cost_frame, 1200


def install_profile(fighter_path: Path, binding_path: Path, total: int, cost_frame: int, duration: int,
                    write: bool) -> list[str]:
    changes: list[str] = []
    data = json.loads(fighter_path.read_text(encoding="utf-8-sig"))
    if upgrade_player_schema(data):
        changes.append(f"{fighter_path.name}: adopt player fighter schema v2")

    commands = data.setdefault("commands", [])
    if not any(command.get("commandId") == COMMAND_ID for command in commands):
        commands.append({
            "commandId": COMMAND_ID,
            "directions": [],
            "buttons": ["LightPunch", "LightKick", "HeavyPunch"],
            "maxSequenceFrames": 1,
            "buttonToleranceFrames": 0,
            "priority": 11,
            "bufferLifetimeFrames": 2,
            "chargeHoldFrames": 0,
            "chargeReleaseToleranceFrames": 0,
            "matchHeldMotion": False,
            "matchCompletedMotion": False,
            "matchInitialCardinalRelease": False,
            "reserveGroundInput": False,
            "reserveOnEdgeDirection": False,
        })
        changes.append(f"{fighter_path.name}: command {COMMAND_ID}")

    moves = data.setdefault("moves", [])
    desired_move = {
        "moveId": MOVE_ID,
        "commandId": COMMAND_ID,
        "startupFrames": cost_frame,
        "activeFrames": 14,
        "recoveryFrames": total - cost_frame - 14,
        "allowedFrom": "GroundIdle",
        "minimumStartDistance": None,
        "maximumStartBodyDistance": None,
        "guardThreatFrames": None,
        "hurtboxTimeline": None,
        "positionSteps": None,
        "returnsToCrouch": False,
        "walkOnCrouchRecovery": False,
        "faceOpponentOnStart": False,
        "deferCrouchOnNaturalExit": False,
        "airMotion": None,
        "invulnerableFrames": 0,
        "playerPushOffFromFrame": -1,
        "reversals": None,
        "contactResetTicks": None,
        # The loader requires the four action arrays to exist; MAX activation has none.
        "attacks": [],
        "cancels": [],
        "reservedCancels": None,
        "throws": [],
        "projectiles": [],
        "requiresNoActiveProjectiles": False,
        "guardCancel": None,
        "maxMode": {
            "powerCost": 1000,
            "powerCostFrame": cost_frame,
            "durationFrames": duration,
        },
    }
    existing_index = next((i for i, move in enumerate(moves) if move.get("moveId") == MOVE_ID), None)
    if existing_index is not None:
        old_max = moves[existing_index].get("maxMode", {})
        if "activationEffectFrames" in old_max:
            desired_move["maxMode"]["activationEffectFrames"] = old_max["activationEffectFrames"]
    if existing_index is None:
        moves.append(desired_move)
        changes.append(f"{fighter_path.name}: move {MOVE_ID}")
    elif moves[existing_index] != desired_move:
        moves[existing_index] = desired_move
        changes.append(f"{fighter_path.name}: refresh move {MOVE_ID}")

    binding = json.loads(binding_path.read_text(encoding="utf-8-sig"))
    clips = binding.setdefault("clips", {})
    if "state750" not in clips:
        clips["state750"] = {"action": 750, "loop": False}
        changes.append(f"{binding_path.name}: clip state750 -> action 750")
    move_bindings = binding.setdefault("moves", {})
    if MOVE_ID not in move_bindings:
        move_bindings[MOVE_ID] = {
            "Startup": "state750",
            "Active": "state750",
            "Recovery": "state750",
        }
        changes.append(f"{binding_path.name}: move {MOVE_ID}")

    if write and changes:
        fighter_path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
        binding_path.write_text(json.dumps(binding, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()

    total, cost_frame, duration = verify_original()
    print(f"original: action750={total} ticks, costFrame={cost_frame}, duration={duration}")
    changes: list[str] = []
    for fighter_path, binding_path in PROFILES:
        if not fighter_path.exists() or not binding_path.exists():
            print(f"skip missing profile: {fighter_path}")
            continue
        changes += install_profile(fighter_path, binding_path, total, cost_frame, duration, args.write)
    for change in changes:
        print(change)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
