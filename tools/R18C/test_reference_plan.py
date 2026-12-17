import unittest
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from reference_probe import double_forward,frame_for_age,half_circle,inspect

class ReferencePlan(unittest.TestCase):
    def test_tap_releases_and_neutral(self):
        self.assertEqual(half_circle('a'),[[10,13,'B'],[12,17,'D'],[16,19,'F'],[18,18,'a']])
        self.assertEqual(double_forward(36,'b'),[[34,34,'F'],[36,36,'F+b']])
    def test_freeze_and_wrong_branch_fail_closed(self):
        def row(frame,state,time):
            return {'frame':frame,'chars':[{'state':state,'time':time},{'state':0,'life':1000,'guarded':False}]}
        rows=[row(30,1550,6),row(31,1550,6),row(32,1550,7),row(33,1551,1)]
        self.assertEqual(frame_for_age(rows,0,1550,6),32)
        self.assertEqual(inspect(rows,0,[1550,1551])['targetDamage'],0)
        with self.assertRaises(ValueError):inspect(rows,0,[1550,1551,1552])
        with self.assertRaises(ValueError):frame_for_age(rows,0,1551,3)
