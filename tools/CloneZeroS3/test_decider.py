"""The extra match must be decided by the two live roots, including on the mirrored side."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from decider import keys, transition


class DeciderTests(unittest.TestCase):
    def test_each_seat_enters_the_rubber_match_from_its_own_world(self):
        self.assertEqual((0, 0), keys(None, 0))
        for side in (0, 1):
            a = dict(X=-60, Life=1500, Ctrl=True, Power=100)
            b = dict(X=60, Life=1500, Ctrl=True, Power=200)
            for number in (1, 2, 3):
                state = dict(Round=number, Roots=[a, b], Phase=2)
                left = (side == 0) != (number == 2)
                self.assertEqual((8, 0) if left else (0, 4), keys(state, side))
                a["X"] = 20
                self.assertEqual((256, 0) if left else (0, 256), keys(state, side))
                for which in (a, b):
                    which["Ctrl"] = False
                    self.assertEqual((0, 0), keys(state, side))
                    which["Ctrl"] = True
                self.assertEqual((0, 0), keys(state | {"Phase": 3}, side))
                a["X"] = -60

    def test_round_reset_requires_both_health_and_power_carry(self):
        before = dict(Round=2, Roots=[{"Life": 0, "Power": 2151}, {"Life": 390, "Power": 3000}],
                      Wins=[1, 1])
        after = dict(Round=3, Wins=[1, 1], Roots=[{"Life": 1500, "Power": 2151, "State": 5900},
                                                   {"Life": 1500, "Power": 3000, "State": 5900}])
        self.assertEqual([2151, 3000], transition(before, after))
        for key, value in (("Life", 0), ("Power", 2999), ("State", 0)):
            changed = after | {"Roots": [after["Roots"][0], after["Roots"][1] | {key: value}]}
            with self.assertRaises((RuntimeError, ValueError)):
                transition(before, changed)
