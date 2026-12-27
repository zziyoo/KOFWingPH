"""Small negative controls for the private trace verifier, independent of ZIPs."""
from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
import command_shot_prefix as p


class ShotPrefixTests(unittest.TestCase):
    def test_shared_consumer_order_and_carry(self):
        seed = 123
        draws = []
        last = seed
        for site in p.ROOT_ROLLS:
            last = last * 16807 % 2147483647
            draws.append(["dep", -2, site, "r", "rng", "-", 0, last])
        v50 = p.bounded(draws[0][-1], 95, 105)
        write = ["V", -2, p.ROOT_ROLLS[0], "r", "r", "set", "v", 50, v50, True]
        row = dict(pre=[["B", 2, 0, 0, seed]], events=[["P", -2], draws[0], write, *draws[1:],
                                                        ["P", -1], ["endSeed", last]])
        self.assertEqual(p.check_rng(row, seed, "r", "p2")[1], v50)
        for index, column, value in [(1, 3, "p2"), (2, 8, 0), (3, 2, p.ROOT_ROLLS[2]), (4, 7, last-1)]:
            other = deepcopy(row)
            other["events"][index][column] = value
            with self.subTest(index=index), self.assertRaises(ValueError):
                p.check_rng(other, seed, "r", "p2")

    def test_activation_reads_old_selector_and_first_helper(self):
        site = [-3, "ST2@3"]
        def read(target, key):
            return ["V", *site, "r", target, "read", "v", key, 0, False]
        events = [["P", -3], read("r", 59),
                  *[["Q", *site, "r", f"AI{i}", False] for i in range(51)],
                  read("r", 27), ["dep", *site, "r", "helper", "r", 0, 1],
                  read("r", 27), read("first", 59), ["G", *site, "no"], ["P", -2]]
        p.check_activation(events, "r", None, "first", None, True)
        for index, column, value in [(3, -1, True), (-3, 4, "sibling"), (-5, -2, 21250), (-4, -1, True)]:
            other = deepcopy(events)
            other[index][column] = value
            with self.subTest(index=index), self.assertRaises(ValueError):
                p.check_activation(other, "r", None, "first", None, True)
