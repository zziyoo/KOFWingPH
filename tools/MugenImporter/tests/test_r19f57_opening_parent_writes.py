import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate


class SourceOpeningParentWriteTests(unittest.TestCase):
    def test_owned_config_source_declares_real_parent_slot_writers(self):
        for suffix in ("","-cool"):
            with self.subTest(variant=suffix),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-parent"+suffix)
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([],report["gaps"])
                plan=json.loads((out/"source-object-plan.json").read_text())
                self.assertEqual([28,31,33],plan["rootNativeIntegers"]["slots"])
                provider,=(r for r in plan["definitions"] if r["sourceId"]==94)
                writes=[c for c in provider["program"]["controllers"] if c["kind"]=="parentvarset"]
                self.assertEqual([["var(28)"],["var(33)"]],[list(c["values"]) for c in writes])
                self.assertEqual({"root:var(28)","root:var(33)"},{e["target"] for e in report["objectGraph"]["edges"]
                    if e["kind"]=="writes-opening-native-parent"})

    def test_only_verified_native_parent_slots_publish(self):
        for suffix,why in (("-non-native","native"),("-mode-owner","mode"),("-conditional","unconditional"),("-competing","competing")):
            with self.subTest(variant=suffix),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-parent"+suffix)
                report=json.loads((out/"import-report.json").read_text())
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertIn(why,str(report["gaps"]).lower())
