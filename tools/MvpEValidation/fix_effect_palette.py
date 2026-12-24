"""Repair effect-palette sprites baked with the character-only ACT (act01).

The source Terry SFF stores shared-palette effect sprites with palette indices in
the effect bank (16..111).  The character's default ACT (`act01.act`) only defines
the character bank (0..14), so a legacy import through that ACT turns effect
pixels into opaque black or black holes.  The original package's `act03.act`
defines both banks and is the reviewed effect palette.

This tool decodes every eligible effect sprite from the authorized original ZIP
(or an extracted SFF fallback), verifies the manifest against the source package
fingerprint, sprite key/index, link ownership, shared atlas regions, palette
policy and region bounds, then rewrites only the decoded visible pixels that
differ.  Character sprites, independent-palette sprites and source-black pixels
(no colour in act03, e.g. group 1021 frame 0) are left untouched.  Any
inconsistency rejects the whole profile before a single atlas byte is written.

Usage:
  python tools/MvpEValidation/fix_effect_palette.py [--write]
"""

from __future__ import annotations

import argparse
import hashlib
import io
import json
import sys
import zipfile
from collections import defaultdict
from dataclasses import dataclass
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


class AssetIntegrityError(ValueError):
    """The manifest no longer matches the verified source package."""


@dataclass(frozen=True)
class Source:
    sprites: list
    palette: bytes
    zip_sha256: str | None
    sff_sha256: str
    act_sha256: str


def require(condition: bool, message: str) -> None:
    if not condition:
        raise AssetIntegrityError(message)


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def load_source(zip_path=None, sff_path=None, act_path=None,
                trusted_act_sha256: str | None = None) -> Source:
    zip_path = Path(zip_path) if zip_path is not None else ZIP
    if zip_path.exists():
        zip_bytes = zip_path.read_bytes()
        with zipfile.ZipFile(io.BytesIO(zip_bytes)) as archive:
            names = archive.namelist()
            sff_members = [n for n in names if n.lower().endswith("terry.sff") and not n.endswith("/")]
            act_members = [n for n in names
                           if n.lower().endswith("act/act03.act") and not n.endswith("/")]
            require(len(sff_members) == 1, f"expected one Terry.sff in {zip_path}")
            require(len(act_members) == 1, f"expected one act/act03.act in {zip_path}")
            sff_bytes = archive.read(sff_members[0])
            act_bytes = archive.read(act_members[0])
        return Source(read_sff(sff_bytes), read_act(act_bytes), sha256(zip_bytes),
                      sha256(sff_bytes), sha256(act_bytes))
    sff_path = Path(sff_path) if sff_path is not None else SFF
    act_path = Path(act_path) if act_path is not None else ACT
    require(sff_path.exists(), f"missing authorized source ZIP or SFF: {zip_path}")
    require(act_path.exists(), f"missing effect palette: {act_path}")
    sff_bytes = sff_path.read_bytes()
    act_bytes = act_path.read_bytes()
    computed_act = sha256(act_bytes)
    require(trusted_act_sha256 is not None,
            "unpacked SFF fallback requires a trusted --act03-sha256 fingerprint; refusing")
    require(trusted_act_sha256.strip().lower() == computed_act,
            f"fallback act03 hash {computed_act} does not match trusted fingerprint")
    return Source(read_sff(sff_bytes), read_act(act_bytes), None,
                  sha256(sff_bytes), computed_act)


def verify_source_identity(manifest: dict, source: Source, folder: str) -> None:
    fingerprints = manifest.get("sources")
    require(isinstance(fingerprints, dict), f"{folder}: manifest missing source fingerprints")
    require(fingerprints.get("sff_sha256") == source.sff_sha256,
            f"{folder}: SFF fingerprint does not match manifest")
    if source.zip_sha256 is not None:
        require(fingerprints.get("zip_sha256") == source.zip_sha256,
                f"{folder}: ZIP fingerprint does not match manifest")


