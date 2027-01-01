import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir

def site(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)
class SuperVisualTests(unittest.TestCase):
    def test_legacy_supermove_and_remove_flag(self):
        r=site('type=Explod\ntrigger1=time=0\nanim=2005\nid=2000\nsupermove=1\nremoveongethit=1\nremovetime=-1')
        self.assertIsNone(r['barrier'])
        self.assertEqual('1',r['values']['removeongethit']['value'])
        self.assertEqual('-',r['values']['supermovetime']['value'])
        self.assertEqual('1',r['values']['supermovetime']['args'][0]['value'])
        r=site('type=Explod\ntrigger1=time=0\nanim=2005\nsupermove=1\nsupermovetime=2')
        self.assertEqual('2',r['values']['supermovetime']['value'])
    def test_super_flash_assertions(self):
        self.assertIsNone(site('type=AssertSpecial\ntrigger1=1\nflag=NoFG\nflag2=NoBG')['barrier'])
        self.assertIsNone(site('type=EnvColor\ntrigger1=time=2\nvalue=255,255,255\ntime=1\nunder=1')['barrier'])
        self.assertIsNotNone(site('type=EnvColor\ntrigger1=time=2\nvalue=1,2,3\ntime=1\nunder=1')['barrier'])
if __name__=='__main__': unittest.main()
