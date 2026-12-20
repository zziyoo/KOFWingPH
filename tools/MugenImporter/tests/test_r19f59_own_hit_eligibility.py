import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate


class OwnHitEligibilityTests(unittest.TestCase):
    def test_default_one_and_explicit_one_are_the_same_actual_configuration_slot(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            wire=[]
            for variant in ("default","explicit"):
                out=generate(root/variant,"input-preintro-config-not-hit-by-"+variant)
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([],report["gaps"])
                plan=json.loads((out/"source-object-plan.json").read_text())
                obj,=(d for d in plan["definitions"] if d["sourceId"]==94)
                self.assertFalse("combat" in obj)
                self.assertEqual(9905,obj["program"]["animation"])
                ops=obj["program"]["controllers"]
                self.assertEqual("assertspecial",ops[-2]["kind"])
                hit=ops[-1]
                self.assertEqual("nothitby",hit["kind"])
                self.assertEqual("1",hit["condition"]["value"])
                self.assertEqual({"slot":"0","duration":"1","stateMask":"7","classMask":"511"},
                                 {name:v["value"] for name,v in hit["values"].items()})
                self.assertTrue(any(edge["kind"]=="contains" and edge["target"].startswith("own-hit-slot:")
                                    for edge in report["objectGraph"]["edges"]))
                wire.append(hit)
            self.assertEqual(wire[0],wire[1])

    def test_one_literal_subtype_of_each_family_keeps_its_own_bit(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-preintro-config-not-hit-by-mixed")
            report=json.loads((out/"import-report.json").read_text())
            self.assertEqual([],report["gaps"])
            program=next(d["program"] for d in json.loads((out/"source-object-plan.json").read_text())["definitions"]
                         if d["sourceId"]==94)
            hit,=(op for op in program["controllers"] if op["kind"]=="nothitby")
            self.assertEqual("1",hit["values"]["stateMask"]["value"])
            self.assertEqual("266",hit["values"]["classMask"]["value"])

    def test_direct_live_logic_helper_can_use_its_exact_local_time(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-preintro-config-direct-projection-timed-hit")
            report=json.loads((out/"import-report.json").read_text())
            self.assertEqual([],report["gaps"])
            plan=json.loads((out/"source-object-plan.json").read_text())
            obj,=(d for d in plan["definitions"] if d["sourceId"]==96)
            self.assertNotIn("combat",obj)
            hit,=(op for op in obj["program"]["controllers"] if op["kind"]=="nothitby")
            self.assertEqual(("binary","=","time","1"),(hit["condition"]["kind"],hit["condition"]["value"],
                *[arg["value"] for arg in hit["condition"]["args"]]))

    def test_bad_mask_unproved_time_slot_competition_and_freeze_are_structured_gaps(self):
        for variant,why in (("badattr","attribute"),("duration","one tick"),("slot","value2"),
                            ("overwrite","one"),("ignored","ignorehitpause"),("late","unconditional")):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-not-hit-by-"+variant)
                report=json.loads((out/"import-report.json").read_text())
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertTrue(any(g["stage"]=="opening-palette-bootstrap" and why in g["reason"].lower()
                                    for g in report["gaps"]),report["gaps"])