def region_key(entry: dict, folder: str) -> tuple[int, int, int, int, int]:
    region = entry.get("region")
    require(isinstance(region, dict), f"{folder}: sprite missing region: {entry.get('group')},{entry.get('image')}")
    values = tuple(region.get(k) for k in ("page", "x", "y", "w", "h"))
    require(all(type(v) is int for v in values),
            f"{folder}: malformed region for {entry.get('group')},{entry.get('image')}: {region}")
    page, x, y, width, height = values
    require(page >= 0 and x >= 0 and y >= 0 and width > 0 and height > 0,
            f"{folder}: out-of-range region for {entry.get('group')},{entry.get('image')}: {region}")
    return values


def resolve_chain(sprites, index, folder: str) -> tuple[int, object, list]:
    """Follow SFF v1 links and return (final_index, final_sprite, chain_sprites)."""
    seen: set[int] = set()
    chain = []
    current = index
    while True:
        require(type(current) is int and 0 <= current < len(sprites),
                f"{folder}: sprite index {current} outside source SFF")
        require(current not in seen, f"{folder}: cyclic sprite link at {current}")
        seen.add(current)
        sprite = sprites[current]
        require(sprite.group in EFFECT_GROUPS,
                f"{folder}: sprite {index} resolves to non-effect group {sprite.group},{sprite.image}")
        require(sprite.same_palette is True,
                f"{folder}: sprite {index} resolves to independent-palette group {sprite.group},{sprite.image}")
        chain.append(sprite)
        if sprite.linked_to is None:
            return current, sprite, chain
        current = sprite.linked_to


def visible_equal(left: bytes, right: bytes) -> bool:
    if len(left) != len(right):
        return False
    for offset in range(0, len(left), 4):
        left_alpha, right_alpha = left[offset + 3], right[offset + 3]
        if left_alpha != right_alpha:
            return False
        if left_alpha and left[offset:offset + 3] != right[offset:offset + 3]:
            return False
    return True


