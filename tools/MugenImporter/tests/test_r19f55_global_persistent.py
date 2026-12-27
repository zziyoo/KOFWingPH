import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from global_persistent_acceptance import generate


class NativeGlobalPersistenceTests(unittest.TestCase):
    def test_cns_negative_state_zero_has_real_continuous_runtime_plan(self):
        with tempfile.TemporaryDirectory() as folder:
            roots=[generate(Path(folder)/case,case) for case in ("default","zero")]
            read=lambda path,name: json.loads((path/name).read_text())
            normal,proved=(read(path,"source-object-plan.json") for path in roots)
            self.assertEqual(normal,proved) # No runtime counter or one-shot was invented.
            report=read(roots[1],"import-report.json")
            self.assertEqual([],report["gaps"])
            self.assertEqual([181,188],report["coverage"]["linked"])
            source_site=next(n for n in report["objectGraph"]["nodes"]
                             if n["kind"]=="creation-site" and n["sourceId"]==61)
            self.assertEqual({"parser":"CNS","ownerState":-2,"authored":0,"effective":1},
                             source_site["controllerPersistence"])
            # Positive-state Helper has authored once-per-entry semantics, independently reported.
            other=next(r for r in proved["spawnRules"] if r["targetDefinitionId"]=="object-62-802")
            self.assertNotEqual("GlobalTick",other["phase"])

    def test_independent_def_state_roles_admit_the_same_native_global_creator(self):
        with tempfile.TemporaryDirectory() as folder:
            for case in ("st0","stcommon"):
                with self.subTest(case=case):
                    out=generate(Path(folder)/case,case)
                    report=json.loads((out/"import-report.json").read_text())
                    self.assertEqual([],report["gaps"])
                    self.assertTrue((out/"source-object-plan.json").exists())
                    site=next(n for n in report["objectGraph"]["nodes"] if n.get("controllerPersistence"))
                    self.assertEqual(1,site["controllerPersistence"]["effective"])

    def test_duplicate_unknown_frequency_or_zss_never_get_cns_certificate(self):
        for case in ("duplicate","zss","unsupported","cns-only","cns-body-only","alias"):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as folder:
                root=generate(Path(folder)/case,case)
                report=json.loads((root/"import-report.json").read_text())
                self.assertTrue(report["gaps"])
                self.assertFalse((root/"source-object-plan.json").exists())
                self.assertFalse(any("controllerPersistence" in n for n in report["objectGraph"]["nodes"]))
