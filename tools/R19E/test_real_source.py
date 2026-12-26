"""Offline checks on the public, mirrored physical-input projections."""
import copy
import csv
import hashlib
import json
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
import real_trace as trace
from real_duel import buttons


class RealSourceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.receipt = json.loads((trace.DOC / "receipt.json").read_bytes())
        cls.data = (trace.DOC / "frames.csv").read_text("ascii")
        cls.frames = {case: [] for case in trace.EXPECTED}
        for row in csv.DictReader(cls.data.splitlines()):
            cls.frames[row["case"]].append({k: v if k in {"case", "input", "chain", "gates", "body"}
                                            else int(v) for k, v in row.items()})

    def test_projection_and_compilation_boundary(self):
        self.assertEqual(self.receipt["projectionSha256"], hashlib.sha256(self.data.encode()).hexdigest())
        self.assertEqual(trace.PIN, self.receipt["engine"])
        self.assertEqual(trace.EXPECTED, self.receipt["selectionTicksPerSeat"])
        for case, rows in self.frames.items():
            trace.check_rows(rows, case)
        actor = self.receipt["source"]["actor"]
        self.assertEqual({"standard", "ordered", "neutral"}, set(actor["modes"]))
        for mode in actor["modes"].values():
            self.assertEqual([1, 0, 0, 0], mode["5050"]["phases"])
            self.assertEqual("inherited-clock", mode["5050"]["first"])

    def test_controls_and_mirror_use_hardware_only(self):
        moves = buttons("chain", 1)
        self.assertEqual(moves, buttons("palette11", 1))
        self.assertEqual(moves, buttons("recover", 1)[:-1])
        for case in trace.EXPECTED:
            for a, b in zip(buttons(case, 1), buttons(case, 2), strict=True):
                self.assertEqual(dict(a, Side=3-a["Side"], Keys=a["Keys"].translate(str.maketrans("LR", "RL"))), b)

    def test_reject_false_attribution_and_drift(self):
        for case, tick, key, value in [
            ("chain", 549, "hits", 21), ("chain", 551, "visited", 249),
            ("chain", 551, "mPending", 0), ("chain", 551, "endClock", 2),
            ("chain", 551, "chain", "-4|-3|-2|-1|I5050|5050|-10"),
            ("chain", 551, "chain", "-4|-3|-2|S-2>5050|-1|I5050|5050|I5050|5050|-10"),
            ("recover", 551, "chain", "-4|-3|-2|S-2>5050|-1|S-1>5200|I5200|5200|-10"),
            ("palette11", 551, "at192", 207),
        ]:
            with self.subTest(case=case, tick=tick, key=key), self.assertRaises(ValueError):
                rows = copy.deepcopy(self.frames[case])
                rows[tick-trace.WINDOW.start][key] = value
                trace.check_rows(rows, case)
