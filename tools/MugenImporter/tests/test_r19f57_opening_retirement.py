import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate


class SourceOpeningRetirementTests(unittest.TestCase):
    def test_actual_local_cap_and_start_command_can_generate(self):
        for suffix in ("","-cool"):
            with self.subTest(variant=suffix),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-exit"+suffix)
                self.assertTrue((out/"import-report.json").is_file(),"unified importer did not admit an authored opening retirement profile")
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([],report["gaps"])
                plan=json.loads((out/"source-object-plan.json").read_text())
                reader,=(d for d in plan["definitions"] if d["sourceId"]==77)
                self.assertEqual("terminal",reader["program"]["controllers"][-1]["kind"])
                self.assertIn("pressStart",str(reader["program"]["controllers"]))
                self.assertIn("currenthelpervar",str(reader["program"]["controllers"]))

    def test_unproved_clock_source_order_or_phase_does_not_link(self):
        for suffix,why in (("-inline","trigger"),("-counter-order","order"),("-stage-two","phase"),
                            ("-start-wrong","plain s"),("-start-buffer","one-frame buffer")):
            with self.subTest(variant=suffix),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-exit"+suffix)
                self.assertTrue((out/"import-report.json").is_file())
                report=json.loads((out/"import-report.json").read_text())
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertIn(why,str(report["gaps"]).lower())

    def test_dynamic_redirect_selectors_report_a_specific_source_gap(self):
        for variant,diagnostic in (("helper","configuration Helper"),("slot","integer slot"),
                                   ("index","helper index zero")):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-exit-expr-"+variant)
                self.assertTrue((out/"import-report.json").is_file(),"unsupported parsed redirect must emit a report")
                report=json.loads((out/"import-report.json").read_text())
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertIn(diagnostic.lower(),str(report["gaps"]).lower())

    def test_valid_native_but_unparsed_retirement_predicate_reports_source_gap(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-preintro-config-exit-unparsed-shape")
            self.assertTrue((out/"import-report.json").is_file(),"unsupported native list must emit a report")
            report=json.loads((out/"import-report.json").read_text())
            self.assertFalse((out/"source-object-plan.json").exists())
            self.assertTrue(any(g.get("field")=="trigger2" and "retirement" in g["reason"] for g in report["gaps"]))
