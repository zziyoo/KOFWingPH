"""Pinned AnimCompiler.readClsn fills a requested slot or the first free slot."""
import unittest
from mugen_importer.air import parse_air
from mugen_importer.state200 import collision_boxes
from mugen_importer.action_bank import _air
class NativeAirSlots(unittest.TestCase):
    def parse(self,*rows):
        action,diag=parse_air('[Begin Action 17]\nClsn2: 2\n'+'\n'.join(rows)+'\n0,0,0,0,2')
        self.assertFalse(diag)
        return action[0]
    def test_linked_action_bank_accepts_native_slot_recovery(self):
        raw='[Begin Action 17]\nClsn2: 2\nClsn2[1] = 10,-20,30,0\nClsn2[2] = -5,-10,5,0\n0,0,0,0,2'
        parsed,diag=parse_air(raw)
        self.assertFalse(diag)
        animations,rejected=_air({'actions':parsed},raw)
        self.assertEqual([],rejected)
        self.assertEqual([[-5,-10,5,0],[10,-20,30,0]],animations[0]['elements'][0]['hurt'])
    def test_one_based_out_of_range_fills_first_free_slot(self):
        a=self.parse('Clsn2[1] = 10,-20,30,0','Clsn2[2] = -5,-10,5,0')
        self.assertEqual([[[-5,-10,5,0],[10,-20,30,0]]],collision_boxes(a,2,native_index_fallback=True))
        with self.assertRaisesRegex(ValueError,'indices must be contiguous'):collision_boxes(a,2)
    def test_duplicate_fills_free_slot_without_overwriting(self):
        a=self.parse('Clsn2[0] = 1,-5,9,0','Clsn2[0] = 2,-8,8,0')
        self.assertEqual([[[1,-5,9,0],[2,-8,8,0]]],collision_boxes(a,2,native_index_fallback=True))
    def test_missing_or_extra_rectangles_remain_refused(self):
        for rows in [('Clsn2[1] = 10,-20,30,0',),
                     ('Clsn2[0] = 1,-5,9,0','Clsn2[0] = 2,-8,8,0','Clsn2[2] = 3,-3,10,0')]:
            with self.subTest(rows=rows),self.assertRaises(ValueError):collision_boxes(self.parse(*rows),2,native_index_fallback=True)
if __name__=='__main__': unittest.main()
