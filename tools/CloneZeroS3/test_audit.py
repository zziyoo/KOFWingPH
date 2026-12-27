"""Negative controls for the independent cross-runtime comparison."""
from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from scenarios import buttons, cases
from projection import compare, normalize_events, select


class ProjectionTests(unittest.TestCase):
    def test_compare_distinguishes_pending_order_ownership_and_signed_zero(self):
        actor = dict(Owner=0, AnimOwner=1, VelBits=[0, 0, 0], Ctrl=False, Pending=True,
                     Vars={"5": 0}, Buffer={"Ages": [1, -2]}, GetHit={"Shake": 4})
        frame = dict(Frame=1, Done=False, Events=[["site", 0, 0, "CMD@847", 0, 7],
                                                ["request", 0, 0, 200, 0, 0, 0]],
                     End=dict(Roots=[actor]))
        compare(frame, deepcopy(frame), "original")
        for change in ({"Owner": 1}, {"AnimOwner": 0}, {"VelBits": [-2147483648, 0, 0]},
                       {"Ctrl": 0}, {"Pending": False}, {"Vars": {}}, {"GetHit": {"Shake": 3}},
                       {"Buffer": {"Ages": [2, -2]}}):
            other = deepcopy(frame)
            other["End"]["Roots"][0].update(change)
            with self.assertRaises(ValueError):
                compare(frame, other, "mutated")
        bad = deepcopy(frame)
        bad["Events"].reverse()
        with self.assertRaises(ValueError):
            compare(frame, bad, "out of order")

    def test_event_file_and_line_must_agree(self):
        native = [["site", 0, 0, "Zero2k0.cns@431", 205, 0], ["anim", 1, 0, 231, 0, 231, 0]]
        core = [dict(Kind="site", Seat=0, Helper=0, Site="ST@431", State=205, Time=0, Anim=200, AnimOwner=0),
                dict(Kind="anim", Seat=1, Helper=0, Site="", State=231, Time=0, Anim=231, AnimOwner=0)]
        self.assertEqual(normalize_events(native, True), normalize_events(core, False))
        changed = deepcopy(native)
        changed[0][3] = "Zero2k0_common.cns@431"
        self.assertNotEqual(normalize_events(changed, True), normalize_events(core, False))

    def test_absent_field_cannot_shrink_projection(self):
        with self.assertRaises((KeyError, ValueError)):
            select({"Ctrl": False}, ("Ctrl", "Life"))

    def test_mirrored_cases_cover_the_frozen_inputs(self):
        scripts = list(cases())
        self.assertEqual(40, len(scripts))
        self.assertEqual(8620, sum(len(list(buttons(case, side))) for case in scripts for side in (0, 1)))
        jab = next(c for c in scripts if c[0] == "near0")
        self.assertEqual([(0, 4)] * 27 + [(0, 0), (0, 128)], list(buttons(jab, 1))[:29])

    def test_command_progress_includes_timers_and_variants(self):
        from projection import command_buffer
        reader = dict(SocdAllow=[True] * 4, SocdFirst=[False] * 4, ButtonAssistBuffer=[False] * 9)
        native = dict(Ages=[1]*17, Previous=[0]*17, Reader=reader,
                      Active=[[59, 0, 0, 2, 0, False, [False, True, False], [0, 1, 0]]])
        variant = dict(Group=59, Index=0, Remaining=0, Age=2, StepAge=0, Complete=False,
                       Completed=[False, True, False], Timers=[0, 1, 0])
        actual = native | dict(Active=[variant])
        compare(command_buffer(native, True), command_buffer(actual, False), "tap")
        for key, value in (("Timers", [0, 2, 0]), ("Index", 1), ("Remaining", 1), ("Complete", True)):
            bad = actual | dict(Active=[variant | {key: value}])
            with self.assertRaises(ValueError):
                compare(command_buffer(native, True), command_buffer(bad, False), "stale tap")
