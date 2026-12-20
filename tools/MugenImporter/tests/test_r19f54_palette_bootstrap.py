import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/"tools/R19F"))
from root_palette_bootstrap_acceptance import generate


def read(out,name):
    return json.loads((out/name).read_text())


class SourcePaletteBootstrapTests(unittest.TestCase):
    def test_source_owned_opening_helper_and_actual_act_are_both_linked(self):
        for case,palette in (("one",1),("two",2)):
            with self.subTest(case=case), tempfile.TemporaryDirectory() as scratch:
                out=generate(Path(scratch)/"owned",case)
                report=read(out,"import-report.json")
                self.assertEqual([],report["gaps"])
                self.assertEqual([17],report["rootNeutralCoverage"]["finalLinked"])
                self.assertEqual(palette,report["resourceDelivery"]["paletteSelection"]["slot"])
                plan=read(out,"source-object-plan.json")
                meta=plan["rootPaletteBootstrap"]
                self.assertEqual((77,palette,31),(meta["sourceId"],meta["selectedAct"],meta["modeSlot"]))
                self.assertEqual(report["resourceDelivery"]["paletteSelection"]["actSha256"],meta["actSha256"])
                self.assertEqual(f"owned-f54-palette-bootstrap-{palette}",meta["visualId"])
                self.assertFalse(any(w["slot"]=="var(31)" for w in plan["globalControllers"]))
                helper=next(d for d in plan["definitions"] if d["sourceId"]==77)
                pcs=helper["program"]["controllers"]
                self.assertEqual(["varset","parentvarset","parentvarset","terminal"],[c["kind"] for c in pcs])
                self.assertIn("palno",str(pcs))
                self.assertIn("roundstate",str(next(r for r in plan["spawnRules"] if r["targetDefinitionId"]==helper["id"])))

    def test_missing_phase_selection_or_unproved_commands_do_not_emit_a_profile(self):
        for case,message in (("missing-selection","selected ACT"),("during-live","RoundState"),("overlap","exactly one"),
                             ("no-writer","exactly one"),("unresolved-command","command"),
                             ("other-opening-writer","live-only RoundState")):
            with self.subTest(case=case), tempfile.TemporaryDirectory() as scratch:
                out=generate(Path(scratch)/"owned",case)
                report=read(out,"import-report.json")
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertEqual([],read(out,"fighter.json")["moves"])
                self.assertIn(message.lower(),str(report["gaps"]).lower())
