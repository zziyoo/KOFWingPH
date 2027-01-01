import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir
def site(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)
class SuperAttackTests(unittest.TestCase):
    def test_explicit_zero_shadow(self):
        row=site('type=Explod\ntrigger1=time=0\nanim=6040\nshadow=0')
        self.assertIsNone(row['barrier'])
        self.assertEqual('0',row['values']['shadow']['value'])
        self.assertIsNotNone(site('type=Explod\ntrigger1=time=0\nanim=6040\nshadow=1')['barrier'])
    def test_authored_four_field_shake(self):
        row=site('type=EnvShake\ntrigger1=time=0\ntime=12\nampl=-4\nfreq=95\nphase=95')
        self.assertIsNone(row['barrier'])
        self.assertEqual('95',row['values']['phase']['value'])
if __name__=='__main__': unittest.main()