def plan_profile(folder: str, source: Source, root: Path = ROOT):
    """Validate one profile and return (changes, pending atlas images)."""
    from PIL import Image

    directory = root / "data" / "characters" / folder
    manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8-sig"))
    verify_source_identity(manifest, source, folder)
    entries = manifest.get("sprites")
    require(isinstance(entries, list) and entries, f"{folder}: manifest has no sprites")

    source_sprites = source.sprites
    region_owners: dict[tuple[int, int, int, int, int], list[dict]] = defaultdict(list)
    regions_by_page: dict[int, set[tuple[int, int, int, int, int]]] = defaultdict(set)
    for entry in entries:
        region = region_key(entry, folder)
        region_owners[region].append(entry)
        regions_by_page[region[0]].add(region)

    first_index: dict[tuple[int, int], int] = {}
    for index, sprite in enumerate(source_sprites):
        first_index.setdefault((sprite.group, sprite.image), index)

    pages: dict[int, Image.Image] = {}
    planned: dict[tuple[int, int, int, int, int], bytes] = {}
    changes: list[str] = []

    for entry in entries:
        if entry.get("group") not in EFFECT_GROUPS or entry.get("same_palette") is not True:
            continue
        index = entry.get("index")
        require(type(index) is int and 0 <= index < len(source_sprites),
                f"{folder}: sprite {entry.get('group')},{entry.get('image')} index {index} outside source SFF")
        sprite = source_sprites[index]
        key = (entry["group"], entry["image"])
        require((sprite.group, sprite.image) == key,
                f"{folder}: source index {index} is {sprite.group},{sprite.image}, "
                f"manifest expects {key[0]},{key[1]}")
        require(index == first_index.get(key),
                f"{folder}: source index {index} is not the first {key[0]},{key[1]} (expected {first_index.get(key)})")
        require(entry.get("link") == sprite.linked_to,
                f"{folder}: manifest link {entry.get('link')} != source link {sprite.linked_to} for {key}")
        require(sprite.same_palette is True,
                f"{folder}: manifest palette flag disagrees with source for {key}")

        final_index, final_sprite, _ = resolve_chain(source_sprites, index, folder)
        region = region_key(entry, folder)
        _, x, y, width, height = region
        for other in sorted(regions_by_page[region[0]]):
            if other == region:
                continue
            _, other_x, other_y, other_width, other_height = other
            if x < other_x + other_width and other_x < x + width and \
                    y < other_y + other_height and other_y < y + height:
                raise AssetIntegrityError(
                    f"{folder}: atlas region {region} overlaps {other} without a valid link; refusing to patch")
        for owner in region_owners[region]:
            owner_key = (owner.get("group"), owner.get("image"))
            require(owner.get("group") in EFFECT_GROUPS and owner.get("same_palette") is True,
                    f"{folder}: shared atlas region {region} also owns non-effect sprite "
                    f"{owner_key[0]},{owner_key[1]}")
            owner_index = owner.get("index")
            require(type(owner_index) is int and 0 <= owner_index < len(source_sprites),
                    f"{folder}: shared region owner {owner_key} index {owner_index} invalid")
            owner_sprite = source_sprites[owner_index]
            require((owner_sprite.group, owner_sprite.image) == owner_key,
                    f"{folder}: shared region owner {owner_key} index {owner_index} is "
                    f"{owner_sprite.group},{owner_sprite.image}")
            require(owner.get("link") == owner_sprite.linked_to,
                    f"{folder}: shared region owner {owner_key} link mismatch")
            owner_final, _, _ = resolve_chain(source_sprites, owner_index, folder)
            require(owner_final == final_index,
                    f"{folder}: shared atlas region {region} owners resolve to different sprites")
        if region in planned:
            continue

        decoded = decode_pcx(final_sprite.pcx, source.palette) if final_sprite.pcx is not None else None
        require(decoded is not None, f"{folder}: cannot decode source sprite {key}")
        page, x, y, width, height = region
        require((decoded.width, decoded.height) == (width, height),
                f"{folder}: region size {width}x{height} != source {decoded.width}x{decoded.height} for {key}")
        atlas_path = directory / f"atlas-{page:03d}.png"
        require(atlas_path.is_file(), f"{folder}: missing atlas page {atlas_path.name}")
        if page not in pages:
            pages[page] = Image.open(atlas_path).convert("RGBA")
        atlas = pages[page]
        require(x + width <= atlas.width and y + height <= atlas.height,
                f"{folder}: region {region} outside atlas-{page:03d}.png bounds")
        current = atlas.crop((x, y, x + width, y + height)).tobytes()
        if visible_equal(current, decoded.rgba):
            continue
        planned[region] = decoded.rgba
        changes.append(f"{folder}: recoloured sprite {entry['group']},{entry['image']} page {page}")

    if not changes:
        return changes, []
    for (page, x, y, width, height), rgba in planned.items():
        pages[page].paste(Image.frombytes("RGBA", (width, height), rgba), (x, y))
    return changes, [(directory / f"atlas-{page:03d}.png", pages[page])
                     for page in sorted({region[0] for region in planned})]


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true")
    parser.add_argument("--act03-sha256", default=None,
                        help="trusted SHA-256 for act03.act when using the unpacked SFF fallback")
    args = parser.parse_args()
    changes: list[str] = []
    outputs: list[tuple[Path, object]] = []
    try:
        source = load_source(trusted_act_sha256=args.act03_sha256)
        for folder in PROFILES:
            folder_changes, pending = plan_profile(folder, source)
            changes += folder_changes
            outputs += pending
    except AssetIntegrityError as error:
        raise SystemExit(f"refusing to repair: {error}") from error
    for change in changes:
        print(change)
    if args.write:
        for path, image in outputs:
            image.save(path)
    print(f"{len(changes)} changes" + ("" if args.write else " (dry run)"))


if __name__ == "__main__":
    main()
