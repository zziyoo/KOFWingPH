"""Read-only Terry asset integrity audit for the playable roster modes.

Reports, per playable mode and bound visual clip: missing/blank frames, black
sprites that still have a colour source in the authorized act03 palette
(repairable), and source-black sprites with no colour alternative.  Also checks
that every move/projectile/effect binding resolves to an imported action and
lists source sprite keys that are absent from the original SFF.

Usage:
  python tools/R19P/audit_terry_assets.py [--root .] [--zip local-mugen/terry.zip] --output build/r19p/asset-audit.json
"""
from __future__ import annotations

import argparse
import json
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "MugenImporter"))

from mugen_importer.air import parse_air  # noqa: E402
from mugen_importer.pcx import decode_pcx, read_act  # noqa: E402
from mugen_importer.sff import read_sff  # noqa: E402


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def load_source(zip_path: Path):
    if not zip_path.is_file():
        return None
    with zipfile.ZipFile(zip_path) as archive:
        names = archive.namelist()
        sff_name = next(n for n in names if n.lower().endswith("terry.sff") and not n.endswith("/"))
        air_name = next(n for n in names if n.lower().endswith("terry.air") and not n.endswith("/"))
        act_name = next(n for n in names if n.lower().endswith("act/act03.act") and not n.endswith("/"))
        sprites = read_sff(archive.read(sff_name))
        actions, _ = parse_air(archive.read(air_name).decode("latin1"))
        palette = read_act(archive.read(act_name))
    return sprites, actions, palette


def source_sprite_rgba(sprites, index: int, palette: bytes):
    sprite = sprites[index]
    if sprite.linked_to is not None:
        return source_sprite_rgba(sprites, sprite.linked_to, palette)
    if sprite.pcx is None:
        return None
    image = decode_pcx(sprite.pcx, palette if sprite.same_palette else None)
    return image.rgba, image.width, image.height


def has_color(rgba: bytes) -> bool:
    opaque = colored = 0
    for i in range(0, len(rgba), 4):
        if rgba[i + 3] == 0:
            continue
        opaque += 1
        if max(rgba[i], rgba[i + 1], rgba[i + 2]) > 32:
            colored += 1
    return opaque > 0 and colored * 5 >= opaque


def playable_terry_modes(root: Path):
    roster = read_json(root / "data" / "roster.json")
    entries = []
    for entry in roster["characters"]:
        if entry.get("hidden"):
            continue
        visual_id = entry.get("visualId", "")
        fighter_path = entry.get("fighterPath", "")
        if not visual_id.startswith("terry98-mvp-d-") or not fighter_path.startswith("res://data/characters/"):
            continue
        entries.append({"fighterId": entry["fighterId"], "mode": entry.get("mode", ""),
                        "visualId": visual_id, "fighter": root / fighter_path.removeprefix("res://")})
    return entries


