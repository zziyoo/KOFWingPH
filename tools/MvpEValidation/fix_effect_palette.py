"""Repair effect-palette sprites baked with the character-only ACT (act01).

The source Terry SFF stores shared-palette effect sprites with palette indices in
the effect bank (16..111).  The character's default ACT (`act01.act`) only defines
the character bank (0..14), so a legacy import through that ACT turns effect
pixels into opaque black or black holes.  The original package's `act03.act`
defines both banks and is the reviewed effect palette.

This tool decodes every sprite in the known energy/explosion effect groups from
the authorized original ZIP (or an extracted SFF fallback) and rewrites only the
atlas regions whose decoded RGBA differs.  Character sprites, independent-palette
sprites and source-black pixels (no colour in act03, e.g. group 1021 frame 0)
are left untouched.

Usage:
  python tools/MvpEValidation/fix_effect_palette.py [--write]
"""

from __future__ import annotations

import argparse
import json
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "MugenImporter"))

from mugen_importer.pcx import decode_pcx, read_act  # noqa: E402
from mugen_importer.sff import read_sff  # noqa: E402

ZIP = ROOT / "local-mugen" / "terry.zip"
SFF = ROOT / "local-mugen" / "stage26-native-engine" / "engine" / "chars" / "terry" / "B1.5泰利（98版）" / "Terry.sff"
ACT = SFF.parent / "act" / "act03.act"
PROFILES = (
    "terry98-mvp-d-default",
    "terry98-mvp-d-mode2",
)

# Only the original energy/explosion effect groups are eligible.  Group 3210 is
# character animation (Terry in Buster Wolf) and must keep the character ACT;
# independent palette banks (same_palette false, e.g. 7000) are skipped below.
EFFECT_GROUPS = {
    1010, 1020, 1021, 1101, 1102, 1410, 1701,
    3001, 3010, 3011, 3201, 3202, 3211, 3212, 7001, 7010, 7011,
}


def require(condition: bool, message: str) -> None:
    if not condition:
        raise SystemExit(message)


def load_source():
    if ZIP.exists():
        with zipfile.ZipFile(ZIP) as archive:
            sff_members = [n for n in archive.namelist()
                           if n.lower().endswith("terry.sff") and not n.endswith("/")]
            act_members = [n for n in archive.namelist()
                           if n.lower().endswith("act/act03.act") and not n.endswith("/")]
            require(len(sff_members) == 1, f"expected one Terry.sff in {ZIP}")
            require(len(act_members) == 1, f"expected one act/act03.act in {ZIP}")
            return read_sff(archive.read(sff_members[0])), read_act(archive.read(act_members[0]))
    require(SFF.exists(), f"missing authorized source ZIP or SFF: {ZIP}")
    require(ACT.exists(), f"missing effect palette: {ACT}")
    return read_sff(SFF.read_bytes()), read_act(ACT.read_bytes())


def decode_sprite(sprites, index: int, palette: bytes | None):
    sprite = sprites[index]
    if sprite.linked_to is not None:
        return decode_sprite(sprites, sprite.linked_to, palette)
    if sprite.pcx is None:
        return None
    return decode_pcx(sprite.pcx, palette)


def has_color(rgba: bytes) -> bool:
    opaque = colored = 0
    for i in range(0, len(rgba), 4):
        if rgba[i + 3] == 0:
            continue
        opaque += 1
        if max(rgba[i], rgba[i + 1], rgba[i + 2]) > 32:
            colored += 1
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
        repaired = decode_sprite(sprites, index, palette)
        if repaired is None or (repaired.width, repaired.height) != (region["w"], region["h"]):
            continue
        if not has_color(repaired.rgba):
            continue  # source-black pixel (no colour palette exists); keep it
        current = atlas.crop(box)
        if current.tobytes() == repaired.rgba:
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
    sprites, palette = load_source()
    changes: list[str] = []
    for folder in PROFILES:
        changes += patch_profile(folder, sprites, palette, args.write)
    for change in changes:
        print(change)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
