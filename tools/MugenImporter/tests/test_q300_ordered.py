import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections
class OrderedDamageAndRandom(unittest.TestCase):
    def lower(self,body):
        return controller(read_sections('[State -2,source]\ntrigger1=1\n'+body)[0])['effect']
    def test_range_order(self):
        r=self.lower('type=VarRandom\nv=50\nrange=95,105')
        self.assertEqual('varrandom',r['kind'])
        self.assertEqual('50',r['index']['value'])
        self.assertEqual(['95','105'],[v['value'] for v in r['range']])
    def test_legacy_defense_defaults(self):
        row=self.lower('type=DefenceMulSet\nvalue=.96')
        self.assertEqual('defencemulset',row['kind']);self.assertEqual('0',row['multype']['value']);self.assertEqual('1',row['onhit']['value'])
    def test_local_stop_sound_shape(self):
        r=self.lower("type=StopSnd\nchannel=28")
        self.assertEqual(("stopsnd-local","28"),(r["kind"],r["channel"]["value"]))
        self.assertEqual("unsupported",self.lower("type=StopSnd\nchannel=28\nredirectid=4")["kind"])
    def test_redirect_and_unproved_type_refuse(self):
        for body in ['type=VarRandom\nv=50\nrange=1,2,3','type=DefenceMulSet\nvalue=1\nmultype=2','type=DefenceMulSet\nvalue=1\nredirectid=5']:
            self.assertEqual('unsupported',self.lower(body)['kind'])