def audit_mode(root: Path, entry: dict, source) -> dict:
    visual_dir = root / "data" / "characters" / entry["visualId"]
    fighter = read_json(entry["fighter"])
    binding = read_json(visual_dir / "binding.json")
    manifest = read_json(visual_dir / "manifest.json")
    actions = {}
    for action in manifest["actions"]:
        actions.setdefault(action["action"], action)  # runtime uses first occurrence
    sprites = {sprite["index"]: sprite for sprite in manifest["sprites"]}
    clips = binding["clips"]
    used = set()
    for move_id, stages in binding.get("moves", {}).items():
        used.update(stages.values())
    for segments in binding.get("moveTimelines", {}).values():
        used.update(segment["clip"] for segment in segments)
    for effects in binding.get("effects", {}).values():
        used.update(effect["clip"] for effect in effects)
    for reaction in binding.get("hitReactions", {}).values():
        for pose in (reaction, reaction.get("crouching")):
            if pose:
                used.update((pose["initial"], pose["followup"]))
    used.update(binding.get("states", {}).values())
    if binding.get("fallback"):
        used.add(binding["fallback"])
    for move in fighter["moves"]:
        for projectile in move.get("projectiles") or []:
            type_id = projectile["projectileTypeId"]
            used.add(f"projectile_{type_id}")
            if f"projectileEnd_{type_id}" in clips:
                used.add(f"projectileEnd_{type_id}")

    from PIL import Image
    pages = {}

    def region_stats(sprite_index: int):
        if sprite_index is None:
            return None
        sprite = sprites.get(sprite_index)
        if not sprite:
            return {"missing": True}
        region = sprite["region"]
        page = region["page"]
        path = visual_dir / f"atlas-{page:03d}.png"
        if not path.is_file():
            return {"missing_atlas": path.name}
        if page not in pages:
            pages[page] = Image.open(path).convert("RGBA")
        crop = pages[page].crop((region["x"], region["y"], region["x"] + region["w"], region["y"] + region["h"]))
        pixels = crop.get_flattened_data() if hasattr(crop, "get_flattened_data") else list(crop.getdata())
        opaque = black = 0
        for red, green, blue, alpha in pixels:
            if alpha == 0:
                continue
            opaque += 1
            if max(red, green, blue) <= 32:
                black += 1
        classification = "ok"
        if opaque == 0:
            classification = "empty"
        elif black == opaque:
            classification = "source_black"
            if source is not None and sprite.get("same_palette") is not False:
                repaired = source_sprite_rgba(source[0], sprite_index, source[2])
                if repaired is not None and has_color(repaired[0]):
                    classification = "black_repairable"
            elif source is None:
                classification = "source_black"
        return {"opaque": opaque, "black": black, "classification": classification}

    clip_issues = []
    source_black_allowed = []
    for clip_name in sorted(used & set(clips)):
        clip = clips[clip_name]
        action_number = clip["action"] if isinstance(clip, dict) else clip
        action = actions.get(action_number)
        if action is None:
            clip_issues.append({"clip": clip_name, "action": action_number, "issue": "action_missing"})
            continue
        missing_frames = blank_frames = 0
        sprite_classes = {}
        for frame in action["frames"]:
            if frame["group"] < 0 or frame["image"] < 0:
                blank_frames += 1
                continue
            index = frame.get("sprite_index")
            if index is None:
                missing_frames += 1
                continue
            if index not in sprite_classes:
                stats = region_stats(index)
                sprite_classes[index] = stats
        bad = []
        for index, stats in sprite_classes.items():
            if stats is None or stats.get("missing") or stats.get("missing_atlas"):
                bad.append({"sprite_index": index, "issue": "missing_sprite"})
            elif stats["classification"] == "black_repairable":
                sprite = sprites[index]
                bad.append({"sprite_index": index, "key": f"{sprite['group']},{sprite['image']}",
                            "issue": "black_repairable", "opaque": stats["opaque"], "black": stats["black"]})
            elif stats["classification"] == "empty":
                bad.append({"sprite_index": index, "issue": "empty_sprite"})
            elif stats["classification"] == "source_black":
                sprite = sprites[index]
                source_black_allowed.append({"clip": clip_name, "action": action_number,
                                             "key": f"{sprite['group']},{sprite['image']}"})
        if missing_frames or blank_frames or bad:
            clip_issues.append({"clip": clip_name, "action": action_number,
                                "missingFrames": missing_frames, "blankFrames": blank_frames, "sprites": bad})

    projectile_coverage = []
    for move in fighter["moves"]:
        for projectile in move.get("projectiles") or []:
            type_id = projectile["projectileTypeId"]
            clip = f"projectile_{type_id}"
            if clip not in clips:
                projectile_coverage.append({"move": move["moveId"], "type": type_id, "issue": "clip_missing"})
            else:
                clip_action = clips[clip]["action"] if isinstance(clips[clip], dict) else clips[clip]
                if clip_action not in actions:
                    projectile_coverage.append({"move": move["moveId"], "type": type_id, "issue": "action_missing"})

    # Source keys absent from the original SFF and the imported actions that reference them.
    missing_keys = {}
    for action_number, action in actions.items():
        for frame in action["frames"]:
            if frame["group"] < 0 or frame["image"] < 0 or frame.get("sprite_index") is not None:
                continue
            key = f"{frame['group']},{frame['image']}"
            record = missing_keys.setdefault(key, {"key": key, "frames": 0, "actions": set()})
            record["frames"] += 1
            record["actions"].add(action_number)
    bound_actions = {clips[name]["action"] if isinstance(clips[name], dict) else clips[name]
                     for name in used & set(clips)}
    missing_summary = [{"key": record["key"], "frames": record["frames"],
                        "actions": len(record["actions"]),
                        "boundActions": sorted(record["actions"] & bound_actions)}
                       for record in sorted(missing_keys.values(), key=lambda r: r["key"])]

    action_diff = None
    if source is not None:
        air_actions = {}
        for action in source[1]:
            air_actions.setdefault(action["action"], action)
        action_diff = []
        for clip_name in sorted(used & set(clips)):
            clip = clips[clip_name]
            action_number = clip["action"] if isinstance(clip, dict) else clip
            manifest_action = actions.get(action_number)
            air_action = air_actions.get(action_number)
            if manifest_action is None or air_action is None:
                action_diff.append({"clip": clip_name, "action": action_number, "issue": "air_missing"})
                continue
            a = [(f["group"], f["image"], f["x"], f["y"], f["time"], f.get("flip", "")) for f in manifest_action["frames"]]
            b = [(f["group"], f["image"], f["x"], f["y"], f["time"], f.get("flip", "")) for f in air_action["frames"]]
            if a != b:
                action_diff.append({"clip": clip_name, "action": action_number, "issue": "frame_mismatch"})

    return {
        "fighterId": entry["fighterId"], "mode": entry["mode"], "visualId": entry["visualId"],
        "moves": len(fighter["moves"]), "usedClips": len(used & set(clips)), "definedClips": len(clips),
        "clipIssues": clip_issues, "projectileCoverageIssues": projectile_coverage,
        "sourceBlackAllowed": source_black_allowed,
        "sourceMissingKeys": len(missing_summary),
        "sourceMissingFrames": sum(row["frames"] for row in missing_summary),
        "sourceMissingBoundKeys": [row for row in missing_summary if row["boundActions"]],
        "sourceMissingKeySummary": missing_summary,
        "airActionIssues": action_diff,
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=ROOT)
    parser.add_argument("--zip", type=Path, default=None)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    root = args.root.resolve()
    zip_path = (args.zip or root / "local-mugen" / "terry.zip").resolve()
    source = load_source(zip_path)
    modes = [audit_mode(root, entry, source) for entry in playable_terry_modes(root)]
    summary = {
        "sourceZipAvailable": source is not None,
        "modes": modes,
        "totalClipIssues": sum(len(mode["clipIssues"]) for mode in modes),
        "totalProjectileCoverageIssues": sum(len(mode["projectileCoverageIssues"]) for mode in modes),
        "totalAirActionIssues": sum(len(mode["airActionIssues"] or []) for mode in modes),
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(summary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({key: summary[key] for key in
                      ("sourceZipAvailable", "totalClipIssues", "totalProjectileCoverageIssues", "totalAirActionIssues")}))
    for mode in modes:
        print(mode["mode"], mode["visualId"], "issues", len(mode["clipIssues"]),
              "sourceMissingBoundKeys", len(mode["sourceMissingBoundKeys"]))


if __name__ == "__main__":
    main()
