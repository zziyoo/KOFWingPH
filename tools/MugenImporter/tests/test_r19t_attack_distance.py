import json,unittest
from pathlib import Path
import test_action_combat as base

class AttackDistanceTests(unittest.TestCase):
    def compile(self, block, *, distance=True, extra_source=None):
        t=base.CombatActionTests();t.setUp()
        if distance:t.policy['fighter']['forwardGuardDistance']={'numerator':160,'denominator':1}
        root=Path(__file__).resolve().parents[3]
        source=(root/'tests/fixtures/combat-import/owned-a.cns').read_text()
        source=source.replace('[State 73, confirmed]',block+'\n[State 73, confirmed]')
        if extra_source:source=extra_source(source)
        return t.compile(source=source)

    def test_exact_single_zero_controller_keeps_source_order_and_full_default_window(self):
        for trigger in ('1','time=3','AnimElem=2'):
            with self.subTest(trigger=trigger):
                f,_,r=self.compile('[State 73, guard]\ntype=AttackDist\ntrigger1='+trigger+'\nvalue=0')
                self.assertEqual([],r['gaps'])
                m,=f['moves']
                self.assertEqual(m['startupFrames']+m['activeFrames']+m['recoveryFrames'],m['guardThreatFrames'])
                self.assertEqual('attackdist',m['sourceProgram']['controllers'][2]['kind'])
                self.assertEqual('0',m['sourceProgram']['controllers'][2]['values']['value']['value'])

    def test_unsupported_guards_fail_closed(self):
        for fields in ('value=1','value=0,0','width=0','value=0\nheight=0','value=0\nignorehitpause=1','value=0\nredirectid=1'):
            with self.subTest(fields=fields):
                f,_,r=self.compile('[State 73, guard]\ntype=AttackDist\ntrigger1=1\n'+fields)
                self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])
        for trigger in ('movecontact','time=999','AnimElem=999'):
            f,_,r=self.compile('[State 73, guard]\ntype=AttackDist\ntrigger1='+trigger+'\nvalue=0')
            self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])
        f,_,r=self.compile('[State 73, guard]\ntype=AttackDist\ntrigger1=1\nvalue=0',distance=False)
        self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])
        block='[State 73, guard]\ntype=AttackDist\ntrigger1=1\nvalue=0'
        for change in (lambda s:s.replace('ctrl=0\n','ctrl=0\nhitdefpersist=1\n',1),
                       lambda s:s.replace('damage=20+9,3','damage=20+9,3\nguard.dist=100',1),
                       lambda s:s.replace('[State 73, confirmed]',block+'\n[State 73, confirmed]')):
            f,_,r=self.compile(block,extra_source=change)
            self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])

    def test_fixture_is_exact_importer_output(self):
        f,_,r=self.compile('[State 73, guard]\ntype=AttackDist\ntrigger1=AnimElem=2\nvalue=0')
        root=Path(__file__).resolve().parents[3]
        self.assertEqual([],r['gaps'])
        self.assertEqual(f,json.loads((root/'tests/fixtures/r19t-attack-distance/fighter.json').read_text()))
