import unittest
from mugen_importer.source_ir import build_ir
from mugen_importer.action_bank import compile_site
class NativeNull(unittest.TestCase):
    def test_disabled_controller_fields_are_not_executed(self):
        text='[Statedef 17]\n[State 17]\ntype=Null\ntrigger1=AnimElem=4\nvar(1)=0\nignorehitpause=1\npersistent=0'
        row,=build_ir({'actor':text},'')['states'][0]['controllers']
        compiled=compile_site(row)
        self.assertIsNone(compiled['barrier'])
        self.assertEqual({},compiled['values'])
        self.assertEqual('null',compiled['kind'])
        self.assertTrue(compiled['ignoreHitPause'])
        self.assertEqual(0,compiled['persistent'])
    def test_assignment_inside_trigger_remains_in_condition(self):
        text='[Statedef 17]\n[State 17]\ntype=Null\ntrigger1=var(1):=2\nvalue=8'
        row,=build_ir({'actor':text},'')['states'][0]['controllers']
        compiled=compile_site(row)
        self.assertIsNone(compiled['barrier'])
        self.assertEqual({},compiled['values'])
        self.assertEqual('assign',compiled['condition']['kind'])
if __name__=='__main__':unittest.main()
