"""Offline checks for the published State 1000 evidence. No private assets required."""
import csv
import hashlib
import json
import sys
import unittest
from collections import defaultdict
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import state1000 as audit


class State1000Evidence(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.meta = json.loads((audit.DOC / "state1000.json").read_text(encoding="utf-8"))
        cls.csv = (audit.DOC / "state1000.csv").read_text(encoding="utf-8")
        cls.samples = defaultdict(list)
        for row in csv.DictReader(cls.csv.splitlines()):
            cls.samples[row.pop("case")].append({k: float(v) if v else None for k, v in row.items()})

    def test_scenarios_and_native_replay_boundaries(self):
        self.assertEqual(self.meta["csvSha256"], hashlib.sha256(self.csv.encode()).hexdigest())
        self.assertEqual(16, len(self.meta["cases"]))
        self.assertEqual(2, len(self.meta["clashes"]))
        self.assertEqual(20, len(self.samples))
        for case, (name, seat, direction, mode, xs, windows) in zip(
                self.meta["cases"], audit.scenarios(), strict=True):
            self.assertEqual(audit.payload(name, mode, windows), case["scenario"])
            self.assertEqual(xs, case["startX"])
            samples = self.samples[name]
            self.assertEqual(list(range(case["frames"])), [r["rel"] for r in samples])
            self.assertEqual(direction, samples[13]["aFacing"])
            self.assertEqual(1000, samples[13]["aState"])
            self.assertEqual(208, samples[13]["aPower"])
            if seat == 0 and direction == 1:
                self.assertEqual([t for t in audit.CUTS if t < len(samples)], case["restoredAt"])
                self.assertEqual(audit.HISTORY[mode], case["historicalProjection"])

    def test_pending_target_and_settlement_are_separate(self):
        for name, _, _, mode, _, _ in audit.scenarios():
            samples = self.samples[name]
            for i, tick in enumerate(audit.TICKS):
                pending, paid = samples[tick-1:tick+1]
                self.assertEqual(1000+i, pending["hitDef"])
                if mode == "whiff":
                    self.assertIsNone(pending["target"])
                    self.assertEqual((83, 28, 0, 1500, 208, 0), tuple(paid[k] for k in
                                     ("damage", "guardDamage", "v6", "bLife", "aPower", "bPower")))
                    continue
                self.assertEqual(pending["bId"], pending["target"])
                self.assertEqual(1000+i, pending["received"])
                cost = [83, 42, 21, 7, 7, 7] if mode == "hit" else [28, 14, 7, 3, 3, 3]
                self.assertEqual(cost[i], pending["bLife"] - paid["bLife"])
                self.assertEqual(232, paid["aPower"] - pending["aPower"])
                self.assertEqual(20, paid["bPower"] - pending["bPower"])
            self.assertEqual({"hit": 1005, "stand": 1006, "crouch": 1007, "whiff": 0}[mode],
                             samples[38]["bState"])
            if mode == "crouch":
                self.assertEqual(1006, samples[39]["bState"])

    def test_helper_lifetime_and_trade(self):
        for name, samples in self.samples.items():
            trade = name.startswith("cz1000_clash_")
            active = [s for s in samples if s["entity"] is not None]
            self.assertEqual(list(range(26, 35 if trade else 49)), [s["rel"] for s in active])
            self.assertEqual(1, len({s["entity"] for s in active}))
            for s in active:
                self.assertEqual((s["aId"], 0, 9000, s["rel"]-25),
                                 (s["parent"], s["helperId"], s["hState"], s["hTime"]))
            if trade:
                self.assertEqual(1004, samples[34]["received"])
                self.assertEqual((1362, 460), (samples[35]["bLife"], samples[35]["aPower"]))

    def test_restore_comparison_rejects_lost_ownership_or_event(self):
        def record(targets, parent):
            return [{"frame": 149, "phase": "before-command", "seq": 1,
                     "actors": [{"targets": targets, "parentId": parent}]}]

        audit.compare_restore(record(None, 56), record([], 56))
        for bad in (record([], 57), record([57], 56), []):
            with self.assertRaises(ValueError):
                audit.compare_restore(record([], 56), bad)


if __name__ == "__main__":
    unittest.main()
