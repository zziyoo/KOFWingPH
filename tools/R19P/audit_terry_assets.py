"""Read-only Terry asset integrity audit for the playable roster modes.

Reports, per playable mode and bound visual clip: missing referenced clips,
missing/blank frames, missing source sprites, sprites whose atlas pixels differ
from the correctly decoded source image (including partially black sprites),
and source-black sprites with no colour alternative.  Also checks that every
move/projectile/effect binding resolves to an imported action and lists source
sprite keys that are absent from the original SFF.

Usage:
  python tools/R19P/audit_terry_assets.py [--root .] [--zip local-mugen/terry.zip] --output build/r19p/asset-audit.json
"""
from __future__ import annotations

import argparse
import json
import sys
import zipfile
from collections import Counter
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "MugenImporter"))

from mugen_importer.air import parse_air  # noqa: E402
from mugen_importer.pcx import decode_pcx, read_act  # noqa: E402
from mugen_importer.sff import read_sff  # noqa: E402

# Same reviewed effect palette groups as fix_effect_palette.py.
EFFECT_GROUPS = {
    1010, 1020, 1021, 1101, 1102, 1410, 1701,
    3001, 3010, 3011, 3201, 3202, 3211, 3212, 7001, 7010, 7011,
}


@dataclass(frozen=True)
class SourceAssets:
    sprites: list
    actions: list
    palette03: bytes
    palette01: bytes


def read_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def load_source(zip_path: Path):
    if not zip_path.is_file():
        return None
    with zipfile.ZipFile(zip_path) as archive:
        names = archive.namelist()
        sff_name = next(n for n in names if n.lower().endswith("terry.sff") and not n.endswith("/"))
        air_name = next(n for n in names if n.lower().endswith("terry.air") and not n.endswith("/"))
        act03_name = next(n for n in names if n.lower().endswith("act/act03.act") and not n.endswith("/"))
        act01_name = next((n for n in names if n.lower().endswith("act/act01.act") and not n.endswith("/")), None)
        sprites = read_sff(archive.read(sff_name))
        actions, _ = parse_air(archive.read(air_name).decode("latin1"))
        palette03 = read_act(archive.read(act03_name))
        palette01 = read_act(archive.read(act01_name)) if act01_name else palette03
    return SourceAssets(sprites, actions, palette03, palette01)


def resolve_source(sprites, index: int):
    if type(index) is not int or not 0 <= index < len(sprites):
        return None
    seen: set[int] = set()
    current = index
    while True:
        if current in seen or not 0 <= current < len(sprites):
            return None
        seen.add(current)
        sprite = sprites[current]
        if sprite.linked_to is None:
            return current, sprite
        current = sprite.linked_to


def expected_rgba(source: SourceAssets, index: int):
    resolved = resolve_source(source.sprites, index)
    if resolved is None:
        return None
    _, sprite = resolved
    if sprite.pcx is None:
        return None
    palette = source.palette03 if sprite.group in EFFECT_GROUPS else source.palette01
    try:
        image = decode_pcx(sprite.pcx, palette if sprite.same_palette else None)
    except ValueError:
        return None
    return image.rgba, image.width, image.height


def source_key_matches(source: SourceAssets, index: int, sprite: dict) -> bool:
    if type(index) is not int or not 0 <= index < len(source.sprites):
        return False
    entry = source.sprites[index]
    return (entry.group, entry.image) == (sprite.get("group"), sprite.get("image"))


def has_color(rgba: bytes) -> bool:
    opaque = colored = 0
    for i in range(0, len(rgba), 4):
        if rgba[i + 3] == 0:
            continue
        opaque += 1
        if max(rgba[i], rgba[i + 1], rgba[i + 2]) > 32:
            colored += 1
    return opaque > 0 and colored * 5 >= opaque


