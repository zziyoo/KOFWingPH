"""Verify a MUGEN import against SFF v1 indices and emit small, non-pixel descriptors."""
from __future__ import annotations

import argparse
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "MugenImporter"))
from mugen_importer.pcx import decode_pcx, read_act
from mugen_importer.sff import read_sff

# Use the bounded importer itself as an index decoder. An identity ramp makes
# each channel the original index, even where several source colours coincide.
RAMP = bytes(i // 3 for i in range(768))


def require(valid, message):
    if not valid:
        raise ValueError(message)


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def source_files(directory):
    return {digest(p): p for p in directory.rglob("*")
            if p.is_file() and p.suffix.lower() in (".sff", ".act")}


def canonical(image):
    """Godot fixes RGB at transparent edges. Only those three bytes may differ."""
    result = image.convert("RGBA")
    result.paste((0, 0, 0, 0), mask=result.getchannel("A").point([255] + [0] * 255))
    return result


def clip_sprites(binding, manifest, sprites):
    keys, actions = {}, {}
    entries = manifest["sprites"]
    require(len(entries) == len(sprites), "SFF sprite count mismatch")
    for i, (entry, sprite) in enumerate(zip(entries, sprites)):
        key = (sprite.group, sprite.image)
        keys.setdefault(key, i)
        require(entry["index"] == i and (entry["group"], entry["image"]) == key
                and entry["link"] == sprite.linked_to and entry["same_palette"] == sprite.same_palette,
                f"sprite {i}: SFF identity mismatch")
        if sprite.linked_to is not None:
            require(entry["region"] == entries[sprite.linked_to]["region"], f"sprite {i}: broken link")
    for action in manifest["actions"]:
        if action["frames"]:
            actions.setdefault(action["action"], action["frames"])
    clips = {}
    for name, spec in binding["clips"].items():
        ids = set()
        # Empty AIR actions have no renderable frames in MugenSpriteVisual.
        for frame in actions.get(spec["action"], ()):
            key = frame["group"], frame["image"]
            i = frame["sprite_index"]
            if min(key) < 0 and i is None:
                continue
            require(type(i) is int and keys.get(key) == i, f"{name}: bad frame {key} -> {i}")
            ids.add(i)
        if ids:
            clips[name] = ids
    return clips


def domains(binding, clips, sprites, profile):
    """Follow actual clip bindings. Never infer a sprite's role from RGB or a fighter name."""
    fx = {effect["clip"] for events in binding.get("effects", {}).values() for effect in events}
    fx.update(name for name in clips if name.startswith(("projectile_", "projectileEnd_")))
    body = {i for name, ids in clips.items() if name not in fx for i in ids}
    yield {"id": "body", "label": "Body", "labelZh": "身体"}, body, "idle", False
    effects = {i for name in fx for i in clips.get(name, ())}
    groups = sorted({sprites[i].group for i in effects})
    # No semantic declarations? Offer numbered, verifiable source groups only.
    specs = profile.get("effects", [
        {"id": f"fx-{g}", "groups": [g], "label": f"FX {g}", "labelZh": f"特效 {g}"}
        for g in groups
    ])
    assigned = set()
    for spec in specs:
        ids = {i for i in effects if sprites[i].group in spec["groups"]}
        if not ids:
            continue
        require(ids.isdisjoint(assigned), f"{spec['id']}: duplicate effect sprite")
        assigned.update(ids)
        clip = max(sorted(fx), key=lambda n: len(clips.get(n, set()) & ids))
        yield spec, ids, clip, True
    if effects - assigned:
        print("  locked effect groups:", sorted({sprites[i].group for i in effects - assigned}))


def verify_frame(sprite, palette, region, image):
    # For an independent PCX, keep the validated palette trailer out of
    # the RLE stream. A shared PCX has no mandatory trailer to strip.
    decoded = decode_pcx(sprite.pcx if sprite.same_palette else sprite.pcx[:-769], RAMP)
    x, y, w, h = (region[k] for k in ("x", "y", "w", "h"))
    require(all(type(v) is int for v in (x, y, w, h))
            and (w, h) == (decoded.width, decoded.height)
            and x >= 0 and y >= 0 and x + w <= image.width and y + h <= image.height,
            "invalid atlas region or dimensions")
    indices = decoded.rgba[::4]
    indexed = Image.frombytes("P", (w, h), indices)
    indexed.putpalette(palette)
    indexed.info["transparency"] = 0
    expected = canonical(indexed)
    actual = image.crop((x, y, x + w, y + h))
    require(actual.tobytes() == expected.tobytes(),
            f"source/atlas RGBA mismatch at {sprite.group},{sprite.image}")
    return {i: "#" + palette[3*i:3*i+3].hex().upper() for i in set(indices) if i}


def make_bank(spec, ids, clip, effect, tables, declared=None):
    # Test against *all* observed source indices, including locked/unlisted
    # ones. A unique RGB in an edited subset alone proves nothing.
    by_index, by_color = defaultdict(set), defaultdict(set)
    for table in tables:
        for i, color in table.items():
            by_index[i].add(color)
            by_color[color].add(i)
    safe = {i: c for c, indices in by_color.items() for i in indices
            if len(indices) == len(by_index[i]) == 1 and i not in spec.get("locked", ())}
    if declared is None:
        # Descending luminance, then index, for unlabelled ramps.
        def lightness(i):
            r, g, b = bytes.fromhex(safe[i][1:])
            return -(2126*r + 7152*g + 722*b), i
        declared = [{"label": spec["label"], "labelZh": spec["labelZh"],
                     "indices": sorted(safe, key=lightness)}]
    used = [i for group in declared for i in group["indices"]]
    require(all(type(i) is int for i in used) and len(set(used)) == len(used) and set(used) <= safe.keys(),
            f"{spec['id']}: ambiguous, missing or duplicate editable index")
    if not used:
        print(f"  {spec['id']}: no reversible indices, unavailable")
        return None
    print(f"  {spec['id']}: {len(ids)} sprites; {len(used)} editable; "
          f"locked {sorted(by_index.keys() - set(used))}")
    return {"id": spec["id"], "effect": effect, "clip": clip, "sprites": sorted(ids),
            "colors": {str(i): safe[i] for i in sorted(used)}, "groups": declared}


def restrict_forms(banks, forms, binding, clips):
    """A shared visual may bind several move sets. Follow the same clip names
    as EffectVisualLayer and ProjectileVisualLayer for each actual fighter."""
    reachable = {}
    for fighter in forms:
        names = set()
        for move in fighter["moves"]:
            names.update(e["clip"] for e in binding.get("effects", {}).get(move["moveId"], ()))
            for projectile in move.get("projectiles", ()):
                name = projectile["projectileTypeId"]
                names.update(("projectile_" + name, "projectileEnd_" + name))
        reachable[fighter["fighterId"]] = {i for n in names for i in clips.get(n, ())}

    result = []
    for bank in banks:
        if bank["effect"] and reachable:
            ids = set(bank["sprites"])
            owners = []
            for fighter, frames in reachable.items():
                if ids.isdisjoint(frames):
                    continue
                require(ids <= frames, f"{fighter}: split partly supported effect bank {bank['id']}")
                owners.append(fighter)
            if not owners:
                print(f"  {bank['id']}: no bound moves, unavailable")
                continue
            if len(owners) < len(reachable):
                bank = {**bank, "fighterIds": sorted(owners)}
                print(f"  {bank['id']}: limited to {owners}")
        result.append(bank)
    return result


def generate(folder, sources, profiles=Path(__file__).with_name("profiles"), forms=()):
    manifest_path, binding_path = folder / "manifest.json", folder / "binding.json"
    manifest, binding = read_json(manifest_path), read_json(binding_path)
    require(binding["visualId"] == folder.name, "visual ID mismatch")
    fingerprints = manifest["sources"]
    sff_hash = fingerprints["sff_sha256"]
    require(re.fullmatch(r"[a-f0-9]{64}", sff_hash), "invalid SFF fingerprint")
    profile_path = profiles / f"{sff_hash}.json"
    profile = read_json(profile_path) if profile_path.is_file() else {}

    def load(key):
        require(key in sources and digest(sources[key]) == key, f"missing or stale source {key}")
        return sources[key].read_bytes()

    sprites = read_sff(load(sff_hash))
    act = read_act(load(fingerprints["act_sha256"])) if fingerprints.get("act_sha256") else None
    effect_act = read_act(load(profile["effectActSha256"])) if "effectActSha256" in profile else act
    clips = clip_sprites(binding, manifest, sprites)
    entries = manifest["sprites"]
    # Reproduce the importer's legacy and character policies. Linked sprites
    # reuse the referenced region and palette, not the most recent ACT.
    policy = manifest["options"].get("palette_policy", "legacy")
    require(policy in ("legacy", "character"), "unknown palette policy")
    native, resolved = [], []
    previous = None
    for i, sprite in enumerate(sprites):
        target = i if sprite.linked_to is None else resolved[sprite.linked_to]
        if target == i and not sprite.same_palette:
            require(len(sprite.pcx) >= 897 and sprite.pcx[-769] == 12, f"{i}: missing PCX palette")
            previous = sprite.pcx[-768:]
        resolved.append(target)
        native.append(previous if target == i else native[target])
    body_palette = next((native[i] for i, s in enumerate(sprites) if (s.group, s.image) == (0, 0)), None)
    pages, banks = {}, []
    for spec, ids, clip, effect in domains(binding, clips, sprites, profile):
        require(clip in clips and clips[clip] & ids, f"missing preview clip {clip}")
        tables = []
        for i in sorted({resolved[x] for x in ids}):
            region, sprite = entries[i]["region"], sprites[i]
            page = region["page"]
            require(type(page) is int and 0 <= page <= 10000, f"{i}: invalid atlas page")
            if page not in pages:
                with Image.open(folder / f"atlas-{page:03}.png") as source:
                    pages[page] = canonical(source)
            external = effect_act if effect else act
            use_act = sprite.same_palette if policy == "legacy" else native[i] == body_palette
            palette = external if use_act and external else native[i]
            require(palette is not None, f"{i}: no source palette")
            tables.append(verify_frame(sprite, palette, region, pages[page]))
        bank = make_bank(spec, ids, clip, effect, tables, None if effect else profile.get("body"))
        if bank:
            banks.append(bank)
    banks = restrict_forms(banks, forms, binding, clips)
    require(any(not bank["effect"] for bank in banks), "no reversible body indices")
    require(len({b["id"] for b in banks}) == len(banks), "duplicate bank")
    return {"schemaVersion": 1, "visualId": folder.name,
            "manifestSha256": digest(manifest_path),
            "bindingSha256": sha256(binding_path.read_bytes().replace(b"\r\n", b"\n")).hexdigest(),
            "atlasSha256": {str(p): sha256(image.tobytes()).hexdigest() for p, image in sorted(pages.items())},
            "banks": banks}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("sources", type=Path, help="directory containing unpacked SFF/ACT files")
    parser.add_argument("--visual", action="append", help="restrict to specific visual ID(s)")
    parser.add_argument("--write", action="store_true", help="write descriptors instead of checking")
    args = parser.parse_args()
    data = ROOT / "data"
    sources = source_files(args.sources)
    roster = read_json(data / "roster.json")["characters"]
    ids = args.visual or sorted({e["visualId"] for e in roster if not e.get("hidden")})
    generated = {}
    for visual in ids:
        require(re.fullmatch(r"[a-zA-Z0-9_-]+", visual), "invalid visual ID")
        print(visual)
        folder = data / "characters" / visual
        if not (folder / "manifest.json").is_file():
            folder = data / "imported-characters" / visual
        forms = []
        for entry in roster:
            if entry["visualId"] != visual:
                continue
            path = ROOT / entry["fighterPath"].removeprefix("res://")
            require(path.resolve().is_relative_to(data.resolve()), f"invalid fighter path: {path}")
            fighter = read_json(path)
            require(fighter["fighterId"] == entry["fighterId"], f"wrong fighter: {path}")
            forms.append(fighter)
        descriptor = generate(folder, sources, forms=forms)
        generated[data / "palettes" / f"{visual}.json"] = descriptor
    for path, descriptor in generated.items():
        if args.write:
            path.parent.mkdir(parents=True, exist_ok=True)
            text = json.dumps(descriptor, ensure_ascii=False, indent=2)
            # Keep long index lists on one line; do not emit any pixel planes.
            text = re.sub(r"\[\s*(\d+(?:,\s*\d+)*)\s*\]",
                          lambda m: "[" + " ".join(m[1].split()) + "]", text)
            path.write_text(text + "\n", encoding="utf-8", newline="\n")
        else:
            require(read_json(path) == descriptor, f"{path}: stale or altered descriptor")


if __name__ == "__main__":
    main()
