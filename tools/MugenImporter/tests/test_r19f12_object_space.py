import unittest
from test_r19f7_global_source import compile_owned
from test_r19f11_object_obligations import authored

class F12SourceSpace(unittest.TestCase):
    def test_negative_and_offscreen_source_units_are_not_display_offsets(self):
        _,_,r=compile_owned(authored('-13,9999',''))
        self.assertFalse(r['gaps'])
        rule=next(x for x in r['sourceObjectPlan']['spawnRules'] if x['phase']=='GlobalTick')
        self.assertEqual(dict(basis='Parent',x=-13,y=9999),rule['space'])

    def test_unsupported_reference_never_materializes_a_provider(self):
        _,_,r=compile_owned(authored('0,0\npostype=left',''))
        self.assertNotIn('sourceObjectPlan',r)
        self.assertNotIn(801,r['phaseCoverage']['locallyGenerated']['object'])
        self.assertTrue(any(g.get('objectState')==801 and g['field']=='postype' for g in r['gaps']))