def visible_diff_count(left: bytes, right: bytes) -> int:
    if len(left) != len(right):
        return max(len(left), len(right)) // 4 or 1
    count = 0
    for offset in range(0, len(left), 4):
        left_alpha, right_alpha = left[offset + 3], right[offset + 3]
        if left_alpha != right_alpha:
            count += 1
        elif left_alpha and left[offset:offset + 3] != right[offset:offset + 3]:
            count += 1
    return count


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
    first_sprite_index = {}
    for sprite in manifest["sprites"]:
        first_sprite_index.setdefault((sprite.get("group"), sprite.get("image")), sprite.get("index"))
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
    used = {name for name in used if name}

    from PIL import Image
    pages = {}
    stats_cache = {}

    def region_stats(sprite_index: int):
        if sprite_index in stats_cache:
            return stats_cache[sprite_index]
        sprite = sprites.get(sprite_index)
        if not sprite:
            stats_cache[sprite_index] = {"missing": True}
            return stats_cache[sprite_index]
        region = sprite["region"]
        page = region["page"]
        path = visual_dir / f"atlas-{page:03d}.png"
        if not path.is_file():
            stats_cache[sprite_index] = {"missing_atlas": path.name}
            return stats_cache[sprite_index]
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
        mismatch = None
        unresolved = False
        key_mismatch = False
        if opaque == 0:
            classification = "empty"
        if source is not None:
            key_mismatch = not source_key_matches(source, sprite_index, sprite)
            if key_mismatch:
                classification = "source_key_mismatch"
            expected = expected_rgba(source, sprite_index)
            if expected is None:
                unresolved = True
                classification = "source_unresolved"
            else:
                expected_bytes, width, height = expected
                if (width, height) != (region["w"], region["h"]):
                    mismatch = max(width, height) * max(width, height)
                    classification = "pixel_mismatch"
                else:
                    mismatch = visible_diff_count(crop.tobytes(), expected_bytes)
                    if mismatch:
                        if black == opaque and has_color(expected_bytes):
                            classification = "black_repairable"
                        else:
                            classification = "pixel_mismatch"
                    elif black == opaque:
                        classification = "source_black"
                    elif opaque == 0:
                        classification = "empty"
                    else:
                        classification = "ok"
        elif black == opaque and opaque:
            classification = "source_black"
        if opaque == 0:
            classification = "empty"
        if key_mismatch:
            classification = "source_key_mismatch"
        stats_cache[sprite_index] = {"opaque": opaque, "black": black, "classification": classification,
                                     "mismatchPixels": mismatch, "sourceKeyMismatch": key_mismatch,
                                     "sourceUnresolved": unresolved}
        return stats_cache[sprite_index]

    clip_issues = []
    source_black_allowed = []
    # Explicitly report binding references that point at undefined clips.
    for clip_name in sorted(used - set(clips)):
        clip_issues.append({"clip": clip_name, "issue": "missing_clip"})
    for clip_name in sorted(used & set(clips)):
        clip = clips[clip_name]
        action_number = clip["action"] if isinstance(clip, dict) else clip
        action = actions.get(action_number)
        if action is None:
            clip_issues.append({"clip": clip_name, "action": action_number, "issue": "action_missing"})
            continue
        missing_frames = blank_frames = 0
        sprite_classes = {}
        frame_issues = []
        for frame_number, frame in enumerate(action["frames"]):
            if frame["group"] < 0 or frame["image"] < 0:
                blank_frames += 1
                continue
            index = frame.get("sprite_index")
            if index is None:
                missing_frames += 1
                continue
            declared = (frame["group"], frame["image"])
            frame_sprite = sprites.get(index)
            if frame_sprite is not None:
                actual = (frame_sprite.get("group"), frame_sprite.get("image"))
                if actual != declared:
                    frame_issues.append({
                        "frame": frame_number, "issue": "frame_sprite_key_mismatch",
                        "sprite_index": index,
                        "declared": f"{declared[0]},{declared[1]}",
                        "actual": f"{actual[0]},{actual[1]}",
                    })
                first_index = first_sprite_index.get(declared)
                if first_index is not None and index != first_index:
                    frame_issues.append({
                        "frame": frame_number, "issue": "frame_sprite_not_first_index",
                        "sprite_index": index, "firstIndex": first_index,
                        "key": f"{declared[0]},{declared[1]}",
                    })
            if index not in sprite_classes:
                sprite_classes[index] = region_stats(index)
        bad = []
        for index, stats in sprite_classes.items():
            if stats is None or stats.get("missing") or stats.get("missing_atlas"):
                bad.append({"sprite_index": index, "issue": "missing_sprite"})
                continue
            sprite = sprites[index]
            key = f"{sprite['group']},{sprite['image']}"
            classification = stats["classification"]
            if stats.get("sourceKeyMismatch"):
                bad.append({"sprite_index": index, "key": key, "issue": "source_key_mismatch"})
            elif classification == "black_repairable":
                bad.append({"sprite_index": index, "key": key, "issue": "black_repairable",
                            "opaque": stats["opaque"], "black": stats["black"],
                            "mismatchPixels": stats["mismatchPixels"]})
            elif classification == "pixel_mismatch":
                bad.append({"sprite_index": index, "key": key, "issue": "pixel_mismatch",
                            "opaque": stats["opaque"], "black": stats["black"],
                            "mismatchPixels": stats["mismatchPixels"]})
            elif classification == "source_unresolved":
                bad.append({"sprite_index": index, "key": key, "issue": "source_unresolved"})
            elif classification == "empty":
                bad.append({"sprite_index": index, "issue": "empty_sprite"})
            elif classification == "source_black":
                source_black_allowed.append({"clip": clip_name, "action": action_number, "key": key})
        if missing_frames or blank_frames or bad or frame_issues:
            issue = {"clip": clip_name, "action": action_number,
                     "missingFrames": missing_frames, "blankFrames": blank_frames, "sprites": bad}
            if frame_issues:
                issue["frameIssues"] = frame_issues
            clip_issues.append(issue)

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
        for action in source.actions:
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
