import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir

def site(attr, match):
    raw='[Statedef 10]\n[State 10]\ntype=HitDef\ntrigger1=1\nattr='+attr+'\nid=1305\nnochainid='+match
    row,=build_ir({'actor':raw},'')['states'][0]['controllers']
    return compile_site(row)

class AirNoChain(unittest.TestCase):
    def test_air_special_exact_selector(self):
        row=site('A,SA','1305')
        self.assertIsNone(row['barrier'])
        self.assertEqual('1305',row['values']['nochainid']['value'])
    def test_unproved_selector_stays_unlinked(self):
        for attr,selector in [('A,SA','1304'),('A,SA','1305,1304'),('A,HA','1305'),('A,SA','var(1)')]:
            self.assertIsNotNone(site(attr,selector)['barrier'])
