import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19F"))
from root_neutral_acceptance import generate


def read(folder, member):
    return json.loads((folder / member).read_text())


class AuthoredStandingPhysicsTests(unittest.TestCase):
    def test_authored_s_kept_with_exact_finite_cns_friction_and_no_new_move(self):
        for variant, origin, expected in (("", "authored", (17,20)),
                ("s-default", "source-default", (17,20)), ("s-zero", "authored", (0,1))):
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as d:
                out=generate(Path(d)/"s", variant, def_info="localcoord=320", standing=True)
                report=read(out,"import-report.json")
                self.assertEqual([17],report["rootNeutralCoverage"]["finalLinked"],report["gaps"])
                cfg=read(out,"fighter.json")
                self.assertEqual("S",cfg["sourceNeutral"]["program"]["initialPhysics"])
                proof=cfg["sourceNeutral"]["immobileStandFriction"]
                self.assertEqual(expected, (proof["numerator"],proof["denominator"]))
                self.assertEqual(origin, report["rootNeutralCoverage"]["standingPhysics"]["frictionOrigin"])
                self.assertEqual({410,411}, set(report["installedInFighter"]))

    def test_no_unsupported_standing_source_opens_a_playable_configuration(self):
        for variant, expected in (("s-bad","friction"), ("s-negative","friction"),
                ("s-duplicate","friction"), ("s-localized","friction"), ("s-ambiguous","friction"),
                ("s-no-cns","CNS"), ("no-velocity","velset"), ("residual","velocity"),
                ("s-z","velset"), ("s-mode","changeanim"), ("s-afterimage","afterimage")):
            with self.subTest(variant=variant), tempfile.TemporaryDirectory() as d:
                out=generate(Path(d)/"s",variant,standing=True)
                report=read(out,"import-report.json")
                self.assertIn(expected.lower(),str(report["gaps"]).lower())
                self.assertTrue(report["gaps"])
                self.assertEqual([],report["rootNeutralCoverage"]["finalLinked"])
                self.assertEqual([],read(out,"fighter.json")["moves"])
                self.assertFalse((out/"visual/manifest.json").exists())
                self.assertFalse((out/"source-object-plan.json").exists())
