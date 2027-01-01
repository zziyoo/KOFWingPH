import unittest
from mugen_importer.source_ir import build_ir
from mugen_importer.action_bank import compile_site
class LegacyAssertFlag(unittest.TestCase):
    def test_number_one_is_ignored_not_aliased(self):
        text='[Statedef 17]\n[State 17]\ntype=AssertSpecial\ntrigger1=1\nflag=nofg\nflag1=noshadow\nflag2=invisible'
        row,=build_ir({'actor':text},'')['states'][0]['controllers']
        compiled=compile_site(row)
        self.assertIsNone(compiled['barrier'])
        self.assertEqual(['flag','flag2'],list(compiled['values']))
        self.assertEqual('NOFG',compiled['values']['flag']['value'])
        self.assertEqual('INVISIBLE',compiled['values']['flag2']['value'])
        self.assertIsNotNone(compile_site(row,legacy_cns=False)['barrier'])
    def test_flag1_cannot_replace_required_flag(self):
        text='[Statedef 17]\n[State 17]\ntype=AssertSpecial\ntrigger1=1\nflag1=noshadow'
        row,=build_ir({'actor':text},'')['states'][0]['controllers']
        self.assertIsNotNone(compile_site(row)['barrier'])
