"""The ordinary eligible authored controller must really appear in a contact body program."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from runtime_acceptance import generate


class OwnedMeleeFilterTests(unittest.TestCase):
    @staticmethod
    def generate(path,**opts):
        return generate(path,phase_exit=True,full_combat=True,object_hitdef=True,root_clock=True,**opts)

    def test_current_ordinary_refresh_keeps_the_actual_body_and_compiled_controller(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            for variant in ("refresh","posture","always"):
                with self.subTest(variant=variant):
                    out=self.generate(root/variant,actor_filter=variant)
                    wire=json.loads((out/"source-object-plan.json").read_text())
                    actor,=(o for o in wire["definitions"] if o["sourceId"]==62)
                    phase,=actor["combat"]["phases"]
                    self.assertTrue(phase["hurtboxes"])
                    self.assertTrue(phase["attacks"])
                    self.assertNotIn("sourceNotHitBy",phase) # old static window is not this controller
                    op,=(c for c in actor["program"]["controllers"] if c["kind"]=="nothitby")
                    self.assertEqual({"slot":"0","duration":"1","stateMask":"1" if variant=="posture" else "2",
                                      "classMask":"0" if variant=="posture" else "1"},
                                     {name:expr["value"] for name,expr in op["values"].items()})
                    self.assertEqual(("number","1") if variant=="always" else ("binary","<="),
                                     (op["condition"]["kind"],op["condition"]["value"]))
                    self.assertEqual("hitdef",actor["program"]["controllers"][phase["sourceHitDefController"]]["kind"])

    def test_ordinary_refresh_cannot_claim_multi_duration_other_contacts_or_pause_override(self):
        for variant,term in (("bad-duration","one tick"),("bad-class","ordinary melee"),("bad-stop","ignorehitpause"),
                             ("bad-root-read","pure local"),("bad-local-call","pure local"),
                             ("bad-target","without live Targets"),("bad-damage-policy","legacy damage adapters"),
                             ("bad-retained-policy","legacy damage adapters"),
                             ("bad-counter-policy","legacy damage adapters")):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                path=Path(tmp)/variant
                with self.assertRaises(AssertionError):
                    self.generate(path,actor_filter=variant)
                report=json.loads((path/"generated/import-report.json").read_text())
                self.assertFalse((path/"generated/source-object-plan.json").exists())
                self.assertTrue(any(term in gap["reason"] for gap in report["gaps"]),report["gaps"])
