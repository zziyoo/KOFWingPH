"""Small adversarial comparisons. All records are synthetic and held in memory."""
from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from CloneZeroS1.compare import check, parse, project, windows


class CompareTest(unittest.TestCase):
    def setUp(self):
        self.row = dict(t=9, f=132, mask=4, cmd={"0": ["BB"]},
                        input={"0": [False, [], 1, -1, -1, 1, -1, -1, 1, -1, -1, []]},
                        pre={"Integers": {"12": 0}}, end={"Motion": [4, 0, 0, 0]},
                        sites=[[0, "CMD@698", 20, 0, None], [20000, "ST0@1429", 20000, 132, -1]],
                        changes=[[0, "request", [20]], [0, "request", [105]]])
        self.golden = project(self.row, "synthetic", 0)

    def test_rejects_changes_even_if_final_position_agrees(self):
        for path, value in [
                (("requests",), [105]), (("sites", 0, 2), 105), (("sites", 1, 4), None),
                (("cmd", "0"), []), (("windows", "0", 2), 1), (("ages", "0", 0), 1),
                (("pre", "Integers", "12"), False), (("pre", "Integers"), {}),
                (("end", "Motion", 2), -2147483648)]:
            actual = deepcopy(self.golden)
            target = actual
            for k in path[:-1]:
                target = target[k]
            target[path[-1]] = value
            with self.subTest(path=path), self.assertRaises(ValueError):
                check(self.golden, actual, "test")

    def test_window_requires_a_completed_step(self):
        buf = self.row["input"]["0"]
        buf[11] = [[59, 0, 0, 2, [False, False, False], [0, 0, 0]],
                   [60, 0, 0, 4, [False, True, False], [0, 1, 0]],
                   [61, 0, 0, 1, [True, False], [1, 0]]]
        self.assertEqual([0, 0, 6, 2, 17], windows(buf))

    def test_duplicate_fields(self):
        with self.assertRaises(ValueError):
            parse(b'{"t":1,"t":1}')


if __name__ == "__main__":
    unittest.main()
