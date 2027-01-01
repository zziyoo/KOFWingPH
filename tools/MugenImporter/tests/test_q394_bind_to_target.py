import unittest
from mugen_importer.action_bank import operands

class NativeFeetBindTests(unittest.TestCase):
    def test_one_tick_feet_native_default(self):
        for fields in ({'pos':'20,0'},{'pos':'20,0','time':'1'}):
            binding=operands('bindtotarget',fields.copy())
            self.assertEqual({k:v['value'] for k,v in binding.items()},{'time':'1','x':'20','y':'0'})

    def test_reject_unsupported_forms(self):
        for fields in ({'pos':'20'}, {'pos':'20,0,0'}, {'pos':'20,0','time':'2'}, {'pos':'20,0','id':'1'}, {'pos':'20,0','index':'0'}, {'pos':'20,0,head'}):
            with self.assertRaises(ValueError):
                operands('bindtotarget',fields.copy())
        with self.assertRaises(ValueError):
            operands('bindtotarget',{'pos':'20,0'},legacy_cns=False)
