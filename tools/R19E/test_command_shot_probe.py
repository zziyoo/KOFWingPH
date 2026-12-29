"""Synthetic mutations exercise the trace verifier. They never drive a battle."""
from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
from command_shot_projection import verify_boxes, verify_contact, verify_transaction


class ShotChecks(unittest.TestCase):
    def test_geometry_uses_both_facings_and_engine_edge_rule(self):
        for direction in (1, -1):
            box = [[[0, 0, 5, 4], 0, [0, 0]]]
            event = ["boxes", "receiver", 9, True, 1, 2, [0, 0, 0], 1, direction, box,
                     [10 * direction, 0, 0], 1, -direction, 0, 0, box, True]
            self.assertTrue(verify_boxes(event))
            event[10][0] += direction
            with self.assertRaises(ValueError):
                verify_boxes(event)
            event[-1] = False
            self.assertFalse(verify_boxes(event))
            event[9][0][1] = 1
            with self.assertRaises(ValueError):
                verify_boxes(event)

    def test_impact_requires_tested_boxes(self):
        self.assertEqual((None, None), verify_contact([], "actor", "peer", 1))
        for orphan in (["overlap", "peer", 11], ["impact", "actor", 10, 1100, 0, 0, 1]):
            with self.assertRaises(ValueError):
                verify_contact([orphan], "actor", "peer", 1)

    def test_creation_order_owner_and_latched_operands(self):
        body = list("abcde")
        snapshot = [0] * 8 + [1100, 7, 0, 0, 0, -30, 0, 1]
        operands = [["v", 52, 0, False]] * 2 + [["v", 50, 95, True], ["f", 10, 1, True], ["f", 37, 100, True]] * 2
        events = [
            ["action", "enter", "r", 0, 0, 0, 0, 77],
            ["P", 1100, 1100, 13, [snapshot] + [None]*9 + [[13, 6, 1]]],
            ["G", 1100, "b", "yes"], ["soundCall", "b", 4, 5, -1], ["soundMuted", "b"],
            ["G", 1100, "c", "yes"],
            *[["V", 1100, "c", "r", "r", "read", *x] for x in operands],
            ["shotBorn", 1100, "c", "r", 77, [-30, 0, 0], 1, 0, 60, 1, 0, 0, 77, 1100, 0,
             [30, 1, 0], 1, [4, 0, 0], 8110, 8111, 1, 0, True, 106, 10, 100, 100, 15, 15, [0, 12], [0, 10],
             [1, 1, 1, 1], [1, 1], [1, 1]],
            ["G", 1100, "d", "yes"],
            ["effectBorn", 1100, "d", 77, 3, 0, 77, 0, 8109, 0, [-30, 3, 0], 1, 1, -2, [1, 1], 5, True],
            ["G", 1100, "e", "no"],
        ]
        verify_transaction(events, body, "r", 1)
        for index, field, bad in ((3, 3, 3), (7, 9, True), (-4, 12, 100), (-4, 23, 107),
                                  (-4, 31, [2, 1, 1, 1]), (-4, 33, [1, 2]), (-2, 6, 100)):
            mutated = deepcopy(events)
            mutated[index][field] = bad
            with self.subTest(index=index, field=field), self.assertRaises(ValueError):
                verify_transaction(mutated, body, "r", 1)
        events[-4], events[-2] = events[-2], events[-4]
        with self.assertRaises(ValueError):
            verify_transaction(events, body, "r", 1)
