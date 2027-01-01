import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir

def site(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)

class LocalPositiveSoundStop(unittest.TestCase):
    def test_local_literal_channel(self):
        row=site('type=StopSnd\ntrigger1=Animelem=11\nchannel=28')
        self.assertIsNone(row['barrier'])
        self.assertEqual('28',row['values']['channel']['value'])
    def test_global_and_redirect_stay_rejected(self):
        for operand in ('channel=-1','channel=28\nredirectid=4','channel=var(1)'):
            self.assertIsNotNone(site('type=StopSnd\ntrigger1=1\n'+operand)['barrier'])
