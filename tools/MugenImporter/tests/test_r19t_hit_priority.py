import unittest
import json
import test_action_combat as base
from mugen_importer.action_profile import compile_action_profile

class HitPriorityTests(unittest.TestCase):
    def compile(self, raw=None, flag=True):
        t=base.CombatActionTests();t.setUp()
        declared=base.profile('jab')
        if flag is not None:
            declared['emitStaticHitPriority']=flag
        source=(base.FIXTURE/'owned-a.cns').read_text()
        if raw is not None:
            source=source.replace('damage=20+9,3','damage=20+9,3\npriority='+raw,1)
        return compile_action_profile({'owned.cns':source},
            (base.FIXTURE/'owned-a.air').read_text(),t.policy,declared,
            73,'OwnedAttack','owned-attack')

    def test_explicit_source_integer_and_omitted_native_default(self):
        for raw, value in ((None,4),('0,Hit',0),('2, hit',2),('7,HIT',7)):
            with self.subTest(raw=raw):
                f,_,r=self.compile(raw)
                self.assertEqual([],r['gaps'])
                self.assertEqual({value},{a['hitPriority'] for a in f['moves'][0]['attacks']})

    def test_legacy_default_is_byte_compatible(self):
        for raw in (None,'4,Hit'):
            for flag in (None,False):
                f,_,r=self.compile(raw,flag)
                self.assertEqual([],r['gaps'])
                self.assertTrue(all('hitPriority' not in a for a in f['moves'][0]['attacks']))
        f,_,r=self.compile('5,Hit',None)
        self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])

    def test_unsupported_dynamic_or_trade_types_fail_closed(self):
        for raw in ('4,Miss','4,Dodge','var(0),Hit','4+1,Hit','-1,Hit','8,Hit','4,Hit,Hit'):
            with self.subTest(raw=raw):
                f,_,r=self.compile(raw)
                self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])
        f,_,r=self.compile('4,Hit','true')
        self.assertTrue(r['gaps']);self.assertEqual([],f['moves'])

    def test_generated_runtime_fixture_is_exact(self):
        fighter,_,report=self.compile('2,Hit')
        self.assertEqual([],report['gaps'])
        self.assertEqual(fighter,json.loads((base.ROOT/'tests/fixtures/r19t-hit-priority/fighter.json').read_text()))
