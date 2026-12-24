"""Regression tests for the R19-P Terry asset repair helpers."""
from __future__ import annotations

import json
import sys
import unittest
from pathlib import Path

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


class BindingRepairTests(unittest.TestCase):
    def test_layout_roundtrip_is_byte_stable(self):
        for profile in bindings.PROFILES:
            raw, document = load_binding(profile)
            self.assertEqual(raw, bindings.format_binding(document))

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
            self.assertEqual(raw, bindings.format_binding(document))


class PaletteRepairConfigTests(unittest.TestCase):
    def test_effect_groups_cover_observed_broken_groups_and_keep_character_art(self):
        expected = {1010, 1020, 1021, 1101, 1410, 1701, 7001}
        self.assertTrue(expected <= palette.EFFECT_GROUPS)
        # 3210 is Terry character animation in Buster Wolf and must keep the character ACT.
        self.assertNotIn(3210, palette.EFFECT_GROUPS)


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
