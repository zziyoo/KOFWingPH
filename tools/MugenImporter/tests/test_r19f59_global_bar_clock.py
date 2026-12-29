import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate


class SourceGlobalBarClockTests(unittest.TestCase):
    def test_controller_belongs_to_the_helper_but_reads_the_real_root_bank(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-preintro-config-global-bars-owned")
            report=json.loads((out/"import-report.json").read_text())
            self.assertEqual([],report["gaps"])
            side=json.loads((out/"source-object-plan.json").read_text())
            actor,=(d for d in side["definitions"] if d["sourceId"]==94)
            row,=(c for c in actor["program"]["controllers"] if "nobardisplay" in c["values"])
            self.assertTrue(row["ignoreHitPause"])
            self.assertEqual(("rootvar","var",["25","0","1"]),
                (row["condition"]["args"][0]["kind"],row["condition"]["args"][0]["value"],
                 [v["value"] for v in row["condition"]["args"][0]["args"]]))
            self.assertTrue(any(e["kind"]=="asserts-global-hud" for e in report["objectGraph"]["edges"]))

    def test_unsupported_guard_provider_or_controller_flags_do_not_emit_a_plan(self):
        for suffix in ("local","opponent","undeclared","threshold","enabled","combined","persistent","late-action-writer","born-only","round-carry","repeated"):
            with self.subTest(suffix=suffix),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-global-bars-"+suffix)
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertTrue(json.loads((out/"import-report.json").read_text())["gaps"])

    def test_retained_pair_is_source_generated_and_unproved_alternatives_remain_unlinked(self):
        for kind in ("pair","extra","no-clear","wrong-clock","reversed"):
            with self.subTest(kind=kind),tempfile.TemporaryDirectory() as d:
                out=generate(Path(d)/"real","input-preintro-config-global-bars-retained-"+kind)
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual(kind=="pair",not report["gaps"],report["gaps"][:2])
                self.assertEqual(kind=="pair",(out/"source-object-plan.json").is_file())
                if kind=="pair":
                    plan=json.loads((out/"source-object-plan.json").read_text())
                    self.assertEqual(15,plan["rootNativeIntegers"]["persistFrom"])
                    writers=[w for w in plan["globalControllers"] if w["slot"]=="var(25)"]
                    self.assertEqual([("0",False),("1",True)],[(w["value"]["value"],w["ignoreHitPause"]) for w in writers])
