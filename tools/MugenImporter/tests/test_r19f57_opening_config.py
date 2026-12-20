import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate

class SourceOpeningConfigTests(unittest.TestCase):
    def test_config_and_reader_compile_from_executable_source(self):
        for case in ("input-preintro-config","input-preintro-config-cool"):
            with self.subTest(case=case), tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case",case)
                self.assertTrue((out/"import-report.json").is_file(),"unified import did not produce an opening configuration report")
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([], report["gaps"])
                plan=json.loads((out/"source-object-plan.json").read_text())
                self.assertEqual(94,plan["rootPaletteBootstrap"]["openingConfigSourceId"])
                self.assertTrue({705,706}<=set(report["coverage"]["objectDependencyClosed"]))
                consumer,= (d for d in plan["definitions"] if d["sourceId"]==77)
                capture,= (c["values"]["var(6)"] for c in consumer["program"]["controllers"] if "var(6)" in c["values"])
                self.assertEqual("currenthelpervar",capture["kind"])
                self.assertEqual(["94","4"],[node["value"] for node in capture["args"][:2]])

    def test_unproved_config_never_publishes_a_character(self):
        for suffix,word in (("reverse","before"),("missing","configuration creator"),
                            ("index","index"),("unsupported","varrandom"),("visible","presentation"),
                            ("capture-native-list","capture expression")):
            with self.subTest(variant=suffix), tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-"+suffix)
                self.assertTrue((out/"import-report.json").is_file(),"unified import did not produce an opening configuration report")
                report=json.loads((out/"import-report.json").read_text())
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertIn(word,str(report["gaps"]).lower())
