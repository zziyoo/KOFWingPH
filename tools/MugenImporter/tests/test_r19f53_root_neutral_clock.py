import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools/R19F"))
from root_neutral_clock_acceptance import generate


def read(out, name):
    return json.loads((out / name).read_text())


class AuthoredRootNeutralClockTests(unittest.TestCase):
    def test_finite_air_and_seat_mode_are_linked_from_the_actual_controller_and_writer(self):
        for case in ("early","late","reset","other-branch","ordered-reader","zero-spelling"):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"owned",case)
                report=read(out,"import-report.json")
                self.assertEqual([],report["gaps"])
                self.assertEqual([17],report["rootNeutralCoverage"]["finalLinked"])
                neutral=read(out,"fighter.json")["sourceNeutral"]
                self.assertTrue(neutral["sourceAirClock"])
                a=next(x for x in neutral["animations"] if x["animation"]==9900)
                self.assertEqual((7,2,[0,2,4]),(a["total"],a["loopStart"],a["starts"]))
                self.assertIn("animtime",str(neutral["program"]["controllers"]))
                self.assertIn("rootvar",str(neutral["program"]["controllers"]))
                self.assertIn("ifelse",str(neutral["program"]["controllers"]))
                slot="var(3)" if case=="zero-spelling" else "var(31)"
                self.assertEqual([slot],report["rootNeutralCoverage"]["animationClock"]["rootModeSlots"])
                bank=read(out,"source-object-plan.json")["globalControllers"]
                self.assertEqual(2,sum(x["slot"]==slot for x in bank))

    def test_explicit_minus_one_uses_the_identical_inherited_air_clock(self):
        with tempfile.TemporaryDirectory() as tmp:
            base=generate(Path(tmp)/'omitted','reset')
            explicit=generate(Path(tmp)/'no-switch','reset',header_anim='-1')
            report=read(explicit,'import-report.json')
            self.assertEqual([],report['gaps'])
            self.assertEqual([17],report['rootNeutralCoverage']['finalLinked'])
            neutral=read(explicit,'fighter.json')['sourceNeutral']
            self.assertTrue(neutral['inheritAnimation'])
            self.assertTrue(neutral['sourceAirClock'])
            # Same native clock/controller program and authored AIR graph, not
            # merely the same initial animation number.
            self.assertEqual(read(base,'fighter.json'),read(explicit,'fighter.json'))
            self.assertEqual(read(base,'binding.json'),read(explicit,'binding.json'))
            self.assertEqual(read(base,'source-object-plan.json')['globalControllers'],
                             read(explicit,'source-object-plan.json')['globalControllers'])
            birth=report['rootNeutralCoverage']['standingBirth']
            base_birth=read(base,'import-report.json')['rootNeutralCoverage']['standingBirth']
            self.assertEqual({**base_birth,'headerAnimation':'explicit-minus-one'},birth)

    def test_other_negative_header_anim_is_not_inheritance(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/'empty','early',header_anim='-2')
            report=read(out,'import-report.json')
            self.assertEqual([],report['rootNeutralCoverage']['finalLinked'])
            self.assertEqual([],read(out,'fighter.json')['moves'])
            self.assertFalse((out/'source-object-plan.json').exists())
            self.assertIn('bounded nonnegative integer anim',str(report['gaps']))

    def test_unproved_mode_clock_or_effect_never_creates_a_playable_role(self):
        for case,reason in (("no-provider","initializer"),("unseeded","initializer"),("early-reader","precedes"),("held","finite"),
                            ("afterimage","afterimage"),("alive","changestate"),("turn","turn"),("missing-branch","9913")):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"owned",case)
                report=read(out,"import-report.json")
                self.assertEqual([],report["rootNeutralCoverage"]["finalLinked"])
                self.assertEqual([],read(out,"fighter.json")["moves"])
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertIn(reason,str(report["gaps"]).lower())
