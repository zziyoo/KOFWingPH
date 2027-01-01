import unittest
from mugen_importer.source_ir import build_ir
from mugen_importer.action_bank import compile_site
class SilentHitDef(unittest.TestCase):
    def test_explicit_minus_one_keeps_native_no_sound_selection(self):
        text='[Statedef 17]\n[State 17]\ntype=HitDef\ntrigger1=1\nattr=S,HP\nhitsound=-1\nguardsound=-1'
        row,=build_ir({'actor':text},'')['states'][0]['controllers']
        c=compile_site(row)
        self.assertIsNone(c['barrier'])
        for k in ('hitsound','guardsound'):
            self.assertEqual('F',c['values'][k+'.bank']['value'])
            self.assertEqual({'kind':'unary','value':'-','args':[{'kind':'number','value':'1','args':[]}]},c['values'][k+'.group'])
            self.assertEqual('0',c['values'][k+'.number']['value'])
        self.assertIsNotNone(compile_site(row,legacy_cns=False)['barrier'])
    def test_one_positive_sound_operand_still_refused(self):
        text='[Statedef 17]\n[State 17]\ntype=HitDef\ntrigger1=1\nattr=S,HP\nhitsound=5'
        row,=build_ir({'actor':text},'')['states'][0]['controllers']
        self.assertIsNotNone(compile_site(row)['barrier'])
