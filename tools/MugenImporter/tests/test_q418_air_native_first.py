import unittest
from mugen_importer.air import select_equivalent_air_blocks, parse_air

FIRST='[Begin Action 80]\nClsn2: 1\nClsn2[0]=-2,-5,4,3\n80,0,0,0,3\n'
SECOND='[Begin Action 80]\nClsn2: 1\nClsn2[0]=-8,-9,5,6\n80,1,0,0,4\n'

class FirstCompleteCollisionAnimation(unittest.TestCase):
    def test_native_collision_first_retains_exact_first_rows(self):
        text=FIRST+SECOND
        selected,proof=select_equivalent_air_blocks(text)
        self.assertIsNotNone(proof)
        self.assertEqual('valid-collision-first-air-definition',proof['rule'])
        self.assertEqual({'action':80,'selectedLine':1,'suppressedLines':[5],'collisionFirst':True},proof['actions'][0])
        actions,diagnostics=parse_air(selected)
        self.assertEqual([],diagnostics)
        self.assertEqual(parse_air(FIRST)[0],actions)
        self.assertEqual(len(text.splitlines()),len(selected.splitlines()))

    def test_suppressed_native_point_collision_is_not_reinterpreted(self):
        point=SECOND.replace('Clsn2[0]=-8,-9,5,6','Clsn2[0]=-8,-9,-8,-9')
        selected,proof=select_equivalent_air_blocks(FIRST+point)
        self.assertIsNotNone(proof)
        self.assertEqual('valid-collision-first-air-definition',proof['rule'])
        self.assertEqual(parse_air(FIRST)[0],parse_air(selected)[0])

    def test_bad_collision_rows_do_not_claim_native_selection(self):
        self.assertEqual((FIRST+SECOND.replace('Clsn2: 1','Clsn2: 2'),None),select_equivalent_air_blocks(FIRST+SECOND.replace('Clsn2: 1','Clsn2: 2')))
