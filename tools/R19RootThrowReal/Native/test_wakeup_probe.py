"""Small counterexamples for the native classifier. No character data needed."""
import unittest

from wakeup_probe import compare, matrix, summary


def row(t, event, seat, detail, slots=None):
    data = [None] * 30
    data[:5] = [t, event, seat, seat + 10, 0]
    data[28:] = [detail, slots or []]
    return data


class Classification(unittest.TestCase):
    def setUp(self):
        self.first = row(94, "acquire", 0, [11, 1025, 1, 1500])
        self.first[4] = 1500
        self.slots = [[1, 2, 7, True, False, -1, -1, -1, -1]]
        self.rejected = row(373, "immune", 1, [10, 129], self.slots)

    def probe(self, geometry):
        check = row(373, "mask-check", 1, [10, 129, 1, 800, geometry], self.slots)
        return summary([self.first, check, self.rejected], 0, 373, "nt")

    def test_gate_rejection_outside_reach_is_not_throw_protection(self):
        self.assertEqual("geometry-miss", self.probe(False)["verdict"])

    def test_unknown_geometry_is_not_throw_protection(self):
        self.assertEqual("unclassified-miss", self.probe(None)["verdict"])

    def test_overlapping_rejection_with_active_mask(self):
        self.assertEqual("observed-rejection", self.probe(True)["verdict"])

    def test_another_issuer_does_not_prove_a_rejection(self):
        self.rejected[28][0] = 12
        self.assertEqual("unclassified-miss", self.probe(True)["verdict"])

    def test_fallback_strike_does_not_erase_denied_nt(self):
        check = row(373, "mask-check", 1, [10, 129, 1, 800, True], self.slots)
        strike = row(380, "acquire", 0, [11, 65, 1, 215])
        strike[4] = 215
        result = summary([self.first, check, self.rejected, strike], 0, 373, "nt")
        self.assertEqual(("observed-rejection", [], [[380, 215, 65]]),
                         (result["verdict"], result["acquired"], result["other"]))

    def test_saved_slots_are_compared_and_duplicate_loads_rejected(self):
        end = row(373, "end", 1, [], self.slots)
        loaded = row(373, "loaded", 1, [], self.slots)
        compare([end], [end, loaded])
        with self.assertRaises(ValueError):
            compare([end], [end, loaded, loaded])
        loaded[29] = []
        with self.assertRaises(ValueError):
            compare([end], [end, loaded])

    def test_unique_cases_cover_original_and_extended_matrix(self):
        cases = list(matrix())
        self.assertEqual(136, len({case[0] for case in cases}))
        self.assertEqual(56, sum(c[0].startswith("wake-") and c[4] == 0 for c in cases))

    def test_another_move_does_not_count_as_success(self):
        with self.assertRaises(ValueError):
            summary([self.first, row(373, "acquire", 0, [11, 1025, 1, 1500])], 0, 373, "nt")


if __name__ == "__main__":
    unittest.main()
