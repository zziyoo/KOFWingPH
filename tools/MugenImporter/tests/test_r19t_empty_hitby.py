"""Empty legacy HitBy must lower only through the actual contact body."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from runtime_acceptance import generate

class EmptyHitByTests(unittest.TestCase):
    def make(self,path,variant):
        return generate(path,phase_exit=True,full_combat=True,object_hitdef=True,root_clock=True,
                        actor_filter=variant)
    def test_actual_empty_slot_preserves_body_controller_and_zero_masks(self):
        for variant in ("empty-hitby","empty-hitby-always"):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                out=self.make(Path(tmp)/"case",variant)
                plan=json.loads((out/"source-object-plan.json").read_text())
                actor,=(o for o in plan["definitions"] if o["sourceId"]==62)
                phase,=actor["combat"]["phases"]
                self.assertTrue(phase["hurtboxes"])
                self.assertTrue(phase["attacks"])
                self.assertNotIn("sourceNotHitBy",phase)
                op,=(c for c in actor["program"]["controllers"] if c["kind"]=="hitby")
                self.assertEqual({"slot":"0","duration":"1","stateMask":"0","classMask":"0"},
                                 {k:v["value"] for k,v in op["values"].items()})
                self.assertEqual("hitdef",actor["program"]["controllers"][phase["sourceHitDefController"]]["kind"])
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([],report["gaps"])
    def test_unproven_syntax_and_duration_cannot_create_a_plan(self):
        for variant in ("empty-hitby-duration","empty-hitby-missing","empty-hitby-nonempty",
                        "empty-hitby-other-slot","empty-hitby-ignore"):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                path=Path(tmp)/"case"
                with self.assertRaises(AssertionError):self.make(path,variant)
                self.assertFalse((path/"generated/source-object-plan.json").exists())
                report=json.loads((path/"generated/import-report.json").read_text())
                self.assertTrue(report["gaps"])
