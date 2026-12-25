"""Regression tests for the R19-P Terry asset repair helpers."""
from __future__ import annotations

import hashlib
import json
import struct
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "R19P"))
sys.path.insert(0, str(ROOT / "tools" / "MvpEValidation"))

import apply_asset_bindings as bindings  # noqa: E402
import audit_terry_assets as audit  # noqa: E402
import fix_effect_palette as palette  # noqa: E402


def load_binding(profile: str):
    path = ROOT / "data" / "characters" / profile / "binding.json"
    raw = path.read_bytes()
    return raw, json.loads(raw.decode("utf-8"))


def palette_bytes(**colors) -> bytes:
    pal = bytearray(768)
    for index, color in colors.items():
        offset = int(index.removeprefix("i")) * 3
        pal[offset:offset + 3] = bytes(color)
    return bytes(pal)


def shared_pcx(indices: list[int], width: int = 2, height: int = 2) -> bytes:
    header = bytearray(128)
    header[0] = 10
    header[1] = 5
    header[2] = 1
    header[3] = 8
    struct.pack_into("<HHHH", header, 4, 0, 0, width - 1, height - 1)
    header[65] = 1
    struct.pack_into("<H", header, 66, width)
    return bytes(header) + bytes(indices)


def sprite(group: int, image: int, pixels: list[int] | None, same_palette: bool = True,
           linked_to: int | None = None):
    return SimpleNamespace(group=group, image=image, x=0, y=0, linked_to=linked_to,
                           same_palette=same_palette,
                           pcx=shared_pcx(pixels) if pixels is not None else None)


def entry(index: int, group: int, image: int, region: dict, link=None, same_palette=True):
    return {"index": index, "group": group, "image": image, "origin_x": 0, "origin_y": 0,
            "link": link, "same_palette": same_palette, "region": region}


def write_profile(root: Path, folder: str, manifest: dict, atlas: Image.Image | None = None):
    directory = root / "data" / "characters" / folder
    directory.mkdir(parents=True, exist_ok=True)
    (directory / "manifest.json").write_text(json.dumps(manifest), encoding="utf-8")
    if atlas is not None:
        atlas.save(directory / "atlas-000.png")


def source_assets(sprites, palette03, palette01=None, actions=None):
    return palette.Source(sprites, palette03, "zip", "sff", "act")


REGION = {"page": 0, "x": 0, "y": 0, "w": 2, "h": 2}
PAL03_RED = palette_bytes(i1=(255, 0, 0))
PAL01_BLUE = palette_bytes(i1=(0, 0, 255))


class BindingRepairTests(unittest.TestCase):
    def test_layout_roundtrip_is_byte_stable(self):
        for profile in bindings.PROFILES:
            raw, document = load_binding(profile)
            for candidate in (raw, raw.replace(b"\r\n", b"\n")):
                self.assertEqual(candidate, bindings.format_binding(document, candidate), profile)

    def test_buster_burst_clips_are_bound_in_both_modes(self):
        for profile in bindings.PROFILES:
            _, document = load_binding(profile)
            for move in bindings.BUSTER_MOVES:
                effects = {entry["clip"]: entry for entry in document["effects"][move]}
                self.assertIn("buster_burst", effects)
                self.assertIn("buster_burst_b", effects)
                self.assertEqual(effects["buster_burst"]["tick"], 35)
                self.assertEqual(effects["buster_burst"]["duration"], 20)
                self.assertEqual(effects["buster_burst_b"]["duration"], 28)
                self.assertIn("buster_burst", document["clips"])
                self.assertIn("buster_burst_b", document["clips"])

    def test_weak_wave_end_clip_is_bound_for_mode2_visual(self):
        _, document = load_binding("terry98-mvp-d-mode2")
        self.assertEqual(document["clips"][bindings.WEAK_END_CLIP],
                         {"action": 1075, "clock": "phase", "loop": False})

    def test_apply_is_idempotent(self):
        for profile in bindings.PROFILES:
            raw, document = load_binding(profile)
            self.assertEqual([], bindings.apply_bindings(profile, document, profile.rsplit("-", 1)[-1]))
            for template in (raw, raw.replace(b"\r\n", b"\n")):
                self.assertEqual(template, bindings.format_binding(document, template))

    def test_format_preserves_input_newline_style(self):
        document = {"a": 1, "b": {"c": [1, 2]}}
        crlf = bindings.format_binding(document)
        lf = crlf.replace(b"\r\n", b"\n")
        no_trailing = lf.rstrip(b"\n")
        self.assertEqual(crlf, bindings.format_binding(document, crlf))
        self.assertEqual(lf, bindings.format_binding(document, lf))
        self.assertEqual(no_trailing, bindings.format_binding(document, no_trailing))


