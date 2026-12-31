import unittest
from mugen_importer.ordered_selection import controller
from mugen_importer.state200 import read_sections

class RootAttackAndModify(unittest.TestCase):
    def lower(self,body):
        return controller(read_sections('[State -2,source]\ntrigger1=1\n'+body)[0])
    def test_attack_sets_scalar_only(self):
        row=self.lower('type=AttackMulSet\nvalue=1.25')
        self.assertEqual('attackmulset',row['effect']['kind'])
        self.assertEqual('1.25',row['effect']['value']['value'])
        for body in ('type=AttackMulSet\nvalue=1\nredirectid=3',
                     'type=AttackMulSet\nvalue=1\ndamage=2','type=AttackMulSet\ndamage=2'):
            self.assertEqual('unsupported',self.lower(body)['effect']['kind'])
    def test_modify_preserves_omitted_ignore_flag(self):
        row=self.lower('type=ModifyExplod\nid=4530\nscale=(power%1000)/1000.0,1')
        self.assertEqual('modifyexplod-root',row['effect']['kind'])
        self.assertNotIn('ignorehitpause',row['effect'])
        row=self.lower('type=ModifyExplod\nid=4530\nscale=0,1\nignorehitpause=1')
        self.assertTrue(row['ignoreHitPause'])
        self.assertEqual('1',row['effect']['ignorehitpause']['value'])
        for extra in ('redirectid=3','index=0','postype=left','removetime=1'):
            self.assertEqual('unsupported',self.lower('type=ModifyExplod\nid=4530\nscale=0,1\n'+extra)['effect']['kind'])
