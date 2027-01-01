import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir

def site(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)

class SuperHelperTests(unittest.TestCase):
    def test_literal_unit_size(self):
        raw='type=Helper\ntrigger1=time=0\nname="DM"\nid=7000\nstateno=7000\nsize.xscale=1\nsize.yscale=1\nsupermovetime=999\npausemovetime=999'
        r=site(raw)
        self.assertIsNone(r['barrier'])
        self.assertEqual('1',r['values']['size.xscale']['value'])
        self.assertEqual('1',r['values']['size.yscale']['value'])
        self.assertIsNotNone(site(raw.replace('size.xscale=1','size.xscale=2'))['barrier'])
    def test_back_screen_explod(self):
        r=site('type=Explod\ntrigger1=1\nanim=ifelse(Time<4,7005,7006)\nid=7005\npostype=back\npos=0,0\nownpal=1\nsupermove=1\nsprpriority=-6\nremoveongethit=1')
        self.assertIsNone(r['barrier'])
        self.assertEqual('BACK',r['values']['postype']['value'])
        self.assertEqual('1',r['values']['removeongethit']['value'])
    def test_source_global_visual_assertions(self):
        r=site('type=AssertSpecial\ntrigger1=1\nflag=NoFG\nflag2=NOBG\nflag3=GlobalNoShadow\nignorehitpause=1')
        self.assertIsNone(r['barrier'])
        self.assertEqual('GLOBALNOSHADOW',r['values']['flag3']['value'])
if __name__=='__main__': unittest.main()
