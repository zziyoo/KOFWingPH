import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19F"))
from root_neutral_acceptance import generate


def read(folder, member):
    return json.loads((folder / member).read_text())


class AuthoredRootNeutralBirthTests(unittest.TestCase):
    def test_whole_visual_role_resolves_authored_air_without_inventing_a_state_map(self):
        for variant, action, clip, origin in (
            ("birth-idle", 9000, "idle", "implicit-idle-role"),
            ("birth-integer", 9000, "idle", "implicit-idle-role"),
            ("birth-alias", 9003, "walk", "explicit-standing-role"),
            ("birth-explicit-header", 9900, None, "authored-state-header"),
        ):
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as temp:
                out=generate(Path(temp)/"source",variant)
                report=read(out,"import-report.json")
                self.assertEqual([], report["gaps"])
                self.assertEqual([17], report["rootNeutralCoverage"]["finalLinked"])
                neutral=read(out,"fighter.json")["sourceNeutral"]
                self.assertEqual(action,neutral["initialAnimation"])
                self.assertEqual(variant!="birth-explicit-header",neutral["inheritAnimation"])
                self.assertIn(action,[a["animation"] for a in neutral["animations"]])
                self.assertEqual({"action":action,"clip":clip,"origin":origin},
                    report["rootNeutralCoverage"]["standingBirth"])
                binding=read(out,"binding.json")
                if variant in ("birth-idle","birth-integer"):
                    self.assertNotIn("states",binding)
                self.assertEqual(action,binding["clips"][f"sourceNeutral_{action}"]["action"])
                self.assertIn(action,[a["action"] for a in read(out,"visual/manifest.json")["actions"]])

    def test_missing_malformed_retimed_or_unowned_birth_air_is_not_replaceable_by_visual_fallback(self):
        for variant, reason in (
            ("birth-missing","idle"),("birth-bad-override","Standing"),("birth-bad-states","states"),
            ("birth-range","whole AIR"),("birth-offset","whole AIR"),("birth-clock","clock"),
            ("birth-not-int","action"),("birth-unresolved","missing or ambiguous"),
        ):
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as temp:
                out=generate(Path(temp)/"source",variant)
                report=read(out,"import-report.json")
                self.assertEqual([],report["rootNeutralCoverage"]["finalLinked"])
                self.assertEqual([],read(out,"fighter.json")["moves"])
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertFalse((out/"visual/manifest.json").exists())
                self.assertIn(reason,str(report["gaps"]))
