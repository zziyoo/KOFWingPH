import unittest
from borrow import compile_receiver, compile_attack_hit, generate
from pathlib import Path
import hashlib
import json
import os

class ReceiverContract(unittest.TestCase):
    def site(self, kind, **params):
        return dict(type=kind,line=10,entries=[("type",kind),("trigger1","1"),*params.items()])

    def test_borrow_animation_preserves_owner(self):
        c=compile_receiver(self.site("changeanim2", value="231"))
        self.assertEqual(c["kind"],"changeanim2")
        with self.assertRaises(ValueError):
            compile_receiver(self.site("changeanim",value="231"))

    def test_selfstate_only_supported_targets(self):
        compile_receiver(self.site("selfstate",value="5120"))
        with self.assertRaises(ValueError):compile_receiver(self.site("selfstate",value="0"))

    def test_invalid_protection_or_transition(self):
        for kind,value in (("nothitby","SA"),("changestate","231"),("changeanim2","235")):
            with self.assertRaises(ValueError):
                compile_receiver(self.site(kind,value=value))

    def test_no_unlinked_controller(self):
        with self.assertRaises(ValueError):compile_receiver(self.site("targetstate",value="231"))

    def test_guard_type_is_not_ground_reaction(self):
        c=self.site("hitdef", **{"p2stateno":"231","p2facing":"1","fall":"1","guardflag":"L"})
        with self.assertRaises(ValueError):compile_attack_hit(c,set(),set())

@unittest.skipUnless(os.getenv("Q271_PRIVATE"),"original owner archives are private")
class ActualSourceContract(unittest.TestCase):
    def test_exact_source_and_receiver_identity(self):
        p=Path(os.environ["Q271_PRIVATE"])
        wire=generate(p/"archives",p/"engine",p/"products-v2")
        self.assertEqual(hashlib.sha256(wire).hexdigest(),
            "ef1af45bbfcb71790d8331b99db10216806b7e5b400dc93d7d92a64d952b7665")
        data=json.loads(wire)
        hit=next(c["effect"] for c in data["attack"]["controllers"] if c["kind"]=="hitdef")
        self.assertEqual((hit["guardflag"],hit["ground.type"],hit["p2stateno"]),("m","low",231))
        self.assertEqual([r["state"] for r in data["borrowed"]],[231,232])
        self.assertTrue(all(r["track"]["airOwner"]=="owned" and
                            r["track"]["spriteOwner"]=="peer" for r in data["borrowed"]))
        self.assertEqual(data["borrowed"][0]["track"]["durations"][-1],-1)
        self.assertEqual(data["borrowed"][1]["track"]["durations"][-1],9)
        self.assertIn([-1,0],data["borrowed"][0]["track"]["offsets"])

if __name__=="__main__":unittest.main()
