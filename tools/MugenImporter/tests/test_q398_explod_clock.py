import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir
def site(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)
class OpeningExplodClock(unittest.TestCase):
    def test_native_positive_literal_saturates_clock(self):
        raw='type=Explod\ntrigger1=1\nanim=7560\nid=7560\npostype=left\nbindtime=-1\nremovetime=-1\npausemovetime=9999999999999\nsupermovetime=9999999999999'
        row=site(raw)
        self.assertIsNone(row['barrier'])
        self.assertEqual('2147483647',row['values']['pausemovetime']['value'])
        self.assertEqual('2147483647',row['values']['supermovetime']['value'])
        self.assertIsNotNone(site(raw.replace('id=7560','id=9999999999999'))['barrier'])
    def test_enemy_vertical_position_and_velocity(self):
        row=site('type=PlaySnd\ntrigger1=enemy, Pos Y >= 0 && enemy, Vel Y > 0\nvalue=s6,2')
        self.assertIsNone(row['barrier'])
        self.assertNotIn('unresolved',str(row['condition']))
        self.assertIn('pos y',str(row['condition']))
        self.assertIn('vel y',str(row['condition']))
