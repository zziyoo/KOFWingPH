import unittest
from mugen_importer.action_bank import _compiler_source
class LegacyMalformedController(unittest.TestCase):
    def test_tolerant_cns_skips_unterminated_controller_and_body(self):
        source='[Statedef 17]\ntype=S\n[State 17,\ntype=PlaySnd\ntrigger1=1\nvalue=1,2\n[State 17, valid]\ntype=Null\ntrigger1=1'
        try: result=_compiler_source('example.cns',source)
        except ValueError as e: self.fail(str(e))
        lines=result.splitlines()
        self.assertEqual(9,len(lines))
        self.assertEqual(['','','',''],lines[2:6])
        self.assertEqual('[State 17, valid]',lines[6])
        self.assertEqual('type=Null',lines[7])
    def test_orphan_before_statedef_remains_rejected(self):
        with self.assertRaisesRegex(ValueError,'unbound state controller'):
            _compiler_source('example.cns','[State 17,\ntype=Null\ntrigger1=1')
    def test_malformed_statedef_remains_rejected(self):
        with self.assertRaisesRegex(ValueError,'unresolved StateDef header'):
            _compiler_source('example.cns','[Statedef 17\ntype=S')
if __name__=='__main__':unittest.main()
