"""Public, hand-calculated probes. No package, viewer, native engine or history needed."""
from dataclasses import replace
import unittest

from tools.CloneZeroS4.rules import (Activation, Borrow, Entry, Incoming, Return, Sensor,
                                    entry_seat, ordered_sites, payload, register, redirect, reflect)


class AdmissionTests(unittest.TestCase):
    def test_only_a_hidden_failed_s3_ground_winner_can_be_inspected(self):
        for seat in (0, 1):
            entry = Entry(seat, 1000, 653)
            with self.assertRaises(ValueError):
                entry_seat(entry)
            self.assertEqual(seat, entry_seat(entry, hidden=True))
            for change in (dict(seat=2), dict(seat=True), dict(line=652), dict(allowed=True),
                           dict(phase=1), dict(ctrl=1), dict(phase=2.0), dict(prior=250), dict(prior=0),
                           dict(var5=8), dict(fvar1=1.25), dict(counter=True), dict(boost=True),
                           dict(command=False), dict(shortcut=True), dict(var9=1),
                           dict(human=False), dict(helper=True), dict(palette=2),
                           dict(airborne=True), dict(paused=True), dict(projectiles=1),
                           dict(opponent_cast=True), dict(owned=False), dict(ordinary_targets=True),
                           dict(ctrl=False), dict(latched=True)):
                with self.subTest(change=change), self.assertRaises(ValueError):
                    entry_seat(replace(entry, **change), hidden=True)
            with self.assertRaises(ValueError):
                entry_seat(entry, hidden=1)
            for state in (1100, 1200, 1400, 1500, 700, 800, 9000, 9001, 9002, 1005, 5000, 250):
                with self.assertRaises(ValueError):
                    entry_seat(replace(entry, state=state), hidden=True)

    def test_exact_order_not_a_set_of_supported_opcodes(self):
        sites = ((14, "foo"), (18, "bar"))
        rows = [dict(file="LOCAL", line=n, type=k) for n, k in sites]
        ordered_sites("LOCAL", rows, sites)
        for bad in (rows + rows[:1], rows[:-1], rows[::-1],
                    [rows[0] | {"file": "FOREIGN"}, rows[1]],
                    [rows[0], rows[1] | {"type": "foo"}]):
            with self.assertRaises(ValueError):
                ordered_sites("LOCAL", bad, sites)


class ProbeTests(unittest.TestCase):
    def test_one_tick_payment_and_only_the_matching_increment(self):
        # Small invented numbers make early rounding and premature settlement visible.
        a = Activation(701, 4, 20, 15)
        self.assertEqual((4, 5, 15), register(a, 701, contact=True))
        self.assertIsNone(register(a, None, contact=False))
        self.assertEqual((8, 9, None), register(Activation(702, 8, 30, None), 702, contact=True))
        for ident, contact in ((701, False), (None, True), (702, True)):
            with self.assertRaises(ValueError):
                register(a, ident, contact=contact)
        self.assertEqual([15, 6, 3, 3], [payload(5, 1, i, 9, 3) for i in range(4)])
        self.assertEqual(4, payload(5, 1, 1, 5, 3))

    def test_target_is_a_receiver_using_the_issuer_library_only_until_selfstate(self):
        cases = (Borrow("hit", 901, 301, 414), Borrow("stand", 902, 302, 0),
                 Borrow("crouch", 903, 303, 0))
        for seat in (0, 1):
            for outcome, number, dest in (("hit", 301, 414), ("stand", 302, 0), ("crouch", 303, 0)):
                self.assertEqual((1-seat, seat, number, 1-seat, dest),
                                 redirect(cases, seat, 49, 49, outcome))
            for ident, mode in ((48, "hit"), (49, "air"), (49, "mixed")):
                with self.assertRaises(ValueError):
                    redirect(cases, seat, 49, ident, mode)

    def test_landing_uses_velocity_after_acceleration_and_low_guard_rechecks_posture(self):
        from tools.CloneZeroS4.rules import landing_delay, transfer_path
        self.assertEqual(10, landing_delay(3, -4, 1))  # -3,-2,-1,0,1,2,3
        self.assertEqual(7, landing_delay(2, -2.2, 0.8))
        for speed, accel in ((1, 1), (-1, 0)):
            with self.assertRaises(ValueError):
                landing_delay(2, speed, accel)
        cases = (Borrow("hit", 30, 81, 91, "A", 10), Borrow("stand", 31, 82, 0, "S", 7),
                 Borrow("crouch", 32, 83, 0, "S", 7))
        for seat in (0, 1):
            self.assertEqual(((0, seat, 83), (1, seat, 82), (8, 1-seat, 0)),
                             transfer_path(cases, seat, 19, 19, "crouch"))
            self.assertEqual(((0, seat, 82), (7, 1-seat, 0)),
                             transfer_path(cases, seat, 19, 19, "stand"))
            self.assertEqual(((0, seat, 81), (10, 1-seat, 91)),
                             transfer_path(cases, seat, 19, 19, "hit"))
            with self.assertRaises(ValueError):
                transfer_path(cases[:-1] + (cases[-1]._replace(kind="C"),), seat, 19, 19, "crouch")

    def test_sensor_geometry_birth_and_expiry_are_separate_from_return(self):
        sensor = Sensor(6, ((2, 4, 3, 5), (2, 4, 10, 12)), 3)
        shot = Return(933, 934, 7, 9)
        for seat in (0, 1):
            facing = 1 - 2 * seat
            incoming = Incoming(1-seat, 75, 8100, -10*facing, 0, 3*facing, 4)
            out = reflect(sensor, shot, seat, 6, incoming, 76)
            self.assertEqual((seat, 75, 76, 933, 7*facing, 9), out[:6])
            self.assertEqual((6, 7, 10), out[6:])  # override, spawn, DestroySelf
            for tick, change in ((5, {}), (7, {}), (8, {}), (6, {"x": -3*facing})):
                self.assertIsNone(reflect(sensor, shot, seat, tick, replace(incoming, **change), 76))
            self.assertIsNotNone(reflect(sensor, shot, seat, 7, replace(incoming, y=11), 76))
            for change in (dict(owner=seat), dict(kind=8102), dict(vx=10*facing), dict(vy=1),
                           dict(reflected=True), dict(attr="AA"), dict(damage=44), dict(id=0),
                           dict(extra_power=1), dict(reflectable=False), dict(frozen=True),
                           dict(owner=False), dict(timeline=True)):
                with self.subTest(change=change), self.assertRaises(ValueError):
                    reflect(sensor, shot, seat, 6, replace(incoming, **change), 76)
            with self.assertRaises(ValueError):
                reflect(sensor, shot, seat, 6, incoming, 75)
            self.assertIsNotNone(reflect(sensor, shot, seat, 6, replace(incoming, x=-2*facing), 76))
            for condition in (dict(parent_hit=True), dict(parent_state=0),
                              dict(existing_9000=1), dict(consumed=74)):
                self.assertIsNone(reflect(sensor, shot, seat, 6, incoming, 76, **condition))
            for condition in (dict(consumed=0), dict(existing_9000=2), dict(parent_state=True)):
                with self.assertRaises(ValueError):
                    reflect(sensor, shot, seat, 6, incoming, 76, **condition)
