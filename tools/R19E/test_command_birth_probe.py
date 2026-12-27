"""Synthetic counterexamples for the local D10 trace verifier only."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
from command_birth_projection import check_site, verify_time


class BirthChecks(unittest.TestCase):
    def test_count_must_precede_spawn_and_use_actual_owner(self):
        who, site = "r", "s"
        read = ["V", -2, site, who, who, "read", "v", 27, 0, False]
        events = [
            ["V", -2, site, who, who, "read", "v", 59, 0, False],
            read, ["dep", -2, site, who, "helper", who, 10000, 0],
            ["G", -2, site, "yes"], read,
            ["born", -2, site, who, "1h10000#9", 10000, 12000, 42, 42, 0],
        ]
        self.assertEqual((10000, 0, "1h10000#9"), check_site(events, who, site, None, []))
        for corrupt in (events[:-1], events[:2]+events[3:4]+events[2:3]+events[4:],
                        events[:-1]+[[*events[-1][:-2], 43, 0]],
                        events[:1]+[[*read[:-1], True]]+events[2:]):
            with self.assertRaises(ValueError):
                check_site(corrupt, who, site, None, [])
        with self.assertRaises(ValueError):
            check_site(events, who, site, None, [10000])

    def test_live_count_is_scoped_to_dynamic_id(self):
        events = [
            ["V", -2, "s", "p2", "p2", "read", "v", 59, 0, False],
            ["V", -2, "s", "p2", "p2", "read", "v", 27, 21250, True],
            ["dep", -2, "s", "p2", "helper", "p2", 31250, 1],
            ["G", -2, "s", "no"],
        ]
        self.assertEqual((31250, 1, None), check_site(events, "p2", "s", 21250, [10000, 31250]))
        with self.assertRaises(ValueError):
            check_site(events, "p2", "s", 21250, [10000])

    def test_child_uses_its_own_pause_and_clock(self):
        verify_time(12, 12, 13, False, 0)
        verify_time(12, 12, 12, True, 0)
        verify_time(12, 12, 12, False, 4)
        for before, after, frozen in [(13, 14, False), (12, 12, False), (12, 13, True)]:
            with self.assertRaises(ValueError):
                verify_time(12, before, after, frozen, 0)

    def test_root_body_cannot_run_before_the_command_pass(self):
        from command_birth_projection import phases

        source = {-3: ["a"], -2: ["b", "c"], -1: ["d"]}
        valid = [["action", "enter", "r"], ["P", -4], ["P", -3], ["G", -3, "a", "no"],
                 ["P", -2], ["G", -2, "b", "no"], ["G", -2, "c", "no"],
                 ["P", -1], ["G", -1, "d", "no"], ["P", 0], ["P", -10], ["action", "exit", "r"]]
        phases(valid, source, False, 0, "r")
        for corrupt in (valid[:5] + valid[6:], valid[:7] + valid[9:10] + valid[7:9] + valid[10:]):
            with self.assertRaises(ValueError):
                phases(corrupt, source, False, 0, "r")