class PaletteRepairConfigTests(unittest.TestCase):
    def test_effect_groups_cover_observed_broken_groups_and_keep_character_art(self):
        expected = {1010, 1020, 1021, 1101, 1410, 1701, 7001}
        self.assertTrue(expected <= palette.EFFECT_GROUPS)
        # 3210 is Terry character animation in Buster Wolf and must keep the character ACT.
        self.assertNotIn(3210, palette.EFFECT_GROUPS)


class SyntheticPaletteRepairTests(unittest.TestCase):
    def manifest(self, sprites: list[dict]) -> dict:
        return {"sources": {"zip_sha256": "zip", "sff_sha256": "sff"},
                "sprites": sprites, "actions": []}

    def test_linked_effect_to_excluded_character_region_is_rejected(self):
        sprites = [sprite(3210, 0, [1, 1, 1, 1]), sprite(1010, 0, None, linked_to=0)]
        manifest = self.manifest([entry(0, 3210, 0, REGION), entry(1, 1010, 0, REGION, link=0)])
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_profile(root, "terry98-mvp-d-default", manifest,
                          Image.new("RGBA", (2, 2), (0, 0, 255, 255)))
            source = source_assets(sprites, PAL03_RED)
            with self.assertRaises(palette.AssetIntegrityError):
                palette.plan_profile("terry98-mvp-d-default", source, root=root)

    def test_source_index_key_mismatch_is_rejected(self):
        sprites = [sprite(999, 123, [1, 1, 1, 1])]
        manifest = self.manifest([entry(0, 1010, 0, REGION)])
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_profile(root, "terry98-mvp-d-default", manifest,
                          Image.new("RGBA", (2, 2), (0, 0, 255, 255)))
            source = source_assets(sprites, PAL03_RED)
            with self.assertRaises(palette.AssetIntegrityError):
                palette.plan_profile("terry98-mvp-d-default", source, root=root)

    def test_source_fingerprint_mismatch_is_rejected(self):
        sprites = [sprite(1010, 0, [1, 1, 1, 1])]
        manifest = self.manifest([entry(0, 1010, 0, REGION)])
        manifest["sources"]["sff_sha256"] = "other"
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_profile(root, "terry98-mvp-d-default", manifest,
                          Image.new("RGBA", (2, 2), (0, 0, 255, 255)))
            source = source_assets(sprites, PAL03_RED)
            with self.assertRaises(palette.AssetIntegrityError):
                palette.plan_profile("terry98-mvp-d-default", source, root=root)

    def test_region_outside_atlas_is_rejected(self):
        sprites = [sprite(1010, 0, [1, 1, 1, 1])]
        manifest = self.manifest([entry(0, 1010, 0, {"page": 0, "x": 1, "y": 1, "w": 2, "h": 2})])
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_profile(root, "terry98-mvp-d-default", manifest,
                          Image.new("RGBA", (2, 2), (0, 0, 255, 255)))
            source = source_assets(sprites, PAL03_RED)
            with self.assertRaises(palette.AssetIntegrityError):
                palette.plan_profile("terry98-mvp-d-default", source, root=root)

    def test_valid_effect_sprite_is_repaired_from_act03_palette(self):
        sprites = [sprite(1010, 0, [1, 1, 1, 1])]
        manifest = self.manifest([entry(0, 1010, 0, REGION)])
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_profile(root, "terry98-mvp-d-default", manifest,
                          Image.new("RGBA", (2, 2), (0, 0, 255, 255)))
            source = source_assets(sprites, PAL03_RED)
            changes, pending = palette.plan_profile("terry98-mvp-d-default", source, root=root)
            self.assertEqual(1, len(changes))
            self.assertEqual(1, len(pending))
            self.assertEqual((255, 0, 0, 255), pending[0][1].load()[0, 0])

    def test_dark_source_pixels_are_repaired_not_skipped(self):
        sprites = [sprite(1010, 0, [1, 1, 1, 1])]
        manifest = self.manifest([entry(0, 1010, 0, REGION)])
        dark = palette_bytes(i1=(8, 9, 10))
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_profile(root, "terry98-mvp-d-default", manifest,
                          Image.new("RGBA", (2, 2), (0, 0, 0, 255)))
            source = source_assets(sprites, dark)
            changes, pending = palette.plan_profile("terry98-mvp-d-default", source, root=root)
            self.assertEqual(1, len(changes))
            self.assertEqual((8, 9, 10, 255), pending[0][1].load()[0, 0])

    def test_partially_overlapping_region_is_rejected(self):
        sprites = [sprite(3210, 0, [1, 1, 1, 1]), sprite(1010, 0, [1, 1, 1, 1])]
        manifest = self.manifest([
            entry(0, 3210, 0, {"page": 0, "x": 0, "y": 0, "w": 2, "h": 2}),
            entry(1, 1010, 0, {"page": 0, "x": 1, "y": 1, "w": 2, "h": 2}),
        ])
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            write_profile(root, "terry98-mvp-d-default", manifest,
                          Image.new("RGBA", (4, 4), (0, 0, 255, 255)))
            source = source_assets(sprites, PAL03_RED)
            with self.assertRaises(palette.AssetIntegrityError):
                palette.plan_profile("terry98-mvp-d-default", source, root=root)

    def test_unpacked_fallback_requires_trusted_act03_hash(self):
        pcx = shared_pcx([1, 1, 1, 1])
        sff = bytearray(512 + 32 + len(pcx))
        sff[:12] = b"ElecbyteSpr\0"
        sff[15] = 1
        struct.pack_into("<IIII", sff, 16, 1, 1, 512, 32)
        struct.pack_into("<IIhhHHHB", sff, 512, 0, len(pcx), 0, 0, 1010, 0, 0, 1)
        sff[544:] = pcx
        act = bytes(768)
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            (root / "terry.sff").write_bytes(bytes(sff))
            (root / "act03.act").write_bytes(act)
            missing_zip = root / "missing.zip"
            with self.assertRaises(palette.AssetIntegrityError):
                palette.load_source(zip_path=missing_zip, sff_path=root / "terry.sff",
                                    act_path=root / "act03.act", trusted_act_sha256=None)
            with self.assertRaises(palette.AssetIntegrityError):
                palette.load_source(zip_path=missing_zip, sff_path=root / "terry.sff",
                                    act_path=root / "act03.act", trusted_act_sha256="0" * 64)
            source = palette.load_source(zip_path=missing_zip, sff_path=root / "terry.sff",
                                         act_path=root / "act03.act",
                                         trusted_act_sha256=hashlib.sha256(act).hexdigest())
            self.assertIsNone(source.zip_sha256)
            self.assertEqual(hashlib.sha256(act).hexdigest(), source.act_sha256)


