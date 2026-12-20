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
