import unittest
from mugen_importer.action_bank import compile_site
from mugen_importer.source_ir import build_ir

def compile_controller(raw):
    row,=build_ir({'actor':'[Statedef 10]\n[State 10]\n'+raw},'')['states'][0]['controllers']
    return compile_site(row)

class ReversalTransferTests(unittest.TestCase):
    def test_native_default_count_and_own_destination(self):
        r=compile_controller('type=ReversalDef\ntrigger1=AnimElem=2\nattr=S,SA\nreversal.attr=SC,AA\nsparkxy=50,0\nsparkno=s4110\npausetime=12,14\nhitsound=s2,1\np1stateno=1305')
        self.assertIsNone(r['barrier'])
        self.assertEqual('S,SA',r['values']['attr']['value'])
        self.assertEqual('1305',r['values']['p1stateno']['value'])
        self.assertEqual('1',r['values']['numhits']['value'])
    def test_unsupported_foreign_and_dynamic_destinations(self):
        base='type=ReversalDef\ntrigger1=1\nattr=S,SA\nreversal.attr=SC,AA\n'
        for tail in ('p2stateno=1305','p1stateno=var(0)','p1stateno=1305\nnumhits=2'):
            self.assertIsNotNone(compile_controller(base+tail)['barrier'])
    def test_old_zero_count(self):
        r=compile_controller('type=ReversalDef\ntrigger1=1\nreversal.attr=SCA,NA,SA,AP\nnumhits=0\npausetime=12,13\nsparkno=s4120\nhitsound=s2,1')
        self.assertIsNone(r['barrier'])
        self.assertEqual('0',r['values']['numhits']['value'])
        self.assertEqual('',r['values']['attr']['value'])

if __name__=='__main__': unittest.main()
