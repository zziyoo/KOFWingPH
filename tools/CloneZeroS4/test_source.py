"""Adversarial changes to the actual selected controller/animation scope."""
from copy import deepcopy
import os
from pathlib import Path
import unittest

from tools.CloneZeroS2 import e5
from tools.CloneZeroS3 import program as s3
from tools.CloneZeroS4.rules import Entry, reflect, Incoming, register, redirect
from tools.CloneZeroS4 import audit, link
from CloneZeroS0.source import Source


def source_cases(source):
    # Avoid copying the unselected character library for every negative.
    actions = {*link.BODIES, 9002}
    actions.update(int(dict(source.state(n)["entries"])["anim"]) for n in link.CANCEL_ONLY)
    focused = Source({}, {}, dict(
        parseIssues=[], airDiagnostics=[],
        states=[source.state(n) for n in (*link.BODIES, *link.CANCEL_ONLY, -1, -2, 5000)],
        commands=[c for c in source.ir["commands"] if c["line"] == 259],
        actions=[source.action(n) for n in actions]), {})

    def row(z, n, op, index=0):
        return e5.controllers(z, n, op)[index]

    def change(z, n, op, key, value, index=0):
        c = row(z, n, op, index)
        items = c["entries"]
        i, = [i for i, (k, _) in enumerate(items) if k == key]
        items[i] = (key, value)

    class SourceChecks(unittest.TestCase):
        def test_default_off(self):
            with self.assertRaisesRegex(ValueError, "opt-in"):
                link.inspect(source, Entry(0, 1000, 653))

        def test_link_both_seats(self):
            for seat in (0, 1):
                plan = link.inspect(source, Entry(seat, 1000, 653), hidden=True)
                self.assertEqual((76, 208), (plan.ticks, plan.start_power))
                self.assertEqual([13, 15, 17, 19, 21, 24], [r.tick for r in plan.activations])
                self.assertEqual([(13, 14, 3205), (15, 16, 3213), (17, 18, 3221),
                                  (19, 20, 3229), (21, 22, 3237), (24, 25, None)],
                                 [register(r, 1000+i, contact=True) for i, r in enumerate(plan.activations)])
                self.assertEqual([167, 58], [sum(channel) for channel in zip(*plan.damage)])
                self.assertEqual((24, 78, 29, 108), plan.strike_box)
                last = plan.activations[-1].ident
                for mode, n, dest in (("hit", 1005, 5100), ("stand", 1006, 0), ("crouch", 1007, 0)):
                    self.assertEqual((1-seat, seat, n, 1-seat, dest),
                                     redirect(plan.targets, seat, last, 1005, mode))
                self.assertEqual((13, 23), (plan.sensor.birth, len(plan.sensor.boxes)))
                self.assertEqual((9001, 9002, 12, 111), plan.projectile)
                self.assertEqual((55, 65), plan.origin)
                self.assertEqual((-22, 10, -6, 6), plan.return_box)
                # Invented positions. At the same X/Y only the later high box can see this AP.
                direction = 1-2*seat
                ap = Incoming(1-seat, 17, 8100, -10*direction, 0, 30*direction, 125)
                for t in (12, 13, 24, 36):
                    self.assertIsNone(reflect(plan.sensor, plan.projectile, seat, t, ap, 18))
                for t in (25, 35):
                    self.assertEqual((seat, 17, 18, 9001, 12*direction, 111, t, t+1, t+4),
                                     reflect(plan.sensor, plan.projectile, seat, t, ap, 18))

        def test_joint_input_predicts_override_before_opening_history(self):
            for seat in (0, 1):
                plan = link.inspect(source, Entry(seat, 1000, 653), hidden=True)
                edge = audit.joint_probe(plan, seat)
                self.assertEqual((seat, 1, 2, 9001, 12*(1-2*seat), 111, 25, 26, 29), edge)
                # Change only the invented vertical position. Lower crosses the earlier box.
                self.assertEqual(20, audit.joint_probe(plan, seat, height=65).override)
                self.assertIsNone(audit.joint_probe(plan, seat, height=155))

        def test_nominal_debits_and_low_guard_reentry(self):
            from tools.CloneZeroS4.rules import nominal
            for seat in (0, 1):
                plan = link.inspect(source, Entry(seat, 1000, 653), hidden=True)
                for name, damage, schedule in (
                        ("hit", 167, ((0, seat, 1005), (65, 1-seat, 5100))),
                        ("stand", 58, ((0, seat, 1006), (18, 1-seat, 0))),
                        ("crouch", 58, ((0, seat, 1007), (1, seat, 1006), (19, 1-seat, 0)))):
                    payments, owners = nominal(plan, seat, name)
                    self.assertEqual([14, 16, 18, 20, 22, 25], [p.tick for p in payments])
                    self.assertEqual([1, 2, 3, 4, 5, 5], [p.count for p in payments])
                    self.assertEqual((damage, 1600, 120), payments[-1][-3:])
                    self.assertEqual(schedule, owners)
                self.assertEqual(((), ()), nominal(plan, seat, "whiff"))
                with self.assertRaises(ValueError):
                    nominal(plan, seat, "mixed")

        def test_historical_observers_never_supply_the_source_plan(self):
            report = audit.crosscheck(source)
            self.assertEqual([167, 58], report["contactTotals"])
            self.assertEqual(16, report["comparedGroundCases"])
            self.assertEqual(2, report["comparedJointCases"])
            self.assertFalse(report["runtimeAdmitted"])

        def test_neutral_only_and_preserve_s3(self):
            self.assertTrue(set(s3.STATES).isdisjoint({250, 1000, 1005, 1006, 1007, 9000, 9001, 9002}))
            with self.assertRaisesRegex(ValueError, "1000"):
                s3.state(source, 1000)
            with self.assertRaisesRegex(ValueError, "ST@3277"):
                s3.controller(row(source, 1000, "hitdef"))
            with self.assertRaisesRegex(ValueError, "unsupported flip"):
                s3.animation(source.action(1005))

        def rejects(self, alternatives):
            for name, change_source in alternatives.items():
                with self.subTest(name=name):
                    candidate = deepcopy(focused)
                    change_source(candidate)
                    with self.assertRaises(ValueError):
                        link.inspect(candidate, Entry(0, 1000, 653), hidden=True)

        def test_birth_and_transient_identity(self):
            self.rejects({
                "drop own palette": lambda z: change(z, 1000, "helper", "ownpal", "0"),
                "explicit zero id": lambda z: row(z, 1000, "helper")["entries"].append(("id", "0")),
                "move creator": lambda z: row(z, 1000, "helper").update(line=3526),
                "wrong bank": lambda z: row(z, 9000, "hitoverride").update(file="ST"),
                "destroy before override": lambda z: row(z, 5000, "destroyself").update(line=1258),
                "unproved return animation": lambda z: z.action(9002)["frames"].pop(),
            })

        def test_no_extra_code_or_broader_projectile(self):
            self.rejects({
                "extra controller": lambda z: z.state(1000)["controllers"].append(
                    deepcopy(row(z, 9001, "projectile"))),
                "duplicate damage": lambda z: row(z, 1000, "hitdef")["entries"].append(("damage", "1")),
                "add shot effect": lambda z: row(z, 9001, "projectile")["entries"].append(("p2stateno", "800")),
                "multiple hits": lambda z: change(z, 9001, "projectile", "projremove", "0"),
                "broaden hit mask": lambda z: change(z, 9000, "hitby", "value", "SCA,AP,AA"),
                "wrong emitter": lambda z: change(z, 9001, "projectile", "postype", "P2"),
                "invisible extra guard": lambda z: row(z, 9001, "projectile")["entries"].append(
                    ("triggerall", "0")),
            })

        def test_global_damage_writers_and_last_hit_gate(self):
            def writer(z, line):
                return next(r for r in z.state(-2)["controllers"] if r["line"] == line)

            self.rejects({
                "wrong final gate": lambda z: writer(z, 247)["entries"].append(("triggerall", "0")),
                "drop reset": lambda z: z.state(-2)["controllers"].remove(writer(z, 274)),
                "power variant": lambda z: writer(z, 80)["entries"].append(("fvar(1)", "1.25")),
                "another writer": lambda z: z.state(-2)["controllers"].append(deepcopy(writer(z, 158))),
            })

        def test_route_activation_and_target_provenance(self):
            def swap(z):
                cs = z.state(-1)["controllers"]
                cs[6], cs[7] = cs[7], cs[6]

            self.rejects({
                "higher priority displaced": swap,
                "wrong command slot": lambda z: next(c for c in z.ir["commands"]
                                                    if c["line"] == 259).update(file="ST"),
                "drop var9": lambda z: row(z, 1000, "hitdef").update(
                    condition=row(z, 1000, "hitdef")["condition"]["args"][1]),
                "change counter window": lambda z: change(z, 1000, "varadd", "ignorehitpause", "0", 3),
                "swap guard targets": lambda z: change(z, 1000, "targetstate", "value", "1007", 1),
                "other hit id": lambda z: change(z, 1000, "hitdef", "id", "600", 5),
                "steal receiver": lambda z: row(z, 1000, "targetstate")["receiverStateTransfer"].update(
                    library="receiver"),
                "mixed state ownership": lambda z: row(z, 1005, "changeanim2").update(type="changeanim"),
                "wrong destination": lambda z: change(z, 1005, "selfstate", "value", "800"),
                "wrong animation flip": lambda z: z.action(1005)["frames"][0].update(flip="X"),
                "missing attack clock": lambda z: z.action(1000)["frames"][7].update(time=1),
            })

    return unittest.defaultTestLoader.loadTestsFromTestCase(SourceChecks)


def load_tests(loader, tests, pattern):
    if archive := os.getenv("R19_ROOT_THROW_ARCHIVE"):
        tests.addTests(source_cases(audit.archive(archive)))
    elif directory := os.getenv("ZERO_S4_MEMBERS"):
        tests.addTests(source_cases(audit.members(Path(directory))))
    return tests
