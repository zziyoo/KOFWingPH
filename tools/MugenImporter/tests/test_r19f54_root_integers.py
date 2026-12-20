import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/"tools/R19F"))
from root_integer_acceptance import generate

def read(path, name):
    return json.loads((path/name).read_text())

class SourceRootIntegersTests(unittest.TestCase):
    def test_owned_cns_policy_zero_without_a_fake_mode_initializer(self):
        for name,boundary,origin in (("persistent",31,"authored"),("default",60,"source-default")):
            with self.subTest(name=name), tempfile.TemporaryDirectory() as scratch:
                out=generate(Path(scratch)/"owned",name)
                report=read(out,"import-report.json")
                self.assertEqual([],report["gaps"])
                self.assertEqual([17],report["rootNeutralCoverage"]["finalLinked"])
                plan=read(out,"source-object-plan.json")
                self.assertEqual({"slots":[30,31],"persistFrom":boundary},plan["rootNativeIntegers"])
                self.assertEqual(origin,report["rootNativeIntegerCoverage"]["origin"])
                writers=[w for w in plan["globalControllers"] if w["slot"]=="var(31)"]
                self.assertEqual(1,len(writers))
                self.assertNotEqual("number",writers[0]["condition"]["kind"])

    def test_no_default_for_an_unproved_owner_or_invalid_persistence_policy(self):
        for name,msg in (("undeclared","initializer"),("duplicate","IntPersistIndex"),("unused","unproved"),
                         ("legacy","initializer"),("no-neutral-consumer","real owned root-neutral mode read")):
            with self.subTest(name=name), tempfile.TemporaryDirectory() as scratch:
                out=generate(Path(scratch)/"owned",name)
                report=read(out,"import-report.json")
                self.assertEqual([],read(out,"fighter.json")["moves"])
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertIn(msg.lower(),str(report["gaps"]).lower())

    def test_action_writer_cannot_shadow_a_native_root_slot_with_padding(self):
        for case in ("alias-direct", "alias-field", "alias-control"):
            with self.subTest(case=case), tempfile.TemporaryDirectory() as scratch:
                out=generate(Path(scratch)/"owned",case)
                report=read(out,"import-report.json")
                if case=="alias-control":
                    self.assertEqual([],report["gaps"])
                    self.assertTrue((out/"source-object-plan.json").exists())
                else:
                    self.assertEqual([],read(out,"fighter.json")["moves"])
                    self.assertFalse((out/"source-object-plan.json").exists())
                    self.assertIn("aliases the persistent root bank",str(report["gaps"]))
