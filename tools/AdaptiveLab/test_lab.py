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
        train = self.run_lab("imitate", "--records", "synthetic", "--epochs", "2")
        self.assertEqual([4, 1, 1], train["games"])
        self.assertIn(train["cadence"], range(2, 25))
        self.assertIn(train["reaction"], range(4, 31))
        self.assertGreater(train["train"], 0)
        self.assertEqual(train["Checksum"], self.run_lab(
            "imitate", "--records", "synthetic", "--epochs", "2")["Checksum"])
        rl = self.run_lab("curriculum", "--batches", "6", "--batch-size", "10")
        self.assertNotEqual(train["Checksum"], rl["Checksum"])
        self.assertEqual(18, rl["Updates"])
        (self.home / "candidate.nkai").write_bytes((self.home / rl["output"]).read_bytes())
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

    def test_reaction_calibration_cannot_use_validation_or_test(self):
        self.run_lab("generate", "--games", "5")
        records = self.home / "synthetic"
        def train():
            return self.run_lab("imitate", "--records", "synthetic", "--epochs", "1")
        # Replace synthetic controls with a regular press, hold and release rhythm.
        for file in records.glob("*.nklog"):
            lines = file.read_text(encoding="utf-8").splitlines()
            rows = [json.loads(line) for line in lines[1:]]
            for i, row in enumerate(rows):
                row["Bits"] = 16 if i % 13 < 3 else 0
                row["Observation"][30] = int(i % 52 == 6)
            file.write_text("\n".join([lines[0], *map(json.dumps, rows)]), encoding="utf-8")
        result = train()
        self.assertEqual((13, 4), (result["cadence"], result["reaction"]))
        identical = 0
        for file in records.glob("*.nklog"):
            saved = file.read_bytes()
            lines = saved.decode("utf-8").splitlines()
            rows = [json.loads(line) for line in lines[1:]]
            for i, row in enumerate(rows):
                row["Bits"] = 32 if i % 6 < 2 else 0
            file.write_text("\n".join([lines[0], *map(json.dumps, rows)]), encoding="utf-8")
            updated = train()
            file.write_bytes(saved)
            if result["Checksum"] == updated["Checksum"]:
                identical += 1
                self.assertEqual(result["cadence"], updated["cadence"])
                self.assertEqual(result["reaction"], updated["reaction"])
        self.assertEqual(2, identical)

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
