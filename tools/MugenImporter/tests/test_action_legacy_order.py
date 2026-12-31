import unittest
from mugen_importer import action_bank

class LegacyOrderTest(unittest.TestCase):
    def test_equal_rank_disjoint_state_members_and_repeated_file(self):
        src={'b.cns':'[Statedef 20]\n','a.cns':'[Statedef 0]\n','c.cmd':'[Statedef -1]\n'}
        deps={'st0':'b.cns','st':'a.cns','st1':'a.cns','cmd':'c.cmd'}
        self.assertEqual(['a.cns','b.cns','c.cmd'],action_bank._legacy_compiler_order(deps,src))
    def test_distinct_equal_rank_competing_definitions_refuse(self):
        src={'a.cns':'[Statedef 0]\n','b.cns':'[Statedef 0]\n','c.cmd':'[Statedef -1]\n'}
        with self.assertRaisesRegex(ValueError,'ambiguous st index'):
            action_bank._legacy_compiler_order({'st':'a.cns','st0':'b.cns','cmd':'c.cmd'},src)
    def test_duplicate_same_member_is_first_native_read(self):
        src={'a.cns':'[Statedef -3]\n[Statedef 0]\n','c.cmd':'[Statedef -1]\n'}
        self.assertEqual(['a.cns','c.cmd'],action_bank._legacy_compiler_order({'st':'a.cns','st1':'a.cns','cmd':'c.cmd'},src))
