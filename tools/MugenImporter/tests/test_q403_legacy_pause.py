import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections
class LegacyPause(unittest.TestCase):
    def row(self,pause):
        rows=read_sections('[State -1,A]\ntype=ChangeState\ntrigger1=1\nvalue=0\nignorehitpause='+pause+'\n')
        return controller(rows[0])
    def test_parenthesized_expression_native_atoi_zero(self):
        c=self.row('(var(40) = 4)')
        self.assertFalse(c['ignoreHitPause'])
        self.assertEqual(c['gap'],'')
    def test_literal_true_still_true(self):
        c=self.row('1')
        self.assertTrue(c['ignoreHitPause'])
        self.assertEqual(c['gap'],'')
    def test_other_unproved_fields_unchanged(self):
        self.assertIn('unproved ignorehitpause',self.row('unknown syntax')['gap'])
if __name__=='__main__': unittest.main()
