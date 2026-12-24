"""Restore presentation bindings for already-imported Terry effect clips.

Keeps the byte-stable one-line-per-section binding.json layout used by the
current formal profiles.  Only visual bindings change; combat JSON, commands,
damage rules and the shared BattleCore are untouched.

- Both modes: Buster Wolf rush (3200/3250) source AnimElem 11 spawns Explod
  animations 3201 and 3202.  The clips already exist in binding.json but were
  not referenced by `effects`; bind them at tick 35 with source durations.
- Mode 2 (shared by mode 1): source State 1075 plays Explod 1075 when the power
  wave projectile ends.  Strong wave already maps it; weak wave uses the same
  action and now gets its own optional projectileEnd clip.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PROFILES = ("terry98-mvp-d-default", "terry98-mvp-d-mode2")
BUSTER_MOVES = ("TerryPowerBusterWolf3200", "TerryMaxBusterWolf3250")
BUSTER_EFFECTS = (
    {"clip": "buster_burst", "duration": 20, "layer": 46, "offsetX": 0, "offsetY": 0, "tick": 35},
    {"clip": "buster_burst_b", "duration": 28, "layer": 47, "offsetX": 0, "offsetY": 0, "tick": 35},
)
WEAK_END_CLIP = "projectileEnd_TerryPowerWave1070"
WEAK_END_BINDING = {"action": 1075, "clock": "phase", "loop": False}


def format_binding(document: dict, template: bytes | str | None = None) -> bytes:
    """Serialize in the one-line-per-section layout, preserving the input newline style."""
    if template is None:
        newline = "\r\n"
        trailing = "\r\n"
    else:
        raw = template.encode("utf-8") if isinstance(template, str) else template
        newline = "\r\n" if b"\r\n" in raw else "\n"
        trailing = newline if raw.endswith((b"\n", b"\r")) else ""
    lines = ["{"]
    items = list(document.items())
    for index, (key, value) in enumerate(items):
        encoded = json.dumps(value, ensure_ascii=False, separators=(",", ":"))
        lines.append("  " + json.dumps(key, ensure_ascii=False) + ": " + encoded +
                     ("," if index < len(items) - 1 else ""))
    lines.append("}")
    return (newline.join(lines) + trailing).encode("utf-8")


def apply_bindings(profile: str, document: dict, mode: str) -> list[str]:
    changes: list[str] = []
    clips = document["clips"]
    effects = document.setdefault("effects", {})
    for move in BUSTER_MOVES:
        entries = effects.setdefault(move, [])
        present = {entry["clip"] for entry in entries}
        for effect in BUSTER_EFFECTS:
            if effect["clip"] not in present:
                entries.append(dict(effect))
                changes.append(f"{profile}: effects[{move}] += {effect['clip']}@{effect['tick']}")
    # Keep effect entries in authored tick order (stable for already ordered lists).
    for move in BUSTER_MOVES:
        effects[move] = sorted(effects[move], key=lambda entry: entry["tick"])
    if mode == "mode2" and WEAK_END_CLIP not in clips:
        for required in ("projectile_TerryPowerWave1070", "projectile_TerryStrongPowerWave1070"):
            if required not in clips:
                raise SystemExit(f"{profile}: missing prerequisite clip {required}")
        clips[WEAK_END_CLIP] = dict(WEAK_END_BINDING)
        changes.append(f"{profile}: clips += {WEAK_END_CLIP} -> action 1075")
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    changes: list[str] = []
    outputs: list[tuple[Path, bytes]] = []
    for profile in PROFILES:
        path = ROOT / "data" / "characters" / profile / "binding.json"
        raw = path.read_bytes()
        document = json.loads(raw.decode("utf-8"))
        if format_binding(document, raw) != raw:
            raise SystemExit(f"{path}: input layout differs; refusing to rewrite")
        changes += apply_bindings(profile, document, profile.rsplit("-", 1)[-1])
        outputs.append((path, format_binding(document, raw)))
    for change in changes:
        print(change)
    if args.write:
        for path, data in outputs:
            path.write_bytes(data)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
