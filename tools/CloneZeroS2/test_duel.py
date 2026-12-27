"""Negative controls for the frame comparator and the settlement checks."""
from copy import deepcopy
import json
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from duel import check_bytes, mirrored
from match import validate


class Differential(unittest.TestCase):
    def test_world_directions(self):
        for p in range(16):
            for q in range(16):
                keys = (128 | p,32 | q)
                self.assertEqual(keys,mirrored(mirrored(keys,1),1))
        self.assertEqual((6,132),mirrored((136,10),1))

    def test_distinguish_order_type_ownership_and_signed_zero(self):
        record = {"site":[8,17,19],"owner":0,"guard":False,"bits":0,"vars":{"5":0}}
        raw = json.dumps(record).encode()
        check_bytes(raw,raw,"same")
        for change in ({"owner":1},{"site":[8,19,17]},{"guard":0},{"vars":{}},{"bits":-2147483648}):
            with self.assertRaises(ValueError):
                check_bytes(raw,json.dumps(record|change).encode(),"changed")

    def test_settlement(self):
        actor = dict(Life=125,PendingDamage=0,Ctrl=False,State=215,Power=2980,
                     GivenPower=0,EarnedPower=125)
        victim = actor | dict(Life=7,PendingDamage=7,GivenPower=20,EarnedPower=0,Power=0,State=5000)
        old = dict(Round=1,Phase=2,Finish=0,Winner=-1,Wins=[0,0],Roots=[actor,victim])
        end = old | dict(Roots=[actor | dict(Power=3000,EarnedPower=0),
                                victim | dict(Life=0,Power=20,PendingDamage=0,GivenPower=0)])
        row = dict(Frame=901,End=end,Events=[])
        validate(old,row,0,900,{})
        for side,key,value in [(0,"Power",3105),(1,"Power",40),(1,"Life",7)]:
            altered = deepcopy(row)
            altered["End"]["Roots"][side][key] = value
            with self.assertRaises(ValueError):
                validate(old,altered,0,900,{})


if __name__ == "__main__":
    unittest.main()
