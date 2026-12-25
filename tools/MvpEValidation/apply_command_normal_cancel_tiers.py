"""Command normal (6A/3C) free cancel into specials/supers per MoveCancelTier.

Tiers mirror core/BattleCore/Combat/MoveCancelTier.cs:
LightAttack < HeavyAttack < CommandNormal < Special < Super < PotentialSuper.

For the active mvp-d profiles, 6A (TerryBackKnuckle300) and 3C (TerryRisingUpper310)
keep their existing super cancel rules and get full-move [0, total-1],
Startup+Active+Recovery, whiff-allowed rules for every Special-tier move (and
matching full-window reserved cancels for reserved special commands).
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PROFILES = [
    "data/characters/terry98-mvp-d-default/default.fighter.json",
    "data/characters/terry98-mvp-d-mode1/mode1.fighter.json",
    "data/characters/terry98-mvp-d-mode2/mode2.fighter.json",
]

ATTACK = {"LightPunch", "HeavyPunch", "LightKick", "HeavyKick"}
SINGLE = {"LightPunch", "HeavyPunch", "LightKick", "HeavyKick"}
NONE_T, LIGHT_T, HEAVY_T, CMD_T, SPEC_T, SUPER_T, POT_T = range(7)


def is_super(m: dict) -> bool:
    return m.get("maxMode") is None and (
        m.get("powerCost", 0) > 0
        or m.get("requiresMaxMode", False)
        or m.get("powerCostInMaxMode") is not None
        or m.get("superPause") is not None
        or m.get("superTier") in ("Normal", "Max")
    )


def classify(m: dict, c: dict | None) -> int:
    if (
        m.get("isFollowUp")
        or m.get("guardCancel") is not None
        or m.get("maxMode") is not None
        or (c is not None and c.get("buttons") == ["Taunt"])
    ):
        return NONE_T
    if m.get("superTier") == "Potential":
        return POT_T
    if is_super(m):
        return SUPER_T
    if c is None or m.get("throws"):
        return NONE_T
    btns = set(c.get("buttons") or []) & ATTACK
    single = len(btns) == 1
    dirs = c.get("directions") or []
    allowed = m.get("allowedFrom", "GroundIdle")
    if not single:
        if (
            btns == {"HeavyPunch", "HeavyKick"}
            and c.get("chargeHoldFrames", 0) == 0
            and all(d in ("Neutral", "Back", "Forward") for d in dirs)
        ):
            return HEAVY_T
        return NONE_T
    if c.get("chargeHoldFrames", 0) > 0:
        return SPEC_T
    dirless = not dirs or all(d == "Neutral" for d in dirs) or (
        allowed == "Crouching" and dirs == ["Down"]
    )
    if dirless:
        return LIGHT_T if next(iter(btns)) in ("LightPunch", "LightKick") else HEAVY_T
    if len(dirs) == 1 and dirs[0] != "Down" and not m.get("projectiles") and allowed != "Airborne":
        return CMD_T
    if allowed in ("GroundIdle", "Crouching") or "Standing" in allowed:
        return SPEC_T
    return NONE_T


def encode_move(m: dict) -> str:
    return json.dumps(m, sort_keys=True, ensure_ascii=False, separators=(",", ":"))


def patch_profile(path: Path, write: bool) -> dict:
    raw = path.read_bytes()
    assert not raw.startswith(b"\xef\xbb\xbf"), f"unexpected encoding in {path}"
    newline = "\r\n" if b"\r\n" in raw else "\n"
    text = raw.decode("utf-8")
    data = json.loads(text)
    cmds = {c["commandId"]: c for c in data["commands"]}
    moves = {m["moveId"]: m for m in data["moves"]}
    tiers = {mid: classify(m, cmds.get(m["commandId"])) for mid, m in moves.items()}

    special_ids = sorted(mid for mid, t in tiers.items() if t == SPEC_T)
    command_tier = {}
    for c in data["commands"]:
        bound = [tiers[m["moveId"]] for m in data["moves"] if m["commandId"] == c["commandId"] and tiers[m["moveId"]] != NONE_T]
        command_tier[c["commandId"]] = bound[0] if bound else NONE_T
    reserved_cmds = {c["commandId"] for c in data["commands"] if c.get("reserveGroundInput")}
    special_reserved_cmd_ids = sorted(
        cid for cid, t in command_tier.items() if t == SPEC_T and cid in reserved_cmds
    )

    cmd_normals = sorted(mid for mid, t in tiers.items() if t == CMD_T)
    assert cmd_normals == ["TerryBackKnuckle300", "TerryRisingUpper310"], cmd_normals

    replacements = {}
    for src_id in cmd_normals:
        src = moves[src_id]
        total = src["startupFrames"] + src["activeFrames"] + src["recoveryFrames"]
        supers = [c for c in src.get("cancels", []) if tiers.get(c["targetMoveId"]) == SUPER_T]
        assert len(supers) > 0, f"{path}: {src_id} missing existing super cancels"
        src["cancels"] = supers + [
            {
                "allowWhiff": True,
                "phases": "Startup,Active,Recovery",
                "requiresBlockConfirm": False,
                "requiresHitConfirm": False,
                "requireFreshMotion": True,
                "targetMoveId": tid,
                "windowFirstFrame": 0,
                "windowLastFrame": total - 1,
            }
            for tid in special_ids
        ]
        src["reservedCancels"] = [
            {
                "commandId": cid,
                "phases": "Startup,Active,Recovery",
                "requiresBlockConfirm": False,
                "requiresHitConfirm": False,
                "requireFreshMotion": True,
                "windowFirstFrame": 0,
                "windowLastFrame": total - 1,
            }
            for cid in special_reserved_cmd_ids
        ]
        replacements[src_id] = src

    # Sanity: FighterDefinition forbids reservedCancels on commands that are not reserved.
    for src in replacements.values():
        for r in src["reservedCancels"]:
            assert r["commandId"] in reserved_cmds, (src["moveId"], r["commandId"], "not reserved")

    lines = text.split(newline)
    replaced_count = 0
    for i, line in enumerate(lines):
        for src_id, src in replacements.items():
            if f'"moveId":"{src_id}"' in line and line.strip().startswith("{"):
                indent = line[: len(line) - len(line.lstrip())]
                tail = "," if line.endswith(",") else ""
                assert encode_move(json.loads(line.strip().rstrip(","))) == line.strip().rstrip(","), (
                    path,
                    src_id,
                    "line format mismatch",
                )
                lines[i] = indent + encode_move(src) + tail
                replaced_count += 1
                break
    assert replaced_count == len(replacements), (path, replaced_count)
    out = newline.join(lines)
    if write and out != text:
        path.write_bytes(out.encode("utf-8"))
    return {
        "profile": str(path.relative_to(ROOT)),
        "changed": out != text,
        "specialTargets": len(special_ids),
        "specialCommands": len(special_reserved_cmd_ids),
        "superRules": {src_id: sum(1 for c in replacements[src_id]["cancels"] if tiers[c["targetMoveId"]] == SUPER_T) for src_id in cmd_normals},
        "specialIds": special_ids,
    }


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    for rel in PROFILES:
        report = patch_profile(ROOT / rel, args.write)
        print(json.dumps(report, ensure_ascii=False))


if __name__ == "__main__":
    main()
