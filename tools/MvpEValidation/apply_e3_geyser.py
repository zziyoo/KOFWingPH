"""Apply E3 Power Geyser helper (State 3020) to the game Terry supers.

Original facts verified read-only before patching:

* Terry-H.cns State 3020: no velocity, DestroySelf at AnimTime=0,
  HitDef active from AnimElemTime(3)>=0 until AnimElemTime(11)<0,
  pausetime=0,13; ground.hittime=17; ground.velocity=-2,-12.5.
* Terry.air Action 3020: 24 ticks; Clsn1 boxes:
  elem3 x28..107 y-40..-1, elem4 x28..99 y-96..-1,
  elem5..9 x28..99 y-136..-1 (persist through elem10).

E3 allows stationary projectiles (speedX = 0) and binds the geyser animation
to `projectile_TerryPowerGeyser3020`. Damage uses the original first-hit base
(48) through the existing dynamic damage pipeline; contact-divisor / MAX scaling
remains E5 work.

Usage:
  python tools/MvpEValidation/apply_e3_geyser.py [--write]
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

MOVE_IDS = ("TerryPowerGeyserWeak3000", "TerryPowerGeyserStrong3010")
PROJECTILE_TYPE = "TerryPowerGeyser3020"
CLIP = "projectile_TerryPowerGeyser3020"


def frac(numerator: int, denominator: int = 1) -> dict:
    return {"numerator": numerator, "denominator": denominator}


def decode_cp932(path: Path) -> list[str]:
    return [line.rstrip("\r") for line in path.read_bytes().decode("cp932").splitlines()]


def verify_original() -> list[int]:
    cns = decode_cp932(SOURCE / "Terry-H.cns")
    air = decode_cp932(SOURCE / "Terry.air")

    start = next(i for i, line in enumerate(cns) if line.strip().lower() == "[statedef 3020]")
    end = next(i for i in range(start + 1, len(cns)) if re.match(r"^\s*\[statedef", cns[i], re.I))
    block = "\n".join(cns[start:end])
    assert re.search(r"anim\s*=\s*3020", block, re.I)
    assert re.search(r"type\s*=\s*DestroySelf", block, re.I) and "AnimTime = 0" in block
    assert re.search(r"AnimElemTime\(3\)\s*>=\s*0", block, re.I)
    assert re.search(r"AnimElemTime\(11\)\s*<\s*0", block, re.I)
    assert re.search(r"pausetime\s*=\s*0\s*,\s*13", block, re.I)
    assert re.search(r"ground\.hittime\s*=\s*17", block, re.I)
    assert re.search(r"ground\.velocity\s*=\s*-2-ifelse\(Root,var\(40\),0\.5,0\),-12\.5", block, re.I)

    begin = next(i for i, line in enumerate(air) if re.match(r"^\s*\[Begin Action 3020\]", line, re.I))
    durations: list[int] = []
    boxes: dict[int, tuple[int, int, int, int]] = {}
    current = -1
    pending_box = None
    for line in air[begin + 1:]:
        if re.match(r"^\s*\[Begin Action", line, re.I):
            break
        match = re.match(r"^\s*[\d-]+\s*,\s*[\d-]+\s*,\s*[-\d]+\s*,\s*[-\d]+\s*,\s*(\d+)", line)
        if match:
            current += 1
            durations.append(int(match.group(1)))
            if pending_box is not None:
                boxes[current] = pending_box
                pending_box = None
            continue
        box = re.match(r"^\s*Clsn1\[0\]\s*=\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)", line)
        if box:
            pending_box = tuple(int(box.group(i)) for i in range(1, 5))
    assert durations == [1, 1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 3], durations
    assert sum(durations) == 24
    assert boxes[2] == (28, -40, 107, -1), boxes.get(2)
    assert boxes[3] == (28, -96, 99, -1), boxes.get(3)
    assert boxes[4] == (28, -136, 99, -1), boxes.get(4)
    return durations


def build_hit(template: dict) -> dict:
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
        "launchVelocityX": frac(2),
        "launchVelocityY": frac(25, 2),
        "knockdownFrames": 20,
        "wakeupFrames": 25,
        "hitstopFrames": 13,
        "getPowerHit": 0,
        "getPowerGuard": 0,
        "givePowerHit": 15,
        "givePowerGuard": 15,
    })
    return hit


def build_projectile(template: dict) -> dict:
    top = copy.deepcopy(template)
    top["projectileTypeId"] = PROJECTILE_TYPE
    top["speedX"] = frac(0)
    top["speedY"] = frac(0)
    top["lifetimeFrames"] = 24
    top["maxAlive"] = 1
    top["spawnAtActiveFrame"] = 0
    top["edgeBound"] = None
    top["hit"] = build_hit(template["hit"])
    span_hit = build_hit(template["hit"])
    span_hit["hitstopByOutcome"] = {
        "hit": {"attackerFrames": 0, "defenderFrames": 13},
        "block": {"attackerFrames": 0, "defenderFrames": 11},
    }
    top["timeline"] = {
        "movementFrames": 24,
        "hitSpans": [
            {
                "firstFrame": 2, "lastFrame": 2,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(107), "maxY": frac(40)},
                "hit": copy.deepcopy(span_hit), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 48, "counterBase": 48, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(11, 20),
            },
            {
                "firstFrame": 3, "lastFrame": 3,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(99), "maxY": frac(96)},
                "hit": copy.deepcopy(span_hit), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 48, "counterBase": 48, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(11, 20),
            },
            {
                "firstFrame": 4, "lastFrame": 10,
                "localHitbox": {"minX": frac(28), "minY": frac(1), "maxX": frac(99), "maxY": frac(136)},
                "hit": copy.deepcopy(span_hit), "guardDamage": 0,
                "dynamicDamage": {"normalBase": 48, "counterBase": 48, "useContactDivisor": False},
                "contactOnEdge": True, "launchGravity": frac(11, 20),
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


def install_profile(fighter_path: Path, binding_path: Path, write: bool) -> list[str]:
    changes: list[str] = []
    data = json.loads(fighter_path.read_text(encoding="utf-8-sig"))
    moves = data["moves"]
    template_move = next((m for m in moves if m.get("projectiles")), None)
    assert template_move is not None, "PowerWave projectile template missing"
    template = template_move["projectiles"][0]
    desired = build_projectile(template)

    for move_id in MOVE_IDS:
        move = next((m for m in moves if m.get("moveId") == move_id), None)
        assert move is not None, f"missing {move_id}"
        if move.get("projectiles") != [desired]:
            move["projectiles"] = [copy.deepcopy(desired)]
            changes.append(f"{fighter_path.name}: {move_id} geyser projectile")

    binding = json.loads(binding_path.read_text(encoding="utf-8-sig"))
    clips = binding.setdefault("clips", {})
    if CLIP not in clips:
        clips[CLIP] = {"action": 3020, "loop": False}
        changes.append(f"{binding_path.name}: clip {CLIP} -> action 3020")

    if write and changes:
        fighter_path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
        binding_path.write_text(json.dumps(binding, ensure_ascii=False, indent=2) + "\n", encoding="utf-8-sig")
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()

    durations = verify_original()
    print(f"original: action3020={len(durations)} frames / {sum(durations)} ticks, geyser hit ages 2..10")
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
