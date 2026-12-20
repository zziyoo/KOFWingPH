import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate


class NativeInputOpeningTests(unittest.TestCase):
    def test_global_cns_zero_and_finite_keyctrl_window_use_owned_program(self):
        for case,clock in (("input-warm",(2,2147483647)),("input-cool",(2,2147483647)),
                           ("input-zero-clock",(0,0))):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case",case)
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([],report["gaps"])
                plan=json.loads((out/"source-object-plan.json").read_text())
                fighter=json.loads((out/"fighter.json").read_text())
                self.assertIs(True,plan["rootPaletteBootstrap"]["controlLockedOnEntry"])
                self.assertEqual(plan["rootPaletteBootstrap"],fighter["sourceNeutral"]["openingPaletteProvider"])
                obj,= (d for d in plan["definitions"] if d["sourceId"]==77)
                self.assertEqual([("A","var(31)")],[(r["button"],r["slot"]) for r in obj["input"]["channels"]])
                rule,=(r for r in plan["spawnRules"] if r["targetDefinitionId"]==obj["id"])
                self.assertEqual(dict(zip(("pauseMoveTime","superMoveTime"),clock)),rule["pauseClock"])
                self.assertEqual(["varset"]+["parentvarset"]*4+["terminal"],[c["kind"] for c in obj["program"]["controllers"]])
                self.assertIn("pressA",str(obj["program"]["controllers"][0]))
                self.assertIn("palno",str(obj["program"]["controllers"][1]))
                self.assertEqual({"var(31)":0},obj["program"]["initialVariables"])
                self.assertFalse(any(c["slot"]=="var(31)" for c in plan["globalControllers"]))

    def test_unproved_opening_clock_cmd_or_disjoint_total_guards_refuse(self):
        for case,wanted in (("input-bad-budget","finite"),("input-too-long","opening window"),
                            ("input-gap","total"),("input-overlap","disjoint"),
                            ("input-remap","identity remap"),("input-buffered","one-tick"),
                            ("input-preempt","shared -1"),("input-constants-body","executable cns"),
                            ("input-constants-action","executable cns")):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case",case)
                report=json.loads((out/"import-report.json").read_text())
                self.assertIn(wanted,str(report["gaps"]).lower())
                self.assertFalse((out/"source-object-plan.json").exists())

    def test_timed_helper_requires_real_ctrl_zero_after_native_birth(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-omitted-control")
            report=json.loads((out/"import-report.json").read_text())
            self.assertIn("explicit ctrl=0",str(report["gaps"]).lower())
            self.assertFalse((out/"source-object-plan.json").exists())

    def test_native_birth_minus_one_before_header_requires_a_pure_command_guard(self):
        for case in ("input-birth-no-command","input-birth-command-or","input-birth-rng"):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case",case)
                report=json.loads((out/"import-report.json").read_text())
                self.assertIn("birth -1",str(report["gaps"]).lower())
                self.assertFalse((out/"source-object-plan.json").exists())

    def test_authored_offstage_logic_preserves_both_positions_in_typed_rule(self):
        for variant,x in (("input-offstage-logic",1000),("input-offstage-y",0)):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case",variant)
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([],report["gaps"])
                plan=json.loads((out/"source-object-plan.json").read_text())
                opening,=(o for o in plan["definitions"] if o["sourceId"]==77)
                rule,=(r for r in plan["spawnRules"] if r["targetDefinitionId"]==opening["id"])
                self.assertEqual({"basis":"Parent","x":x,"y":9999},rule["space"])
                self.assertNotIn("combat",opening)

    def test_offstage_opening_rejects_unproved_origin_or_out_of_range_position(self):
        for variant,why in (("input-offstage-overrange","offset"),("input-offstage-wrong-side","placement")):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case",variant)
                report=json.loads((out/"import-report.json").read_text())
                self.assertIn(why,str(report["gaps"]).lower())
                self.assertFalse((out/"source-object-plan.json").exists())

    def test_true_preintro_with_same_side_age_lowers_authored_scope(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-preintro")
            report=json.loads((out/"import-report.json").read_text())
            self.assertEqual([],report["gaps"])
            plan=json.loads((out/"source-object-plan.json").read_text())
            role=json.loads((out/"fighter.json").read_text())
            self.assertIs(True,plan["rootPaletteBootstrap"]["firstTeamSidePreIntro"])
            self.assertEqual(plan["rootPaletteBootstrap"],role["sourceNeutral"]["openingPaletteProvider"])
            obj,=(o for o in plan["definitions"] if o["sourceId"]==77)
            rule,=(r for r in plan["spawnRules"] if r["targetDefinitionId"]==obj["id"])
            self.assertIn("roundsexisted",str(rule["condition"]))
            self.assertNotIn("rootvar",str(rule["condition"]))

    def test_preintro_retention_and_exact_age_do_not_default(self):
        for variant,why in (("input-preintro-age-one","roundsexisted"),("input-preintro-unretained","retained"),
                            ("input-preintro-foreign-global","unsupported global runtime expression symbol/roundsexisted")):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case",variant)
                report=json.loads((out/"import-report.json").read_text())
                self.assertIn(why,str(report["gaps"]).lower())
                self.assertFalse((out/"source-object-plan.json").exists())
