"""Authoring helpers create deterministic, closed, data-only pack directories."""
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
import wave

from external_resources import ROOT, encode, example, music, seal, variant


class Authoring(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.source = self.root / "silence.wav"
        with wave.open(str(self.source), "wb") as wave_file:
            wave_file.setparams((1, 2, 16000, 0, "NONE", "silence"))
            wave_file.writeframes(bytes(3200))
        self.directory = self.root / "signal"
        self.manifest = self.directory / "pack.json"

    def test_deterministic_example_and_hashes(self):
        digest = example(self.directory)
        self.assertEqual(digest, seal(self.directory))
        self.assertEqual(digest, example(self.root / "another"))
        self.assertEqual(digest, hashlib.sha256(self.manifest.read_bytes()).hexdigest())
        entries = json.loads(self.manifest.read_bytes())["files"]
        files = {file.relative_to(self.directory).as_posix(): hashlib.sha256(file.read_bytes()).hexdigest()
                 for file in self.directory.rglob("*") if file.is_file() and file != self.manifest}
        self.assertEqual(entries, files)
        self.assertFalse(any(key.startswith("/") for key in files))
        for name in ("lab", "menu", "battle", "select", "sample"):
            with wave.open(str(self.directory / f"audio/{name}.wav")) as audio:
                self.assertFalse(any(audio.readframes(audio.getnframes())))

    def test_single_music_slot_and_reseal_after_edit(self):
        digest = music(self.directory, "stage:wing-twin-dragon-tower", self.source)
        self.assertEqual(json.loads(self.manifest.read_bytes())["bgm"], {"stage:wing-twin-dragon-tower": "track.wav"})
        self.assertEqual((self.directory / "track.wav").read_bytes(), self.source.read_bytes())
        (self.directory / "track.wav").write_bytes(b"changed")
        self.assertNotEqual(digest, seal(self.directory))

    def test_variant_reuses_visuals_only(self):
        original = json.loads((ROOT / "data/roster.json").read_bytes())["characters"][0]
        file = ROOT / original["fighterPath"].removeprefix("res://")
        before = file.read_bytes()
        variant(self.directory, original["fighterId"], "TrainingDummy", "原创练习")
        data = json.loads(self.manifest.read_bytes())
        self.assertEqual(set(data["files"]), {"fighter.json"})
        self.assertEqual(data["characters"][0]["useVisualsFrom"], original["fighterId"])
        self.assertEqual(file.read_bytes(), before)
        target = json.loads((self.directory / "fighter.json").read_bytes())
        self.assertEqual(target["fighterId"], "TrainingDummy")
        self.assertEqual(target["moves"], json.loads(before)["moves"])
        self.assertEqual(target["displayName"], "原创练习")

    def test_new_pack_never_overwrites_existing_folder(self):
        music(self.directory, "menu", self.source)
        before = self.manifest.read_bytes()
        with self.assertRaises(FileExistsError):
            example(self.directory)
        self.assertEqual(self.manifest.read_bytes(), before)

    def test_reject_ambiguous_inputs_and_leave_manifest_alone(self):
        music(self.directory, "menu", self.source)
        original = self.manifest.read_bytes()
        for name in ("a.gd", "a.tscn", "extra.pck", "custom.dll", "foo..bar.json", "AUX.json", "Track.wav"):
            path = self.directory / name
            if path.exists():
                continue  # Case-insensitive file system.
            path.write_bytes(b"fixture")
            with self.subTest(name=name), self.assertRaises(ValueError):
                seal(self.directory)
            self.assertEqual(self.manifest.read_bytes(), original)
            path.unlink()
        self.manifest.write_bytes(b'{"schemaVersion":1,"ID":"a","id":"b"}')
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            seal(self.directory)
        self.manifest.write_bytes(encode([]))
        with self.assertRaises(ValueError):
            seal(self.directory)

    def test_invalid_single_pack_input_creates_no_output(self):
        for slot in ("unknown", "stage:../bad", "stage:unknown"):
            with self.assertRaises(ValueError):
                music(self.directory, slot, self.source)
        for base, fighter in (("Krizalid", "Demo"), ("TerryStrongRisingTackle", "krizalid"),
                              ("TerryStrongRisingTackle", "../Test")):
            with self.assertRaises(ValueError):
                variant(self.directory, base, fighter, "Test")
        self.assertFalse(self.directory.exists())

    def test_reject_linked_inputs_and_destinations(self):
        link = self.root / "link.wav"
        try:
            link.symlink_to(self.source)
        except OSError:
            self.skipTest("Link creation unavailable")
        with self.assertRaises(ValueError):
            music(self.directory, "battle", link)
        music(self.directory, "battle", self.source)
        (self.directory / "another.wav").symlink_to(self.source)
        with self.assertRaises(ValueError):
            seal(self.directory)
        parent = self.root / "redirect"
        parent.symlink_to(self.directory, target_is_directory=True)
        with self.assertRaises(ValueError):
            music(parent / "pack", "menu", self.source)
        self.assertFalse((self.directory / "pack").exists())
