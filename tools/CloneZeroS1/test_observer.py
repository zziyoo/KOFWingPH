"""Small synthetic mutation tests. No ZIP, game installation or trace required."""
from collections import Counter
from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from CloneZeroS1.audit import ROWS, checked_rows, helpers, inputs, line, mirror, sites, split


class ObserverTest(unittest.TestCase):
    def test_header_is_validated_separately(self):
        header = [line(["file", i]) for i in range(150)]
        swapped = header[1::-1] + header[2:]
        options = {"ST": header, "ST0": swapped}
        for slot, rows in options.items():
            self.assertEqual(split(b"".join(rows) + b"{}\n", options), (slot, [b"{}\n"]))
        with self.assertRaises(ValueError):
            split(b"".join(header[:-1] + [header[0]]), options)

    def test_detects_restored_and_subsequent_drift(self):
        row = dict.fromkeys(ROWS)
        row.update(t=2, f=125, buffers={"0": [2, 4]}, end={"Seed": 5}, mask=2, cmd={"0": ["down"]})
        loaded = dict(row, restored=row["end"], restoredBuffers=row["buffers"])
        self.assertEqual(list(checked_rows([line(row)], [line(loaded)])), [row])
        for key, value in (("restored", {"Seed": 6}), ("restoredBuffers", {"0": [2, 5]}),
                           ("cmd", {}), ("sites", []), ("phases", []), ("mask", 0)):
            changed = dict(loaded, **{key: value})
            with self.subTest(key=key), self.assertRaises(ValueError):
                list(checked_rows([line(row)] * 2, [line(loaded), line(changed)]))
        with self.assertRaises(ValueError):
            list(checked_rows([line(row)], []))

    def test_helper_write_precedes_destroy_and_effect_survives(self):
        row = dict(f=123, t=0, cmd={"0": ["up"], "20000": ["up"]}, buffers={"0": []},
                   sites=[[20000, "ST0@1414", 20000, 123, None], [20000, "ST0@1429", 20000, 123, -1]],
                   end=dict(Helpers=[[8000, 58, [8000, 124, False, 1, 8500, 1, 0, 0, 0, 0, 1, 0, False], {}, {}]],
                            Explods=[[4000, 58, 1065353216, 1], [4002, 58, 0, 1]]))
        self.assertFalse(helpers(row, 0, True, ["up"]))
        for path in (("sites", 1, 4), ("end", "Explods", 0, 1), ("end", "Explods", 1, 3),
                     ("end", "Helpers", 0, 2, 1)):
            bad = deepcopy(row)
            target = bad
            for key in path[:-1]:
                target = target[key]
            target[path[-1]] += 1
            with self.subTest(path=path), self.assertRaises(ValueError):
                helpers(bad, 0, True, ["up"])
        with self.assertRaises(ValueError):
            helpers(dict(row, cmd={"0": ["up"]}), 0, True, ["up"])

    def test_missing_minus_three_and_landing_order(self):
        phases = [[0, k] for k in (-4, -3, -2, -1, 50, -10, 52)] + [[8000, k] for k in (-4, 8000, -10)]
        row = dict(f=42, pre={"Root": [50]}, end={"Root": [52]}, sites=[], phases=phases)
        sites(row, False, {}, Counter())
        for bad in (phases[:1] + phases[2:], phases[:5] + phases[6:4:-1] + phases[7:]):
            with self.assertRaises(ValueError):
                sites(dict(row, phases=bad), False, {}, Counter())

    def test_facing_maps_left_to_forward_only_for_second_seat(self):
        buf = [True, [True] * 4, -1, -1, -1, 1, -1, 1, -1, -1, -1, []]
        row = dict(mask=4, cmd={"0": ["fwd"]}, input={"0": buf})
        self.assertEqual(inputs(row, 1, {}), ["fwd"])
        buf[7], buf[8] = buf[8], buf[7]
        with self.assertRaises(ValueError):
            inputs(row, 1, {})

    def test_rejects_one_bit_motion_drift(self):
        point = dict(Seed=1, Integers={}, Floats={}, Sys={}, Kind=["S", "I", "S"],
                     Motion=[-1027735552, 0, 0, 0], Root=[0] * 13)
        left = dict(pre=point, end=point, cmd={}, phases=[])
        right = deepcopy(left)
        right["pre"]["Motion"][0] = 1119748096
        mirror([left], [right])
        right["end"]["Motion"][2] += 1
        with self.assertRaises(ValueError):
            mirror([left], [right])


if __name__ == "__main__":
    unittest.main()
