"""Synthetic mutations of verifier inputs only. No native traces are checked in."""
from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
import command_impact_native as impact


def tail(stalls=0):
    # A projectile already landed at t3. The cursor may stall independently
    # of physical age before the engine invalidates the allocation.
    launch, hit, actor = 2, 3, 77

    def event(phase, t, clock, speed):
        return ["projectile", phase, 0, actor, 1100, t-launch, [9, 1, 0], 1, 8110,
                [clock, 0, 0], 0, 1, 0, False, False, [speed, 0, 0]]

    rows = {launch: {"events": [["shotBorn", 1100, "site", "r", actor]]},
            hit: {"events": [event("end", hit+1, 3, 4)]}}
    for age, clock in enumerate([0]*stalls + list(range(29))):
        t = hit+1+age
        start = event("initial", t, clock if age else 3, 0 if age else 4)
        update = event("updated", t, clock, 0)
        events = [start]
        if age == 0:
            events.append(["spent", actor, 1, [0, 0, 0]])
        if clock == 28:
            events.append(["free", actor, 1, t-launch])
            update[4], update[9] = -(2**31), None
            events.append(update)
        else:
            events.extend([update, event("preTick", t, clock, 0), event("postTick", t+1, clock, 0),
                           event("end", t+1, clock, 0)])
        rows[t] = {"pre": [], "events": events}
    return rows


class ImpactChecks(unittest.TestCase):
    def test_miss_changes_only_real_opponent_input(self):
        for seat in (1, 2):
            parent, miss = [impact.capture.plan(c, seat) for c in ("parent", "miss")]
            self.assertEqual(parent["moves"], miss["moves"][:-1])
            self.assertEqual(miss["moves"][-1], dict(Side=3-seat, From=40, To=47, Keys="U"))
            self.assertEqual(parent.get("gap"), miss.get("gap"))
            self.assertEqual(parent.get("peer"), miss.get("peer"))
            near, guard = [impact.capture.plan(c, seat) for c in ("near", "nearGuard")]
            self.assertEqual(near["moves"], guard["moves"][:-1])
            self.assertEqual(guard["moves"][-1], dict(Side=3-seat, From=33, To=72,
                                                   Keys="R" if seat == 1 else "L"))
            self.assertEqual(near["gap"], guard["gap"])

    def test_release_follows_cursor_even_with_repeat_draws(self):
        for stalls in (0, 3, 8):
            self.assertEqual(impact.release(tail(stalls), 1, 2, 3), (4, 32+stalls))

    def test_owner_eligibility_and_release_cutoff(self):
        original = tail()
        for tick, field, bad in ((5, 3, 42), (5, 10, 1), (32, 9, [27, 6, 9])):
            rows = deepcopy(original)
            rows[tick]["events"][0][field] = bad
            with self.subTest(tick=tick, field=field), self.assertRaises(ValueError):
                impact.release(rows, 1, 2, 3)
        original[4]["events"].append(["eligible", "p2"])
        with self.assertRaises(ValueError):
            impact.release(original, 1, 2, 3)

    def test_overlap_keeps_contact_hitpause_and_age(self):
        row = dict(t=60, pre=[], events=tail()[4]["events"])
        prior = impact.paired_view(row, 60)
        copy = deepcopy(row)
        copy["events"][0][9][0] += 1
        self.assertEqual(prior, impact.paired_view(copy, 60))
        for column in (3, 5, 10, 11, 12, 14):
            copy = deepcopy(row)
            copy["events"][0][column] += 1
            self.assertNotEqual(prior, impact.paired_view(copy, 60))
