"""Repair black effect silhouettes in the imported Terry atlas (E5).

The SFF effect sprites (Geyser, explosion, MAX flash) use the high palette bank
(indices 64..127). The character's default ACT (`act01.act`) leaves that bank black,
while the original effect palettes (`act03.act` and later) contain the real colours.
This tool re-decodes only sprites whose baked atlas region is fully opaque black and
replaces that region with the same sprite decoded through `act03.act`. Character
sprites and legitimately black pixels (no coloured alternative) are left untouched.

Usage:
  python tools/MvpEValidation/fix_effect_palette.py [--write]
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "MugenImporter"))

from mugen_importer.pcx import decode_pcx, read_act  # noqa: E402
from mugen_importer.sff import read_sff  # noqa: E402

SFF = ROOT / "local-mugen" / "stage26-native-engine" / "engine" / "chars" / "terry" / "B1.5泰利（98版）" / "Terry.sff"
ACT = SFF.parent / "act" / "act03.act"
PROFILES = (
    "terry98-mvp-d-default",
    "terry98-mvp-d-mode2",
)

# Only the original energy/explosion effect groups are eligible. Ordinary black
# silhouettes (shadows, hit masks) are intentionally left untouched.
EFFECT_GROUPS = {
    3001, 3010, 3011, 3201, 3202, 3210, 3211, 3212,
    7000, 7001, 7005, 7006, 7010, 7011,
}


def require(condition: bool, message: str) -> None:
    if not condition:
        raise SystemExit(message)


def decode_sprite(sprites, index: int, palette: bytes | None):
    sprite = sprites[index]
    if sprite.linked_to is not None:
        return decode_sprite(sprites, sprite.linked_to, palette)
    if sprite.pcx is None:
        return None
    return decode_pcx(sprite.pcx, palette)


def _counts(rgba: bytes) -> tuple[int, int]:
    opaque = 0
    colored = 0
    for i in range(0, len(rgba), 4):
        if rgba[i + 3] == 0:
            continue
        opaque += 1
        if max(rgba[i], rgba[i + 1], rgba[i + 2]) > 32:
            colored += 1
    return opaque, colored


def is_black_silhouette(rgba: bytes) -> bool:
    opaque, colored = _counts(rgba)
    return opaque > 0 and colored == 0


def has_color(rgba: bytes) -> bool:
    opaque, colored = _counts(rgba)
    return opaque > 0 and colored * 5 >= opaque


def patch_profile(folder: str, sprites, palette: bytes, write: bool) -> list[str]:
    from PIL import Image

    directory = ROOT / "data" / "characters" / folder
    manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8-sig"))
    entries = manifest["sprites"]
    pages: dict[int, Image.Image] = {}
    changes: list[str] = []
    for entry in entries:
        index = entry.get("index")
        if index is None or entry.get("same_palette") is False:
            continue
        if entry.get("group") not in EFFECT_GROUPS:
            continue
        region = entry["region"]
        page = region["page"]
        if page not in pages:
            pages[page] = Image.open(directory / f"atlas-{page:03d}.png").convert("RGBA")
        atlas = pages[page]
        box = (region["x"], region["y"], region["x"] + region["w"], region["y"] + region["h"])
        current = atlas.crop(box)
        if not is_black_silhouette(current.tobytes()):
            continue
        repaired = decode_sprite(sprites, index, palette)
        if repaired is None or not has_color(repaired.rgba) or (repaired.width, repaired.height) != (region["w"], region["h"]):
            continue
        atlas.paste(Image.frombytes("RGBA", (repaired.width, repaired.height), repaired.rgba), box[:2])
        changes.append(f"{folder}: recoloured sprite {entry['group']},{entry['image']} page {page}")
    if write:
        for page, image in pages.items():
            image.save(directory / f"atlas-{page:03d}.png")
    return changes


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    require(SFF.exists(), f"missing original SFF: {SFF}")
    require(ACT.exists(), f"missing effect palette: {ACT}")
    sprites = read_sff(SFF.read_bytes())
    palette = read_act(ACT.read_bytes())
    changes: list[str] = []
    for folder in PROFILES:
        changes += patch_profile(folder, sprites, palette, args.write)
    for change in changes:
        print(change)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
