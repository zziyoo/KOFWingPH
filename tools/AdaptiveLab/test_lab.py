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

    def test_timing_matched_budget_loading_replay_and_read_only_gate(self):
        self.run_lab("generate", "--games", "5")
        self.run_lab("clone", "--records", "synthetic", "--epochs", "1")
        active = self.home / "active.nkai"
        active.write_bytes((self.home / "clone.nkai").read_bytes())
        saved = active.read_bytes()
        self.run_lab("timing", "--records", "synthetic", fail=True)

        def fit(workers):
            return self.run_lab("timing", "--games", "10", "--epochs", "3", "--workers", str(workers))

        data = fit(1)
        self.assertEqual(data, fit(3))
        self.assertEqual([6, 2, 2], data["games"])
        self.assertEqual(3 * data["train"], data["visits"])
        self.assertEqual(9, len(data["rows"]))
        for row in data["rows"]:
            self.assertEqual(3 * ((data["train"] + 127) // 128), row["Updates"])
            for split, label in [("test", "test"), ("valid", "validation")]:
                field = "Frames" if row["name"] == "m1-fit" else "Decisions"
                self.assertEqual(data[split], row[label][field])
        for name in ("timing", "timing-old", "timing-rl"):
            model = (self.home / f"{name}.nkai").read_bytes()
            self.assertEqual(b"TIM5", model[12:16])
            self.assertEqual(1 if name == "timing" else 2, model[6])
            self.run_lab("gate", "--candidate", name + ".nkai", "--check-only", "0", fail=True)
            (self.home / "previous.nkai").write_bytes(model)
            self.run_lab("rollback", fail=True)
            self.assertEqual(saved, active.read_bytes())
        self.run_lab("league", "--a", "timing.nkai", "--b", "timing-rl.nkai",
                     "--pairs", "1", "--replay", "league.nkreplay")
        self.assertTrue(self.run_lab("replay")["verified"])
        self.assertEqual(saved, active.read_bytes())

    def test_follow_controls_same_fights_replay_and_refusal(self):
        import hashlib
        import struct

        self.run_lab("follow", "--records", "anything", fail=True)
        def fit(workers, seed):
            return self.run_lab("follow", "--games", "20", "--epochs", "3", "--init", str(seed),
                                "--workers", str(workers))
        first = fit(1, 901)
        self.assertEqual(first, fit(3, 901))
        other = fit(2, 2901)
        self.assertEqual(first["corpus"], other["corpus"])
        self.assertEqual(first["samples"], other["samples"])
        self.assertEqual(first["teacher"], other["teacher"])
        self.assertEqual([12, 4, 4], first["games"])
        self.assertEqual(5, len(first["rows"]))
        for a, b in zip(first["rows"], other["rows"]):
            self.assertNotEqual(a["Checksum"], b["Checksum"])
            self.assertEqual(3 * ((first["train"] + 127) // 128), a["Updates"])
            self.assertEqual(first["test"], a["test"]["Decisions"])
        trials = self.run_lab("pressure", "--series", "45", "--pairs", "1")
        self.assertEqual(25, len(trials))
        for row in trials:
            a, b = row["games"]
            self.assertEqual((0, 1, a["seed"]), (a["seat"], b["seat"], b["seed"]))
            for g in (a, b):
                self.assertEqual(g["CommandStarts"], sum(g["StartsByCommand"].values()))
                self.assertEqual(g["CommandAttempts"], sum(g["AttemptsByCommand"].values()))
                self.assertEqual(g["AntiAirOpportunities"], sum(g[k]["Opportunities"]
                                 for k in ("AirEarly", "AirOnTime", "AirLate", "AirNoPress")))
        package = (self.home / "follow.nkai").read_bytes()
        self.assertEqual((59528, b"FLW6"), (len(package), package[12:16]))
        active = self.home / "active.nkai"
        frozen = (self.home / "spacing-fit.nkai").read_bytes()
        active.write_bytes(frozen)
        for offset, value in [(16, 145), (32, 0), (224, 0), (256, 0), (288, 1), (296, 0x7fc00000)]:
            bad = bytearray(package)
            struct.pack_into("<I", bad, offset, value)
            if offset == 288:
                struct.pack_into("<I", bad, 292, 12)
            bad[-32:] = hashlib.sha256(bad[:-32]).digest()
            (self.home / "invalid.nkai").write_bytes(bad)
            self.run_lab("league", "--a", "invalid.nkai", "--b", "follow-old.nkai", fail=True)
        self.run_lab("gate", "--candidate", "follow.nkai", "--check-only", "0", fail=True)
        (self.home / "previous.nkai").write_bytes(package)
        self.run_lab("rollback", fail=True)
        self.assertEqual(frozen, active.read_bytes())
        self.run_lab("league", "--a", "follow.nkai", "--b", "follow-new.nkai",
                     "--pairs", "1", "--replay", "league.nkreplay")
        self.assertTrue(self.run_lab("replay")["verified"])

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

    def test_sequence_budget_reproducibility_and_gate_isolation(self):
        def train(workers):
            return self.run_lab("sequence", "--workers", str(workers), "--games", "12", "--epochs", "3")

        first = train(1)
        self.assertEqual(first, train(3))
        self.assertEqual([8, 2, 2], first["games"])
        self.assertEqual(first["visits"], first["train"] * 3)
        arms = first["results"]
        self.assertEqual([2, 3, 3, 3], [r["Version"] for r in arms])
        self.assertEqual(1, len({r["Updates"] for r in arms}))
        self.assertEqual(1, len({r["test"]["RisingEdges"] for r in arms}))
        self.assertEqual(1, len({r["test"]["Decisions"] for r in arms}))
        self.assertNotEqual(arms[1]["Checksum"], arms[2]["Checksum"])
        for arm in arms:
            blob = (self.home / arm["output"]).read_bytes()
            self.assertEqual(arm["Checksum"], blob[-32:].hex().upper())
        active = self.home / "active.nkai"
        self.run_lab("gate", fail=True)
        self.assertFalse(active.exists())
        saved = (self.home / "control.nkai").read_bytes()
        active.write_bytes(saved)
        self.run_lab("gate", "--series", "1", "--check-only", "0", fail=True)
        self.assertEqual(saved, active.read_bytes())
        trials = self.run_lab("challenge", "--pairs", "1", "--suite", "2")
        self.assertEqual(4, len(trials))
        for trial in trials:
            self.assertEqual(6, trial["aggregate"]["games"])
            for report in trial["reports"]:
                self.assertEqual(2, len(report["outcomes"]))
        self.run_lab("league", "--pairs", "1", "--replay", "league.nkreplay")
        self.assertTrue(self.run_lab("replay")["verified"])
        self.assertEqual(saved, active.read_bytes())

    def test_spacing_audit_uses_shared_samples_and_read_only_gate(self):
        def fit(workers):
            return self.run_lab("spacing", "--workers", str(workers), "--games", "12", "--epochs", "3")

        run = fit(1)
        self.assertEqual(run, fit(3))
        self.assertEqual([8, 2, 2], run["games"])
        self.assertEqual(run["train"] * 3, run["visits"])
        results = run["results"]
        self.assertEqual([2, 3, 3, 4, 3], [r["Version"] for r in results])
        self.assertEqual(1, len({r["Updates"] for r in results}))
        self.assertEqual(1, len({r["test"]["RisingEdges"] for r in results}))
        self.assertEqual(1, len({r["test"]["Decisions"] for r in results}))
        self.assertEqual(run["test"], results[3]["test"]["Decisions"])
        self.run_lab("spacing", "--records", "synthetic", fail=True)
        self.run_lab("gate", "--candidate", "spacing.nkai", fail=True)
        active = self.home / "active.nkai"
        self.assertFalse(active.exists())
        source = (self.home / "clone.nkai").read_bytes()
        active.write_bytes(source)
        self.run_lab("gate", "--candidate", "spacing.nkai", "--check-only", "0", fail=True)
        previous = self.home / "previous.nkai"
        previous.write_bytes((self.home / "spacing.nkai").read_bytes())
        self.run_lab("rollback", fail=True)
        self.assertEqual(previous.read_bytes(), (self.home / "spacing.nkai").read_bytes())
        self.assertEqual(source, active.read_bytes())
        suite = self.run_lab("audit", "--series", "21", "--pairs", "1")
        self.assertEqual(32, len(suite))
        for result in suite:
            a, b = result["outcomes"]
            s = result["stats"]
            self.assertEqual(s["timeouts"], a[2] + b[2])
            self.assertEqual(s["net"] * 2, a[1] + b[1])
            self.assertEqual(s["commands"] - s["starts"], sum(s["failureContexts"].values()))
            self.assertEqual(s["commandFailures"], sum(s["failedCommands"].values()))
            self.assertEqual(s["ownJumps"], sum(t["jumps"] for t in s["takeoffs"].values()))
        self.assertEqual(5, sum(r["opponent"] == "low-counter" for r in suite))
        self.assertEqual(5, sum(r["opponent"] == "bait-rush" for r in suite))
        diagnosis = self.run_lab("diagnose", "--series", "21", "--pairs", "1")
        self.assertEqual(16, sum(row["games"] for row in diagnosis))
        for row in diagnosis:
            self.assertEqual(row["whiffs"], sum(row["missed"].values()))
            self.assertLessEqual(row["rivalLong"] * 12, row["rivalLow"])
        self.run_lab("league", "--a", "spacing.nkai", "--replay", "league.nkreplay")
        self.assertTrue(self.run_lab("replay")["verified"])
        self.assertEqual(source, active.read_bytes())

    def test_sequence_capture_uses_whole_segments_and_learns_hold_labels(self):
        self.run_lab("generate", "--games", "5")
        records = self.home / "synthetic"
        for file in records.glob("*.nklog"):
            lines = file.read_text(encoding="utf-8").splitlines()
            rows = [json.loads(line) for line in lines[1:]]
            # Two multi-hit plans separated by a pause. Only the first may be
            # coalesced. Split the other just before its second button.
            for i, row in enumerate(rows):
                row["Bits"] = 0
                if i in (20, 21, 60, 61):
                    row["Bits"] = 16
                elif i in (39, 40, 79, 80):
                    row["Bits"] = 64
                elif i == 110 or 120 <= i < 122 or 130 <= i < 135:
                    row["Bits"] = 128
                if i == 79:
                    row["SegmentStart"] = True
            file.write_text("\n".join([lines[0], *map(json.dumps, rows)]), encoding="utf-8")
        run = self.run_lab("sequence", "--records", "synthetic", "--epochs", "2")
        self.assertEqual([3, 1, 1], run["games"])
        self.assertEqual(1, len(run["results"]))
        result = run["results"][0]["test"]
        self.assertEqual(1, result["Support"]["link"])
        self.assertEqual([1, 2, 1], result["HoldSupport"])
        self.assertFalse((self.home / "candidate.nkai").exists())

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
