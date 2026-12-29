"""Offline checks of the two clocks and the archived forward/compatibility samples."""
import gzip
import json
from pathlib import Path
import unittest

from timing import APIS, metrics, schedule, summarize


class TimingTests(unittest.TestCase):
    def test_pause_and_catch_up_are_not_drops(self):
        result = metrics([[120, 0, 15000, 0, 1], [120, 5000, 5000, 0, 1],
                          [123, 75000, 45000, 0, 23]])
        self.assertEqual((result["repeats"], result["batched"], result["maxBatch"]), (1, 1, 3))
        self.assertEqual((result["dropped"], result["over2"], result["airInterpolated"]), (0, 1, 1))
        self.assertEqual((result["wall"], result["engineSeconds"], result["logicHz"]), (.08, .05, 37.5))

    def test_counter_difference_excludes_warmup(self):
        result = metrics([[120, 0, 0, 4, 0], [130, 210000, 200000, 6, 0]])
        self.assertEqual(result["dropped"], 2)
        self.assertEqual(result["worstInterval"]["dropped"], 2)

    def test_clock_reset_is_rejected(self):
        with self.assertRaises(ValueError):
            metrics([[341, 0, 0, 0, 0], [1, 2000, 2000, 0, 0]])

    def test_recompute_committed_evidence(self):
        root = Path(__file__).resolve().parents[2] / "docs/task4/performance"
        for suite, hz, evidence in [("sizes", 165, root), ("panel", 165, root),
                                    ("soak", 60, root), ("panel", 165, root / "second")]:
            expected = json.loads((evidence / f"{suite}-{hz}.json").read_bytes())
            self.assertEqual(len(expected), 2 * len(list(schedule(suite))))
            for config in schedule(suite):
                stage, low = config[:2]
                for api, driver in APIS.items():
                    key = f"{suite}-{hz}-{stage}-{'low' if low else 'high'}-{driver}"
                    with self.subTest(key=key, folder=evidence.name):
                        data = json.loads(gzip.decompress((evidence / (key + ".json.gz")).read_bytes()))
                        result = summarize(data, api, config, hz)
                        self.assertEqual(result, expected[key])
                        parts = result.get("minutes", [result["combat"]])
                        for field in ["renders", "dropped", "overBudget", "batched"]:
                            self.assertEqual(sum(part[field] for part in parts), result["combat"][field])
                        data["info"]["badInputs"] = 1
                        with self.assertRaisesRegex(ValueError, "input/step"):
                            summarize(data, api, config, hz)


if __name__ == "__main__":
    unittest.main()
