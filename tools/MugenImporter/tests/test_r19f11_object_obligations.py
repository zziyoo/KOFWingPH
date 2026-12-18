"""An unimplemented coordinate relation is not evidence against a program's body and vice versa."""
import unittest
from test_r19f7_global_source import compile_owned
from test_r19f8_bank import SOURCE

def authored(pos,body):
    s=SOURCE.replace('stateno=801\n','stateno=801\npausemovetime=7\npos='+pos+'\n')
    return s.replace('[State 801, arm genuine edge]',body+'[State 801, arm genuine edge]')

class ObjectObligations(unittest.TestCase):
    def test_placement_and_controller_fail_independently_at_source(self):
        f,_,r=compile_owned(authored('rootdist x,999','[State 801, relocate]\ntype=PosSet\ntrigger1=1\nx=240\n'))
        errs={g['stage']:g for g in r['gaps'] if g.get('objectState')==801}
        self.assertEqual({'object-placement','object-body'},set(errs))
        self.assertEqual('pos',errs['object-placement']['field'])
        self.assertIn('posset',errs['object-body']['reason'].lower())
        self.assertNotEqual(errs['object-body']['line'],errs['object-placement']['line'])
        self.assertEqual([],f['moves']);self.assertNotIn('sourceObjectPlan',r)
        self.assertIn(802,r['phaseCoverage']['locallyGenerated']['object'])

    def test_unplaced_body_cannot_certify_root_slot_or_runnable_object(self):
        f,_,r=compile_owned(authored('rootdist x,0',''))
        self.assertTrue(any(g.get('objectState')==801 and g.get('stage')=='object-placement' for g in r['gaps']))
        self.assertFalse(any(g.get('objectState')==801 and g.get('stage')=='object-body' for g in r['gaps']))
        self.assertNotIn(801,r['phaseCoverage']['locallyGenerated']['object'])
        self.assertFalse(f['moves'])
        self.assertTrue(any('physical input slot' in g['reason'] for g in r['gaps']))
