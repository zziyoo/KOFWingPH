import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections

class NormalHelperAndNull(unittest.TestCase):
    def lower(self,body):
        return controller(read_sections('[State -2,source]\ntrigger1=1\n'+body)[0])['effect']
    def test_normal_helper_shape(self):
        row=self.lower('type=Helper\nid=20\nstateno=100\nhelpertype=normal\nkeyctrl=0\npostype=P1\npos=10,9\nsprpriority=-1')
        self.assertEqual('helper-root',row['kind'])
        self.assertNotIn('sprpriority',row)
        for extra in ('keyctrl=1','helpertype=player','postype=P2','redirectid=3','size.xscale=.1'):
            self.assertEqual('unsupported',self.lower('type=Helper\nid=1\nstateno=100\n'+extra)['kind'])
    def test_native_disabled_controller_ignores_unused_attributes(self):
        self.assertEqual({'kind':'null'},self.lower('type=Null\nid=20\nstateno=100\nkeyctrl=1'))
