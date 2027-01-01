import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections
class LocalAssertions(unittest.TestCase):
    def lower(self,flags):
        return controller(read_sections('[State -2, assertion]\ntype=AssertSpecial\ntrigger1=1\n'+flags)[0])['effect']
    def test_local_flags(self):
        x=self.lower('flag=NoAirGuard\nflag2=NoJuggleCheck')
        self.assertEqual('assertspecial-local',x['kind'])
        self.assertEqual(['noairguard','nojugglecheck'],x['flags'])
    def test_global_and_unknown_are_not_local(self):
        for x in ['flag=NoBarDisplay','flag=NoAirGuard\nenabled=0','flag=NoAirGuard\nredirectid=7']:
            self.assertEqual('unsupported',self.lower(x)['kind'])
    def test_nomusic_is_global_not_a_local_actor_flag(self):
        self.assertEqual({'kind':'assertspecial-nomusic'},self.lower('flag=NoMusic'))
        self.assertEqual('unsupported',self.lower('flag=NoMusic\nflag2=NoShadow')['kind'])
