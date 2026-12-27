"""Public counterexamples and opt-in checks against the original, local archives."""
import os
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent / "literal_dispatch"))
import reversal_source as source


class BirthChecks(unittest.TestCase):
    def test_helper_namespace_is_checked_across_both_values(self):
        import command_helper_birth as birth
        slot = ("var", 27)
        self.assertEqual(birth.id_domain(("+", 8, slot)), {8, 21258})
        self.assertEqual(birth.id_domain(("+", slot, 8)), {8, 21258})
        for operand in [("var", 28), ("-", slot, 1), ("+", slot, slot), 0.5]:
            with self.assertRaises(ValueError):
                birth.id_domain(operand)

    def test_body_boundary_follows_air(self):
        import command_helper_birth as birth
        self.assertEqual(birth.body_boundary([2, 3, 6], 2, 1), 3)
        self.assertEqual(birth.body_boundary([4, 3, 6], 2, 1), 5)
        for times, element, offset in [([2, 0], 2, 0), ([2, -1], 1, 0),
                                       ([2, 3], 0, 1), ([2, 3], 3, 0), ([2, 3], 1, 2)]:
            with self.assertRaises(ValueError):
                birth.body_boundary(times, element, offset)

    def test_no_synthetic_closure_or_missing_creator(self):
        import command_helper_birth as birth
        phases = {phase: {"root": [], "object": []} for phase in source.d.PHASES}
        phases["parsed"] = {"root": [1100], "object": [12000]}
        birth.check_phases(phases)
        for phase in source.d.PHASES[1:]:
            for kind, n in (("root", 1100), ("object", 12000)):
                phases[phase][kind].append(n)
                with self.assertRaises(ValueError):
                    birth.check_phases(phases)
                phases[phase][kind].clear()
        phases["parsed"]["object"].clear()
        with self.assertRaises(ValueError):
            birth.check_phases(phases)

    def test_reject_cross_role_alias(self):
        import command_helper_birth as birth
        phases = {phase: {"root": [], "object": []} for phase in source.d.PHASES}
        phases["parsed"] = {"root": [1100, 12000], "object": [12000]}
        with self.assertRaises(ValueError):
            birth.check_phases(phases)


@unittest.skipUnless(os.getenv("NEWKOF_D10_ARCHIVES"), "private D10 archives not configured")
class ArchiveChecks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        import command_helper_birth as birth
        cls.birth = birth
        cls.archives = sorted(Path(os.environ["NEWKOF_D10_ARCHIVES"]).glob("*.zip"))
        cls.ir, cls.actor, cls.peer, cls.pins = birth.load(cls.archives)

    def test_source_program_without_a_birth_schedule(self):
        result = self.birth.generate(self.ir, self.actor, self.peer, self.pins)
        self.assertEqual([result[k] for k in ("setOrdinal", "idSlot", "idValue", "helperOrdinal",
                                             "idBase", "helperState", "bodyStopTime")],
                         [21, 27, 21250, 153, 10000, 12000, 13])
        self.assertFalse(result["dependencyClosed"] or result["finalLinked"])
        self.assertFalse(any("birth" in key.lower() for key in result))

    def test_opening_pause_requires_actor_route_and_move_grant(self):
        generate = lambda: self.birth.generate(self.ir, self.actor, self.peer, self.pins)
        self.assertEqual(generate().get("openingPauseTicks"), 120)
        for state, ordinal in [(5900, 4), (190, 2), (192, 1), (192, 4)]:
            seq = source.rows(self.ir, state)
            old = seq.pop(ordinal-1)
            try:
                with self.assertRaises(ValueError):
                    generate()
            finally:
                seq.insert(ordinal-1, old)
        entries = source.rows(self.ir, 192)[3]["entries"]
        original = entries[-1]
        try:
            entries[-1] = ("movetime", "119")
            with self.assertRaises(ValueError):
                generate()
        finally:
            entries[-1] = original

    def test_missing_prefix_competing_writer_missing_timer_and_unproved_body(self):
        for state, ordinal in [(-3, 1), (-2, 8), (-2, 21), (-2, 22), (-2, 153),
                               (-1, 1), (-1, 19), (12000, 1), (12000, 20), (12000, 26),
                               (1100, 1), (1100, 3)]:
            with self.subTest(state=state, ordinal=ordinal):
                seq = source.rows(self.ir, state)
                old = seq.pop(ordinal-1)
                try:
                    with self.assertRaises(ValueError):
                        self.birth.generate(self.ir, self.actor, self.peer, self.pins)
                finally:
                    seq.insert(ordinal-1, old)

    def test_different_opponent_and_wrong_archive_set_rejected(self):
        with self.assertRaises(ValueError):
            self.birth.generate(self.ir, self.actor, self.actor, self.pins)
        with self.assertRaises(ValueError):
            self.birth.generate(self.ir, self.actor, dict(self.peer, name="unverified"), self.pins)
        with self.assertRaises(ValueError):
            self.birth.load(self.archives[:-1] + [self.archives[0]])

    def test_alias_from_another_creator_and_changed_command_defaults(self):
        creator = source.rows(self.ir, 191)[0]
        field, = [f for f in creator["expressions"] if f["field"] == "id"]
        old = field["ast"]
        field["ast"] = source.parse_expression("31250").document()
        try:
            with self.assertRaises(ValueError):
                self.birth.generate(self.ir, self.actor, self.peer, self.pins)
        finally:
            field["ast"] = old
        self.ir["otherSections"].append(dict(file=self.ir["sourceInfo"]["commandMember"],
                                             title="defaults", entries=[("command.time", "9")]))
        try:
            with self.assertRaises(ValueError):
                self.birth.generate(self.ir, self.actor, self.peer, self.pins)
        finally:
            self.ir["otherSections"].pop()
