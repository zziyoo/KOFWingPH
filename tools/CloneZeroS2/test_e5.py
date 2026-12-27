"""Private contract checks. No historical code runs and no case is replayed."""
from copy import deepcopy
import json
import os
import unittest
from unittest.mock import patch

if __package__:
    from . import e5
else:
    import e5


ARCHIVE = os.environ.get("R19_ROOT_THROW_ARCHIVE")


@unittest.skipUnless(ARCHIVE, "requires authorized archive and local E5 objects")
class E5Tests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.z = e5.load_source(ARCHIVE)
        cls.data, cls.hashes = e5.history()

    def test_current_input_rebuilds_the_historical_envelope_offline(self):
        receipt = e5.audit(ARCHIVE)
        self.assertEqual(receipt, json.loads(e5.RECEIPT.read_text(encoding="utf8")))
        self.assertEqual(receipt["e5BlobSha256"], self.hashes)
        self.assertIs(receipt["hidden"], True)
        self.assertIs(receipt["runtimeAdmitted"], False)

    def test_reject_substitute_source(self):
        with self.assertRaisesRegex(ValueError, "unexpected S0 archive"):
            e5.audit(e5.RECEIPT)

    def test_reject_lower_priority_and_wrong_cancel_window(self):
        state = self.z.state(-1)
        order = list(state["controllers"])
        order[6], order[7] = order[7], order[6]
        with patch.dict(state, controllers=order), self.assertRaisesRegex(ValueError, "priority"):
            e5.check_route(self.z, self.data["route"])
        route = deepcopy(self.data["route"])
        route["cancelWindows"]["205"][2] += 1
        with self.assertRaisesRegex(ValueError, "cancel windows"):
            e5.check_route(self.z, route)

    def test_reject_dropped_conjunct_and_shifted_last_hit(self):
        last = e5.controllers(self.z, 1000, "hitdef")[-1]
        with patch.dict(last, condition=last["condition"]["args"][1]), self.assertRaisesRegex(
                ValueError, "activation"):
            e5.check_strikes(self.z, self.data)
        settlement = deepcopy(self.data["settlement"])
        settlement["segments"][-1]["offset"] = 0
        with self.assertRaisesRegex(ValueError, "activation"):
            e5.check_strikes(self.z, dict(self.data, settlement=settlement))

    def test_reject_guard_posture_swap(self):
        link = deepcopy(self.data["settlement"]["redirect"])
        link["guard"] = {"S": 1007, "C": 1006}
        with self.assertRaisesRegex(ValueError, "borrowed state"):
            e5.check_redirects(self.z, link)

    def test_reject_wider_sensor_or_added_helper_id(self):
        original = self.data["reflection"]
        override, = e5.controllers(self.z, 9000, "hitoverride")
        entries = [(k, "SCA,AP,AA" if k == "attr" else v) for k, v in override["entries"]]
        with patch.dict(override, entries=entries), self.assertRaisesRegex(ValueError, "override"):
            e5.check_helper(self.z, original)
        birth, = e5.controllers(self.z, 1000, "helper")
        with patch.dict(birth, entries=birth["entries"] + [("id", "9000")]), self.assertRaisesRegex(
                ValueError, "identity"):
            e5.check_helper(self.z, original)
        reflection = deepcopy(original)
        helper = reflection["moves"][0]["projectiles"][0]["reflectionHelper"]
        helper["sensorTimeline"][0]["frames"] += 1
        with self.assertRaisesRegex(ValueError, "geometry"):
            e5.check_helper(self.z, reflection)

    def test_reject_wrong_loader_component_even_if_unused(self):
        strike = e5.check_strikes(self.z, self.data)
        route = deepcopy(self.data["route"])
        route["command"]["priority"] += 1
        with self.assertRaisesRegex(ValueError, "loader pins"):
            e5.check_envelope(dict(self.data, route=route), strike)
        strike[0] -= 1
        with self.assertRaisesRegex(ValueError, "loader pins"):
            e5.check_envelope(self.data, strike)

    def test_reject_late_input_or_modified_samples(self):
        controls = deepcopy(self.data["controls"])
        late = next(c for c in controls if c["scenario"]["name"] == "cz_route_late9")
        late["changes"][-1][1] = 1000
        with self.assertRaisesRegex(ValueError, "boundary"):
            e5.check_controls(dict(self.data, controls=controls))
        with self.assertRaisesRegex(ValueError, "sample binding"):
            e5.check_contacts(dict(self.data, samples=self.data["samples"][:-1]))

    def test_reject_wrong_owner_premature_return_or_double_debit(self):
        joint = self.data["joint"]
        for field, frame, reason in (("stateOwner", 38, "ownership"), ("bLife", 27, "settlement"),
                                     ("hTime", 38, "helper clock")):
            altered = deepcopy(joint)
            altered["cases"][1]["frames"][frame][joint["fields"].index(field)] += 1
            with self.assertRaisesRegex(ValueError, reason):
                e5.check_joint(dict(self.data, joint=altered))
        altered = deepcopy(joint)
        altered["cases"][0]["projectiles"][38] = altered["cases"][0]["projectiles"][39]
        with self.assertRaisesRegex(ValueError, "projectile owner or timing"):
            e5.check_joint(dict(self.data, joint=altered))

    def test_reject_pause_advance_and_second_return_damage(self):
        for name, frame, life in (("pause_p2", 48, 889), ("repeat_p1", 52, 778)):
            returns = deepcopy(self.data["returns"])
            returns["cases"][name]["frames"][frame][5][6] = life
            with self.assertRaisesRegex(ValueError, "9001 debit"):
                e5.check_returns(dict(self.data, returns=returns))


if __name__ == "__main__":
    unittest.main()
