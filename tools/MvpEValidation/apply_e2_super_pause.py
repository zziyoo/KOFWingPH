"""Apply E2 Power Geyser (3000/3010) SuperPause and NotHitBy SCA to game Terry.

Original facts are verified read-only before patching:

* Terry.cmd: "弱/強パワーゲイザー" = ~D,DF,F,D,DF,F + x/y, time 30.
* Terry.cmd entry: power >= 1000 && var(40) = 0, statetype != A.
* Terry-H.cns 3000/3010: PowerAdd -1000 and var(40)=0 at time=0;
  NotHitBy SCA from AnimElemTime(1)>=0 until AnimElemTime(7)<0;
  SuperPause time=28, movetime=28.
* Terry.air Action 3000 = 2/4/24/3/3/3/3/43/6/7 (98 ticks, elem 7 at tick 39);
  Action 3010 = 2/4/25/3/3/3/3/47/6/7 (98 ticks, elem 7 at tick 40).

Only the local game profiles under data/characters are patched (ignored by Git).
The frozen stage32/stage33 reference profiles are never modified.

Usage:
  python tools/MvpEValidation/apply_e2_super_pause.py [--write]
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

SUPERS = (
    {
        "command_id": "PowerGeyserWeak",
        "move_id": "TerryPowerGeyserWeak3000",
        "button": "LightPunch",
        "state": 3000,
        "startup": 39,
    },
    {
        "command_id": "PowerGeyserStrong",
        "move_id": "TerryPowerGeyserStrong3010",
        "button": "HeavyPunch",
        "state": 3010,
        "startup": 40,
    },
)


def decode_cp932(path: Path) -> list[str]:
    return [line.rstrip("\r") for line in path.read_bytes().decode("cp932").splitlines()]


def verify_original() -> dict[int, dict]:
    cmd = decode_cp932(SOURCE / "Terry.cmd")
    cns = decode_cp932(SOURCE / "Terry-H.cns")
    air = decode_cp932(SOURCE / "Terry.air")

    text = "\n".join(cmd)
    assert 'command = ~D, DF, F, D, DF, F, x' in text
    assert 'command = ~D, DF, F, D, DF, F, y' in text
    assert "power >= 1000 && var(40) = 0" in text
    assert "value = 3000" in text and "value = 3010" in text

    result: dict[int, dict] = {}
    for state in (3000, 3010):
        start = next(i for i, line in enumerate(cns) if line.strip().lower() == f"[statedef {state}]")
        end = next(i for i in range(start + 1, len(cns)) if re.match(r"^\s*\[statedef", cns[i], re.I))
        block = "\n".join(cns[start:end])
        assert re.search(r"type\s*=\s*PowerAdd", block, re.I)
        assert re.search(r"value\s*=\s*-1000", block, re.I)
        assert re.search(r"v\s*=\s*40\s*\n\s*value\s*=\s*0", block, re.I)
        assert re.search(r"type\s*=\s*NotHitBy", block, re.I)
        assert re.search(r"value\s*=\s*SCA", block, re.I)
        assert re.search(r"AnimElemTime\(7\)\s*<\s*0", block, re.I)
        assert re.search(r"type\s*=\s*SuperPause", block, re.I)
        assert re.search(r"\btime\s*=\s*28\b", block, re.I)
        assert re.search(r"\bmovetime\s*=\s*28\b", block, re.I)

        begin = next(i for i, line in enumerate(air) if re.match(rf"^\s*\[Begin Action {state}\]", line, re.I))
        durations: list[int] = []
        for line in air[begin + 1:]:
            if re.match(r"^\s*\[Begin Action", line, re.I):
                break
            match = re.match(r"^\s*([-\d]+)\s*,\s*([-\d]+)\s*,\s*[-\d]+\s*,\s*[-\d]+\s*,\s*(\d+)", line)
            if match:
                durations.append(int(match.group(3)))
        expected = [2, 4, 24, 3, 3, 3, 3, 43, 6, 7] if state == 3000 else [2, 4, 25, 3, 3, 3, 3, 47, 6, 7]
        expected_total = 98 if state == 3000 else 103
        assert durations == expected, (state, durations)
        total = sum(durations)
        elem7 = sum(durations[:6])
        assert total == expected_total and elem7 == (39 if state == 3000 else 40), (total, elem7)
        result[state] = {"total": total, "elem7": elem7}
    return result


def install_profile(fighter_path: Path, binding_path: Path, facts: dict[int, dict],
                    write: bool) -> list[str]:
    changes: list[str] = []
    data = json.loads(fighter_path.read_text(encoding="utf-8-sig"))
    commands = data.setdefault("commands", [])
    moves = data.setdefault("moves", [])

    for super_move in SUPERS:
        command_id = super_move["command_id"]
        desired_command = {
            "commandId": command_id,
            "directions": ["Down", "DownForward", "Forward", "Down", "DownForward", "Forward"],
            "buttons": [super_move["button"]],
            "maxSequenceFrames": 30,
            "buttonToleranceFrames": 3,
            "priority": 20,
            "bufferLifetimeFrames": 2,
            "chargeHoldFrames": 0,
            "chargeReleaseToleranceFrames": 0,
            "matchHeldMotion": False,
            "matchCompletedMotion": False,
            "matchInitialCardinalRelease": False,
            "reserveGroundInput": False,
            "reserveOnEdgeDirection": False,
        }
        index = next((i for i, command in enumerate(commands)
                      if command.get("commandId") == command_id), None)
        if index is None:
            commands.append(desired_command)
            changes.append(f"{fighter_path.name}: command {command_id}")
        elif commands[index] != desired_command:
            commands[index] = desired_command
            changes.append(f"{fighter_path.name}: refresh command {command_id}")

        state = super_move["state"]
        startup = facts[state]["elem7"]
        desired_move = {
            "moveId": super_move["move_id"],
            "commandId": command_id,
            "startupFrames": startup,
            "activeFrames": 1,
            "recoveryFrames": facts[state]["total"] - startup - 1,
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
            "projectiles": [],
            "requiresNoActiveProjectiles": False,
            "guardCancel": None,
            "powerCost": 1000,
            "powerCostFrame": 0,
            "requiresNoMaxMode": True,
            "superPause": {"time": 28, "movetime": 28},
            "invulnerabilityWindows": [
                {"firstFrame": 0, "lastFrame": startup - 1, "immunity": "All"},
            ],
        }
        index = next((i for i, move in enumerate(moves)
                      if move.get("moveId") == super_move["move_id"]), None)
        if index is None:
            moves.append(desired_move)
            changes.append(f"{fighter_path.name}: move {super_move['move_id']}")
        elif moves[index] != desired_move:
            moves[index] = desired_move
            changes.append(f"{fighter_path.name}: refresh move {super_move['move_id']}")

    binding = json.loads(binding_path.read_text(encoding="utf-8-sig"))
    clips = binding.setdefault("clips", {})
    move_bindings = binding.setdefault("moves", {})
    for super_move in SUPERS:
        state = super_move["state"]
        clip = f"state{state}"
        if clip not in clips:
            clips[clip] = {"action": state, "loop": False}
            changes.append(f"{binding_path.name}: clip {clip} -> action {state}")
        if super_move["move_id"] not in move_bindings:
            move_bindings[super_move["move_id"]] = {
                "Startup": clip, "Active": clip, "Recovery": clip,
            }
            changes.append(f"{binding_path.name}: move {super_move['move_id']}")

    if write and changes:
        fighter_path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
        binding_path.write_text(json.dumps(binding, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()

    facts = verify_original()
    print(f"original: 3000={facts[3000]}, 3010={facts[3010]}")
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
