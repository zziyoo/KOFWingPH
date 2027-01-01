import unittest
from mugen_importer.source_ir import build_ir
from mugen_importer.action_bank import compile_site
def site(body):
    text='[Statedef 17]\n[State 17]\n'+body
    row,=build_ir({'actor':text},'')['states'][0]['controllers']
    return row
class LegacyHelperAndHitDef(unittest.TestCase):
    def test_unknown_helper_supermove_is_not_explod_alias(self):
        row=site('type=Helper\ntrigger1=1\nid=2\nstateno=3\nsupermove=1')
        c=compile_site(row)
        self.assertIsNone(c['barrier'])
        self.assertEqual('0',c['values']['supermovetime']['value'])
        row=site('type=Helper\ntrigger1=1\nid=2\nstateno=3\nsupermove=1\nsupermovetime=7')
        self.assertEqual('7',compile_site(row)['values']['supermovetime']['value'])
    def test_native_hitdef_keeps_first_ground_velocity(self):
        row=site('type=HitDef\ntrigger1=1\nattr=S,SA\ndamage=30,0\nground.velocity=-3\nground.velocity=0')
        c=compile_site(row)
        self.assertIsNone(c['barrier'])
        self.assertEqual({'kind':'unary','value':'-','args':[{'kind':'number','value':'3','args':[]}]},c['values']['ground.velocity'])
        with self.assertRaisesRegex(ValueError,'duplicate'):
            compile_site(row,legacy_cns=False)
    def test_native_hitdef_keeps_first_attr(self):
        row=site('type=HitDef\ntrigger1=1\nattr=S,HP\nattr=S,SP\ndamage=30')
        self.assertEqual('S,HP',compile_site(row)['values']['attr']['value'])
        with self.assertRaisesRegex(ValueError,'duplicate'):
            compile_site(row,legacy_cns=False)
    def test_other_duplicate_and_invalid_first_still_rejected(self):
        row=site('type=HitDef\ntrigger1=1\nattr=S,SA\ndamage=30\ndamage=5')
        with self.assertRaisesRegex(ValueError,'duplicate'):
            compile_site(row)
        row=site('type=HitDef\ntrigger1=1\nattr=S,SA\nground.velocity=(\nground.velocity=0')
        self.assertIsNotNone(compile_site(row)['barrier'])
