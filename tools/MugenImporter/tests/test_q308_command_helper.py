import unittest
from mugen_importer.action_bank import expression
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections

class CommandHelper(unittest.TestCase):
    def test_keyctrl_one_real_shape(self):
        row=controller(read_sections('[State -2, helper]\ntype=Helper\ntrigger1=1\nid=1\nstateno=100\nkeyctrl=1')[0])['effect']
        self.assertEqual('helper-root',row['kind'])
        self.assertEqual('1',row['keyctrl']['value'])
    def test_redirected_native_command(self):
        for subject in ('root','parent'):
            row=expression(subject+',command = "hakura"')
            self.assertEqual('subject-command',row['kind'])
            self.assertEqual(subject,row['value'])
            self.assertEqual('hakura',row['args'][0]['value'])
        self.assertEqual('unary',expression('root,command != "hakura"')['kind'])
    def test_native_redirect_palette_position(self):
        for subject in ('root','parent'):
            for member in ('palno','pos x','pos y'):
                row=expression(subject+','+member)
                self.assertEqual('subject',row['kind'])
    def test_screen_helper_native_anchor(self):
        for side in ('left','right'):
            row=controller(read_sections(f'[State -2, helper]\ntype=Helper\ntrigger1=1\nid=1\nstateno=100\npostype={side}\npos=5,-9999')[0])['effect']
            self.assertEqual('helper-root',row['kind'])
            self.assertEqual(side,row['postype'])
    def test_reject_other_key_flags(self):
        for flags in ('2','3','1,1','var(1)'):
            row=controller(read_sections('[State -2, helper]\ntype=Helper\ntrigger1=1\nid=1\nstateno=100\nkeyctrl='+flags)[0])['effect']
            self.assertEqual('unsupported',row['kind'])
