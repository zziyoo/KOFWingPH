"""D11 inert source checks. Native ownership and the hit decision are tested separately."""
from copy import deepcopy
import json
import os
from pathlib import Path
import sys
import unittest

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE / "literal_dispatch"))
import command_shot_source as shot
from mugen_importer.expressions import parse_expression


def fixture():
    collisions = ["Clsn1Default: 1", "Clsn1[0] = -8, -4, 1, 2",
                  "Clsn2Default: 1", "Clsn2[0] = -9, -5, 3, 4"]
    return dict(otherSections=[dict(title="size", entries=[("xscale", "1"), ("yscale", "1")])],
                actions=[dict(action=8110, loop_start=0, frames=[dict(time=1, flip="") for _ in range(4)],
                              collisions=[dict(before_frame=0, source=s) for s in collisions])])


class GeometryChecks(unittest.TestCase):
    def test_reject_flips_duplicate_action_varying_geometry_and_time(self):
        self.assertEqual(shot.first_hit_box(fixture()), [-8, -4, 1, 2])
        for change in ("flip", "duplicate", "box", "time"):
            ir = fixture()
            action = ir["actions"][0]
            if change == "flip":
                action["frames"][1]["flip"] = "H"
            elif change == "duplicate":
                ir["actions"].append(deepcopy(action))
            elif change == "box":
                action["collisions"].extend([dict(before_frame=2, source="Clsn1: 1"),
                                              dict(before_frame=2, source="Clsn1[0] = -5,-6,7,8")])
            else:
                action["frames"][-1]["time"] = 2
            with self.subTest(change=change), self.assertRaises(ValueError):
                shot.first_hit_box(ir)

    def test_reject_scale_and_duplicate_fields(self):
        for entries in [[("xscale", "2"), ("yscale", "1")], [("xscale", "1")]*2]:
            ir = fixture()
            ir["otherSections"][0]["entries"] = entries
            with self.assertRaises(ValueError):
                shot.first_hit_box(ir)
        with self.assertRaises(ValueError):
            shot.fields(dict(entries=[("value", "1"), ("value", "2")]))


@unittest.skipUnless(os.getenv("NEWKOF_D11_ARCHIVES"), "private D11 archives not configured")
class ArchiveChecks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.inputs = shot.load(sorted(Path(os.environ["NEWKOF_D11_ARCHIVES"]).glob("*.zip")))
        cls.ir = cls.inputs[0]

    def test_reviewed_projection_is_unlinked_and_tracks_real_opponent(self):
        actual = shot.generate(*self.inputs)
        expected = json.loads((HERE.parents[1] / "docs/r19-root-command-projectile/shot.json").read_bytes())
        self.assertEqual(actual, expected)
        self.assertEqual(actual["triggerTime"], 13)
        self.assertEqual(actual["counterSha256"], self.inputs[3]["standard"]["Krizalid"]["archiveSha256"])
        self.assertNotEqual(actual["counterSha256"], self.inputs[3]["standard"][shot.birth.PEER]["archiveSha256"])
        self.assertFalse(actual["dependencyClosed"] or actual["finalLinked"])

    def test_order_gate_and_hitpause_policy_checked_independently(self):
        for change in ("order", "gate", "pause"):
            body = deepcopy(shot.rows(self.ir, 1100))
            if change == "order":
                body[2], body[3] = body[3], body[2]
            elif change == "gate":
                body[3]["condition"]["args"][1]["value"] = "0"
            else:
                body[1]["semantics"]["ignorehitpause"] = "1"
            with self.subTest(change=change), self.assertRaises(ValueError):
                shot.launch_clock(body, shot.action(self.ir, 1100))

    def test_unverified_origin_sound_or_dynamic_substitution_rejected(self):
        for index, key, value in [(1, "value", "S1,2"), (2, "postype", "p2"), (2, "projid", "1110"),
                                  (2, "damage", "110,11"), (2, "getpower", "100,100"),
                                  (3, "postype", "p2"), (3, "ownpal", "0")]:
            body = deepcopy(shot.rows(self.ir, 1100))
            field, = [e for e in body[index]["expressions"] if e["field"] == key]
            field["ast"] = parse_expression(value).document()
            with self.subTest(index=index, key=key), self.assertRaises(ValueError):
                if index == 2:
                    shot.projectile(body[2])
                else:
                    shot.requests(body[1], body[3])

    def test_random_width_and_hitpause_are_not_assumed(self):
        for key in ("range", "pause"):
            seq = deepcopy(shot.rows(self.ir, -2))
            if key == "pause":
                seq[32]["semantics"]["ignorehitpause"] = "0"
            else:
                field, = [e for e in seq[32]["expressions"] if e["field"] == "range"]
                field["ast"] = parse_expression("100,100").document()
            ir = dict(states=[dict(number=-2, controllers=seq)])
            with self.subTest(key=key), self.assertRaises(ValueError):
                shot.check_damage_dependencies(ir)

    def test_counter_has_no_inferred_state_or_default_geometry(self):
        counter = self.inputs[4]
        neutral = deepcopy(shot.action(counter, 0))
        ir = dict(otherSections=counter["otherSections"], actions=[neutral])
        neutral["collisions"].clear()
        with self.assertRaises(ValueError):
            shot.neutral_boxes(ir)
        with self.assertRaises(ValueError):
            shot.neutral_boxes(dict(ir, actions=[]))
