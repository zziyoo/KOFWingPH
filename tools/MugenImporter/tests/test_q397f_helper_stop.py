import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir
def site(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)
class HelperStopTests(unittest.TestCase):
    def test_one_frame_silent_helper_superpause(self):
        raw='type=SuperPause\ntrigger1=movehit\ntime=1\nanim=-1\nsound=-1\ndarken=0\np2defmul=1'
        row=site(raw);self.assertIsNone(row['barrier'])
        self.assertEqual('0',row['values']['movetime']['value'])
        self.assertIn('sound',row['values'])
        self.assertIsNotNone(site(raw.replace('time=1','time=2'))['barrier'])
    def test_native_random_peer_offset(self):
        raw='type=Explod\ntrigger1=movehit\nanim=4130\npos=0,-50\npostype=p2\nrandom=100,100\nbindtime=1\nsupermove=1'
        row=site(raw);self.assertIsNone(row['barrier'])
        self.assertEqual('100',row['values']['random.x']['value'])
        self.assertEqual('100',row['values']['random.y']['value'])
        self.assertEqual('-',row['values']['id']['value'])
        self.assertIsNotNone(site(raw.replace('postype=p2','postype=p1'))['barrier'])
if __name__=='__main__': unittest.main()
