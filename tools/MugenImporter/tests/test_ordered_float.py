import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections

class OrderedFloatTest(unittest.TestCase):
    def lower(self,body):
        return controller(read_sections('[State -3, floats]\ntrigger1=1\n'+body)[0])['effect']
    def test_modern_float_target(self):
        row=self.lower('type=VarSet\nfvar(39)=0\n')
        self.assertEqual(('fvarset','39','0'),(row['kind'],row['index']['value'],row['value']['value']))
    def test_old_float_target(self):
        row=self.lower('type=VarAdd\nfv=2\nvalue=1.25\n')
        self.assertEqual(('fvaradd','2','1.25'),(row['kind'],row['index']['value'],row['value']['value']))
    def test_distinct_register_domains(self):
        self.assertEqual('unsupported',self.lower('type=VarSet\nv=0\nfv=0\nvalue=1\n')['kind'])
        self.assertEqual('unsupported',self.lower('type=VarSet\nsysfvar(0)=1\n')['kind'])
        self.assertEqual('varset',self.lower('type=VarSet\nv=0\nvalue=1\n')['kind'])
