"""Integration tests against a local Release build. Only synthetic rounds are used."""
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[2]
LAB = ROOT / "tools/AdaptiveLab/bin/Release/net8.0/AdaptiveLab.dll"


class LabTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(dir=LAB.parent)
        self.addCleanup(self.temp.cleanup)
        self.home = Path(self.temp.name)

    def run_lab(self, command, *options, fail=False):
        result = subprocess.run(
            ["dotnet", str(LAB), command, "--lab", str(self.home), "--seconds", "3", *options],
            capture_output=True, cwd=ROOT, text=True, encoding="utf-8",
            env={**os.environ, "TEMP": str(self.home), "TMP": str(self.home)},
        )
        if fail:
            self.assertNotEqual(0, result.returncode)
            return
        self.assertEqual(0, result.returncode, result.stderr)
        return json.loads(result.stdout)["data"]

    def test_whole_matches_training_gate_and_replay(self):
        self.run_lab("generate", "--games", "6")
        train = self.run_lab("clone", "--records", "synthetic", "--epochs", "2")
        self.assertEqual([4, 1, 1], train["Games"])
        self.assertEqual(24, train["Skipped"])
        self.assertEqual(4 * (180 - 4), train["trainFrames"])
        self.assertEqual(train["Checksum"], self.run_lab(
            "clone", "--records", "synthetic", "--epochs", "2")["Checksum"])
        rl = self.run_lab("rl", "--batches", "2", "--batch-size", "6")
        self.assertNotEqual(train["Checksum"], rl["Checksum"])
        self.assertEqual(2, rl["Updates"])
        a = self.run_lab("league", "--workers", "1", "--pairs", "2", "--replay", "league.nkreplay")
        self.assertEqual(a, self.run_lab("league", "--workers", "2", "--pairs", "2"))
        self.assertTrue(self.run_lab("replay")["verified"])
        active = self.home / "active.nkai"
        active.write_bytes((self.home / "clone.nkai").read_bytes())
        saved = active.read_bytes()
        self.assertFalse(self.run_lab("gate", "--candidate", "clone.nkai")["passed"])
        self.assertEqual(saved, active.read_bytes())
        (self.home / "bad.nkai").write_bytes(saved[:-1])
        self.run_lab("gate", "--candidate", "bad.nkai", fail=True)
        self.assertEqual(saved, active.read_bytes())
        self.assertFalse((self.home / "previous.nkai").exists())

    def test_export_and_clear_affect_only_selected_recordings(self):
        self.run_lab("generate", "--games", "5")
        misc = self.home / "synthetic" / "keep.nklog"
        misc.write_bytes(b"unrelated")
        self.run_lab("export", "--records", "synthetic")
        with zipfile.ZipFile(self.home / "private-recordings.zip") as archive:
            self.assertEqual(5, len(archive.namelist()))
            self.assertTrue(all(name.endswith(".nklog") for name in archive.namelist()))
        self.run_lab("clear", "--records", "synthetic", fail=True)
        self.assertEqual(5, self.run_lab(
            "clear", "--records", "synthetic", "--confirm", "DELETE-RECORDINGS")["matches"])
        self.assertEqual(b"unrelated", misc.read_bytes())


if __name__ == "__main__":
    unittest.main()
