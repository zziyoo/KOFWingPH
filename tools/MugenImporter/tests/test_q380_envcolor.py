import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections

class NativeEnvironmentFlash(unittest.TestCase):
    def test_white_under_one_frame(self):
        row=controller(read_sections('[State -2]\ntype=EnvColor\ntrigger1=projhit=1\nvalue=255,255,255\ntime=1\nunder=1\nignorehitpause=1')[0],guard_masks=True)
        self.assertEqual({'kind':'envcolor-local','red':255,'green':255,'blue':255,'time':1,'under':1},row['effect'])
    def test_longer_or_nonwhite_remains_barrier(self):
        for value in ('255,255,0','255,255,255,255'):
            row=controller(read_sections('[State -2]\ntype=EnvColor\ntrigger1=1\nvalue='+value+'\ntime=1\nunder=1')[0],guard_masks=True)
            self.assertEqual('unsupported',row['effect']['kind'])
