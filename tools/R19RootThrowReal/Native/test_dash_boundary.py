"""Adversarial checks against the private dash capture. No state writes to a match."""
import os
from pathlib import Path
import unittest

from dash_boundary import observe, pair, trials


class DashBoundaryTests(unittest.TestCase):
    def test_timing_is_controlled_by_inputs(self):
        entered = {}
        for name, seat, edge, delay, spec in trials():
            run, down, diagonal, back, button, tap = spec["pads"][-6:]
            self.assertEqual(tap, [seat, 292+delay, 292+delay, 4 if seat else 8])
            self.assertEqual(run, [seat, tap[1]+3, edge-44, tap[-1]])
            self.assertEqual([r[1] for r in (down, diagonal, back, button)], list(range(edge-43, edge-39)))
            self.assertEqual([r[-1] for r in (down, diagonal, back, button)],
                             [2, 10 if seat else 6, 8 if seat else 4, 16])
            entered[edge, seat, delay] = run[2]-run[1]+1
        self.assertEqual(len(entered), 8)
        for seat in (0, 1):
            for edge in (373, 374):
                self.assertEqual(entered[edge, seat, edge-364], 26)
                self.assertEqual(entered[edge, seat, edge-363], 25)

    @unittest.skipUnless(os.getenv("R19_DASH_ROOM"), "private paired dash traces required")
    def test_corrupt_observations_cannot_establish_contact(self):
        work = Path(os.environ["R19_DASH_ROOM"])
        name, seat, edge, delay, spec = next(trials())
        rows = pair(work, name, spec, None)
        self.assertEqual(observe(rows, seat, edge, delay, spec)[1]["activeIndex"], 3)
        for t, who, event, key, replacement in (
            (304, 0, "request", 28, [999]), (307, 0, "end", 11, 51.5),
            (332, 0, "end", 19, False), (374, 1, "mask-check", 29, []),
            (375, 0, "acquire", 9, 0), (375, 1, "end", 18, False),
            (376, 1, "end", 5, 1), (376, 1, "end", 11, 279),
            (477, 1, "paid", 10, 0),
        ):
            with self.subTest(t=t, who=who, event=event, key=key):
                altered = [r[:] for r in rows]
                row = next(r for r in altered if r[:3] == [t, event, who])
                row[key] = replacement
                with self.assertRaises(ValueError):
                    observe(altered, seat, edge, delay, spec)


if __name__ == "__main__":
    unittest.main()
