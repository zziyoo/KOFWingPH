"""Public counterexamples for D8's private dependency observer."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
import reversal_prefix as check


class PrefixChecks(unittest.TestCase):
    def test_shared_rng_needs_nonlocal_draws(self):
        draws = [16807, 282475249, 1622650073]
        check.verify_draws(1, draws, draws[-1])
        for changed in [draws[1:], draws[::2], draws[:-1], draws[::-1]]:
            with self.assertRaises(ValueError):
                check.verify_draws(1, changed, draws[-1])
        self.assertEqual([95, 105], [check.bounded(n, 95, 105) for n in (1, check.MAX-1)])

    def test_rng_in_rejected_sound_conditions(self):
        pair = [(33, 1), (52, 1)]
        third = (53, check.MAX-1)  # Rand(0,999) yields 999.
        check.sound_gates(pair, 0, 95, ["no", "no"])
        check.sound_gates([*pair, third], 4, 95, ["no", "yes"])
        for draws, damage, value in [(pair[:-1], 0, 95), (pair, 4, 95), ([*pair, third], 0, 95),
                                     (pair[::-1], 0, 95), (pair, 0, 96)]:
            with self.assertRaises(ValueError):
                check.sound_gates(draws, damage, value, ["no", "no"])

    def test_meter_uses_count_and_side(self):
        counts = [(4530, 0), (4531, 1)]
        check.effect_pair(1, 1100, counts, ["yes", "no"])
        check.effect_pair(2, 1100, counts, ["no", "no"])
        with self.assertRaises(ValueError):
            check.effect_pair(2, 1100, counts, ["yes", "no"])
        with self.assertRaises(ValueError):
            check.effect_pair(1, 1100, counts[::-1], ["yes", "no"])

    def test_previous_write_and_missing_key_are_distinct(self):
        old = [(i, "read", 53, 0, True) for i in (13, 14, 15)]
        writes = [(154, "set", 53, 0, True), (156, "set", 58, 0, True)]
        gate = [(165, "read", 52, 0, False), (166, "read", 51, 0, False),
                (167, "read", 51, 0, False), (170, "set", 45, 1, True), (172, "read", 45, 1, True)]
        check.check_vars(old + writes + gate, 12, False)
        check.check_vars(writes + gate, 11, False)
        for changed in [writes + old + gate, old[1:] + writes + gate, old + writes[::-1] + gate,
                        old + writes + [(165, "read", 52, 0, True)] + gate[1:]]:
            with self.assertRaises(ValueError):
                check.check_vars(changed, 12, False)

    def test_both_command_helpers_must_run(self):
        sites, actors = ["a", "b"], ["first", "second"]
        gates = [["child", actor, site, "no"] for actor in actors for site in sites]
        check.child_frame(gates, actors, sites)
        for wrong in [gates[:2], gates[::-1], gates[:2] * 2,
                      gates[:3] + [["child", "second", "b", "yes"]]]:
            with self.assertRaises(ValueError):
                check.child_frame(wrong, actors, sites)
