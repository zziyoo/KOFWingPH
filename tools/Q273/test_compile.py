import os
from pathlib import Path
import sys
import unittest
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"Q272"))
from corpus import load
from compile_body import compile_body

class ActualBodies(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        root=Path(os.environ["Q273_ARCHIVES"])
        engine=Path(os.environ["Q273_ENGINE"])
        cls.banks={p.name:load(p,engine) for p in root.glob("*.zip")}
    def test_zero_and_kriz_use_same_schema(self):
        a=self.banks["V1.3克隆Zero（2000版）.zip"]
        b=self.banks["Krizalid.zip"]
        zero=compile_body(a,b,231)
        kriz=compile_body(b,a,3506)
        self.assertEqual([x["state"] for x in zero["states"]],[231,232])
        self.assertEqual([x["state"] for x in kriz["states"]],[3506])
        self.assertEqual(zero["returns"],[5120,5150])
        self.assertEqual(kriz["returns"],[0])
        self.assertEqual(zero["issuer"],kriz["receiver"])
        self.assertEqual(zero["receiver"],kriz["issuer"])
    def test_wrong_state_rejected(self):
        a=self.banks["V1.3克隆Zero（2000版）.zip"]
        b=self.banks["Krizalid.zip"]
        with self.assertRaises(ValueError):compile_body(a,b,230)

    def test_terry_and_kriz_all_enter_and_return(self):
        a=self.banks["V1.3克隆Zero（2000版）.zip"]
        b=self.banks["Krizalid.zip"]
        t=self.banks["terry.zip"]
        terry=compile_body(t,b,5620)
        self.assertEqual([s["state"] for s in terry["states"]],[5620,5621,5622])
        self.assertIn(("receiver",5110),[(r["owner"],r["action"]) for r in terry["tracks"]])
        for n in (3506,3507):
            k=compile_body(b,a,n,[5000])
            self.assertEqual(k["returns"],[0])
            self.assertIn(("receiver",5000),[(r["owner"],r["action"]) for r in k["tracks"]])
    def test_mutated_source_and_unresolved_receiver_rejected(self):
        a=self.banks["V1.3克隆Zero（2000版）.zip"]
        b=self.banks["Krizalid.zip"]
        row=a.states[231][0]
        row["entries"].append(("ctrl","1"))
        try:
            with self.assertRaises(ValueError):compile_body(a,b,231)
        finally:row["entries"].pop()
