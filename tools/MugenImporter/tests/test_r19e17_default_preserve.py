"""Literal preserve=0 is semantically the default rebuilt Helper, in the proved E16 scope only."""
import unittest
import test_r19e16_retained_outro as e16

def authored(s, value='0'):
    anchor='stateno=781\nkeyctrl=0'
    assert s.count(anchor)==1
    return s.replace(anchor,'stateno=781\npreserve='+value+'\nkeyctrl=0')

class DefaultPreserveTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):e16.RetainedOutroTests.setUpClass()
    @classmethod
    def tearDownClass(cls):e16.RetainedOutroTests.tearDownClass()

    def test_explicit_zero_has_identical_rebuilt_runtime_wire(self):
        t=e16.RetainedOutroTests()
        default=t.compile('default')
        explicit=t.compile('explicit-zero',authored)
        self.assertEqual([],explicit[2]['gaps'])
        self.assertEqual(default[2]['sourceObjectPlan'],explicit[2]['sourceObjectPlan'])
        self.assertEqual(default[0],explicit[0])
        self.assertEqual(default[1],explicit[1])

    def test_unsupported_values_duplicate_and_legacy_scope_remain_blocked(self):
        t=e16.RetainedOutroTests()
        for i,value in enumerate(('1','-1','0.0','var(1)','0+0','0\npreserve=0')):
            with self.subTest(value=value):
                _,_,r=t.compile('unsupported-'+str(i),lambda s:authored(s,value))
                self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)
        prev=e16.e15.ParentSelectTests()
        _,_,r=prev.compile('legacy-zero',authored,e16.e15.MARKER)
        self.assertTrue(r['gaps']);self.assertNotIn('sourceObjectPlan',r)

if __name__=='__main__':unittest.main()
