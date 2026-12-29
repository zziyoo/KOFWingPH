"""Tiny original SFF/ACT/AIR fixtures. No character package required."""
import json
from pathlib import Path
import struct
import tempfile
import unittest
import zipfile

from PIL import Image

from discover import digest, generate, make_bank, read_json, restrict_forms, source_files
from mugen_importer.__main__ import run


def pcx(row, palette):
    header = bytearray(128)
    header[:4] = bytes((10, 5, 1, 8))
    struct.pack_into("<HHHH", header, 4, 0, 0, len(row) - 1, 0)
    header[65] = 1
    struct.pack_into("<H", header, 66, len(row))
    return bytes(header) + bytes(row) + b"\x0c" + palette


def fixture():
    # Body indices 2 and 3 deliberately collapse to one visible RGB. 0 and
    # 1 have identical RGB but different alpha. FX 1 equals body 1, while
    # FX 2 and 3 are independent colours. Sprite 1 links back to 0.
    body = bytes.fromhex("a92f74 a92f74 f4f4f4 f4f4f4 231a36").ljust(768, b"\0")
    effect = bytes.fromhex("ef88af a92f74 18cfa3 164695 54ffe5").ljust(768, b"\0")
    source = bytearray(512)
    source[:12] = b"ElecbyteSpr\0"
    source[15] = 1
    struct.pack_into("<IIII", source, 16, 2, 4, 512, 32)
    rows = [(0, 0, pcx([0, 1, 2, 3, 4, 0], body), 0),
            (0, 1, b"", 1),
            (75, 0, pcx([0, 3, 1, 2, 4, 0], effect), 0),
            (75, 1, pcx([3, 3, 4, 1, 1, 0], effect), 1)]
    for n, (group, frame, data, shared) in enumerate(rows):
        after = len(source) + 32 + len(data) if n < len(rows) - 1 else 0
        source.extend(struct.pack("<IIhhHHHB13x", after, len(data), 0, 0, group, frame, 0, shared))
        source.extend(data)
    act = b"".join(body[i:i+3] for i in range(765, -1, -3))
    return bytes(source), act


class DiscoveryTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.folder = self.root / "crystal"
        self.atlas = self.folder / "atlas-000.png"
        self.manifest = self.folder / "manifest.json"
        sff, act = fixture()
        (self.root / "source.sff").write_bytes(sff)
        (self.root / "body.act").write_bytes(act)
        self.sources = source_files(self.root)
        archive = self.root / "original.zip"
        with zipfile.ZipFile(archive, "w") as z:
            z.writestr("a.sff", sff)
            z.writestr("a.act", act)
            z.writestr("a.def", "[Info]\nlocalcoord=320\n")
            z.writestr("a.air", "[Begin Action 0]\n0,0,0,0,6\n0,1,0,0,6\n"
                       "[Begin Action 41]\n75,0,0,0,2\n75,1,0,0,2\n")
        run(archive, self.folder, self.folder.name, "a.act", 32, palette_policy="character")
        binding = {"visualId": self.folder.name, "clips": {"idle": {"action": 0},
                   "projectile_shard": {"action": 41}}}
        (self.folder / "binding.json").write_text(json.dumps(binding))

    def generate(self):
        return generate(self.folder, self.sources, self.root)

    def pixel(self, xy, rgba):
        with Image.open(self.atlas) as src:
            im = src.copy()
        im.putpixel(xy, rgba)
        im.save(self.atlas)

    def test_automatic_discovery_preserves_indices_and_separates_domains(self):
        original = digest(self.atlas)
        body, effect = self.generate()["banks"]
        self.assertEqual(digest(self.atlas), original)
        self.assertEqual(body["sprites"], [0, 1])
        self.assertEqual(effect["sprites"], [2, 3])
        self.assertFalse(body["effect"])
        self.assertTrue(effect["effect"])
        self.assertEqual(body["colors"], {"1": "#A92F74", "4": "#231A36"})
        self.assertEqual(effect["colors"], {"1": "#A92F74", "2": "#18CFA3",
                                            "3": "#164695", "4": "#54FFE5"})

    def test_profile_cannot_request_one_side_of_an_ambiguous_pair(self):
        path = self.root / (digest(self.root / "source.sff") + ".json")
        path.write_text(json.dumps({"body": [{"label": "False", "indices": [2]}]}))
        with self.assertRaisesRegex(ValueError, "ambiguous"):
            self.generate()

    def test_conflicting_colors_for_one_index_also_lock_both_rgb_values(self):
        spec = {"id": "fx", "label": "FX", "labelZh": "FX"}
        bank = make_bank(spec, {1, 2}, "fx", True,
                         [{1: "#FFEE11", 2: "#3399EE"}, {1: "#3399EE", 3: "#FDF5AA"}])
        self.assertEqual(bank["colors"], {"3": "#FDF5AA"})

    def test_ignore_hidden_rgb_but_reject_alpha_drift(self):
        hashes = self.generate()["atlasSha256"]
        self.pixel((0, 0), (19, 31, 43, 0))
        self.assertEqual(self.generate()["atlasSha256"], hashes)
        self.pixel((0, 0), (19, 31, 43, 1))
        with self.assertRaisesRegex(ValueError, "RGBA mismatch"):
            self.generate()

    def test_one_wrong_visible_pixel_rejects_bank(self):
        self.pixel((1, 0), (168, 47, 116, 255))
        with self.assertRaisesRegex(ValueError, "RGBA mismatch"):
            self.generate()

    def test_wrong_frame_and_wrong_link_rejected(self):
        manifest = read_json(self.manifest)
        frame = manifest["actions"][0]["frames"][0]
        frame["sprite_index"] = 1
        self.manifest.write_text(json.dumps(manifest))
        with self.assertRaisesRegex(ValueError, "bad frame"):
            self.generate()
        frame["sprite_index"] = 0
        manifest["sprites"][1]["region"]["x"] += 1
        self.manifest.write_text(json.dumps(manifest))
        with self.assertRaisesRegex(ValueError, "broken link"):
            self.generate()

    def test_out_of_bounds_region_is_never_padded_with_transparent_pixels(self):
        manifest = read_json(self.manifest)
        manifest["sprites"][2]["region"]["x"] = 31
        self.manifest.write_text(json.dumps(manifest))
        with self.assertRaisesRegex(ValueError, "invalid atlas region"):
            self.generate()

    def test_forms_sharing_visual_only_expose_bound_effects(self):
        banks = [{"effect": True, "id": name, "sprites": [n]}
                 for n, name in enumerate(("cast", "wave", "dissolve", "unused", "both"))]
        clips = {"flash": [0], "projectile_snow": [1], "projectileEnd_snow": [2],
                 "background": [3], "wind": [4]}
        binding = {"effects": {"cast": [{"clip": "flash"}], "dash": [{"clip": "wind"}]}}
        forms = [{"fighterId": "prism", "moves": [{"moveId": "cast"}, {"moveId": "dash"}]},
                 {"fighterId": "ice", "moves": [{"moveId": "throw", "projectiles": [
                     {"projectileTypeId": "snow"}]}, {"moveId": "dash"}]}]
        actual = restrict_forms(banks, forms, binding, clips)
        self.assertEqual({b["id"]: b.get("fighterIds") for b in actual},
                         {"cast": ["prism"], "wave": ["ice"], "dissolve": ["ice"], "both": None})
        with self.assertRaisesRegex(ValueError, "partly supported"):
            restrict_forms([{"effect": True, "id": "mixed", "sprites": [0, 1]}],
                           forms, binding, clips)

    def test_changed_act_rejected_before_mapping(self):
        (self.root / "body.act").write_bytes(bytes(768))
        with self.assertRaisesRegex(ValueError, "stale source"):
            self.generate()


if __name__ == "__main__":
    unittest.main()