class SyntheticAuditTests(unittest.TestCase):
    def test_missing_effect_clip_and_half_black_sprite_are_reported(self):
        sprites = [sprite(1010, 0, [1, 1, 1, 1])]
        source = audit.SourceAssets(
            sprites,
            [{"action": 1020, "frames": [{"group": 1010, "image": 0, "x": 0, "y": 0, "time": 1, "flip": ""}]}],
            PAL03_RED, PAL01_BLUE)
        manifest = {
            "sources": {"zip_sha256": "zip", "sff_sha256": "sff"},
            "sprites": [entry(0, 1010, 0, REGION)],
            "actions": [{"action": 1020, "loop_start": None, "frames": [
                {"group": 1010, "image": 0, "x": 0, "y": 0, "time": 1, "flip": "", "sprite_index": 0}]}],
        }
        binding = {
            "clips": {"good": {"action": 1020, "clock": "phase", "loop": False}},
            "moves": {}, "moveTimelines": {}, "hitReactions": {}, "states": {}, "fallback": None,
            "effects": {"TerrySynthetic": [{"clip": "good", "hidden": False, "duration": 1, "layer": 1,
                                            "offsetX": 0, "offsetY": 0, "tick": 0},
                                           {"clip": "undefined_effect", "hidden": False, "duration": 1,
                                            "layer": 1, "offsetX": 0, "offsetY": 0, "tick": 1}]},
        }
        atlas = Image.new("RGBA", (2, 2))
        atlas.putdata([(0, 0, 0, 255), (0, 0, 0, 255), (255, 0, 0, 255), (255, 0, 0, 255)])
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            directory = root / "data" / "characters" / "terry98-mvp-d-default"
            write_profile(root, "terry98-mvp-d-default", manifest, atlas)
            (directory / "binding.json").write_text(json.dumps(binding), encoding="utf-8")
            fighter_path = root / "data" / "characters" / "fighter.json"
            fighter_path.write_text(json.dumps({"moves": []}), encoding="utf-8")
            entry_info = {"fighterId": "terry-synthetic", "mode": "Default",
                          "visualId": "terry98-mvp-d-default", "fighter": fighter_path}
            result = audit.audit_mode(root, entry_info, source)
            issues = result["clipIssues"]
            self.assertTrue(any(row.get("issue") == "missing_clip" and row.get("clip") == "undefined_effect"
                                for row in issues))
            sprite_issues = [sprite for row in issues if row.get("action") == 1020
                             for sprite in row.get("sprites", [])]
            self.assertTrue(any(row.get("issue") == "pixel_mismatch" and row.get("mismatchPixels") == 2
                                for row in sprite_issues), sprite_issues)

    def test_frame_sprite_key_mismatch_and_non_first_index_are_reported(self):
        binding = {
            "clips": {"good": {"action": 1020, "clock": "phase", "loop": False}},
            "moves": {}, "moveTimelines": {}, "hitReactions": {}, "states": {}, "fallback": None,
            "effects": {"TerrySynthetic": [{"clip": "good", "hidden": False, "duration": 1, "layer": 1,
                                            "offsetX": 0, "offsetY": 0, "tick": 0}]},
        }

        def run_case(entries, frame_index, issue_name):
            actions = [{"action": 1020, "frames": [
                {"group": 1010, "image": 0, "x": 0, "y": 0, "time": 1, "flip": ""}]}]
            source = audit.SourceAssets(
                [sprite(1010, 0, [1, 1, 1, 1]), sprite(1010, 0 if issue_name == "frame_sprite_not_first_index" else 1,
                                                        [1, 1, 1, 1])],
                actions, PAL03_RED, PAL01_BLUE)
            manifest = {
                "sources": {"zip_sha256": "zip", "sff_sha256": "sff"},
                "sprites": entries,
                "actions": [{"action": 1020, "loop_start": None, "frames": [
                    {"group": 1010, "image": 0, "x": 0, "y": 0, "time": 1, "flip": "",
                     "sprite_index": frame_index}]}],
            }
            atlas = Image.new("RGBA", (4, 2), (255, 0, 0, 255))
            with tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                directory = root / "data" / "characters" / "terry98-mvp-d-default"
                write_profile(root, "terry98-mvp-d-default", manifest, atlas)
                (directory / "binding.json").write_text(json.dumps(binding), encoding="utf-8")
                fighter_path = root / "data" / "characters" / "fighter.json"
                fighter_path.write_text(json.dumps({"moves": []}), encoding="utf-8")
                info = {"fighterId": "terry-synthetic", "mode": "Default",
                        "visualId": "terry98-mvp-d-default", "fighter": fighter_path}
                result = audit.audit_mode(root, info, source)
                issues = [issue for row in result["clipIssues"] for issue in row.get("frameIssues", [])]
                self.assertTrue(any(issue["issue"] == issue_name for issue in issues), issues)

        run_case([entry(0, 1010, 0, {"page": 0, "x": 0, "y": 0, "w": 2, "h": 2}),
                  entry(1, 1010, 1, {"page": 0, "x": 2, "y": 0, "w": 2, "h": 2})],
                 1, "frame_sprite_key_mismatch")
        run_case([entry(0, 1010, 0, {"page": 0, "x": 0, "y": 0, "w": 2, "h": 2}),
                  entry(1, 1010, 0, {"page": 0, "x": 2, "y": 0, "w": 2, "h": 2})],
                 1, "frame_sprite_not_first_index")


class LocalAssetAuditTests(unittest.TestCase):
    def test_playable_modes_have_no_unresolved_bound_asset_issue(self):
        directory = ROOT / "data" / "characters" / "terry98-mvp-d-default"
        if not (directory / "manifest.json").is_file() or not (directory / "atlas-000.png").is_file():
            self.skipTest("authorized local Terry assets are not installed")
        zip_path = ROOT / "local-mugen" / "terry.zip"
        source = audit.load_source(zip_path)
        modes = [audit.audit_mode(ROOT, entry, source) for entry in audit.playable_terry_modes(ROOT)]
        self.assertEqual({"Default", "Mode 2", "RB2"}, {mode["mode"] for mode in modes})
        for mode in modes:
            self.assertEqual([], mode["clipIssues"], mode["mode"])
            self.assertEqual([], mode["projectileCoverageIssues"], mode["mode"])
            self.assertEqual([], mode["airActionIssues"], mode["mode"])
            self.assertEqual([], mode["sourceMissingBoundKeys"], mode["mode"])
            self.assertEqual(10, mode["sourceMissingKeys"])
            self.assertEqual(126, mode["sourceMissingFrames"])


if __name__ == "__main__":
    unittest.main()
