import json
import unittest
import test_whole_registry as base
FIX, ROOT = base.FIX, base.ROOT
from test_r19t_constant_defense import GLOBAL as DEFENSE
from mugen_importer.combat import compile_character, apply_archive_gaps

FLAG = 'constantNoAirGuard'
GLOBAL = """
[Statedef -2]
[State 42, local guard prohibition]
type=AssertSpecial
trigger1=1
flag=noairguard
ignorehitpause=1
"""

class ConstantNoAirGuardTests(unittest.TestCase):
    def lower(self, tail=GLOBAL, flag=True, defense=False, policy_update=None, domain_update=None, extra_sources=None):
        self.src=(FIX/'owned.cns').read_text()+tail
        policy=json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())
        policy['fighter']['movement'].update(policy_update or {})
        domain=json.loads((FIX/'domain.json').read_text())
        if flag is not None:
            domain[FLAG]=flag
        if defense:
            domain['constantOnHitDefense']=True
        domain.update(domain_update or {})
        return compile_character({**(extra_sources or {}),'owned.cns':self.src},
            (FIX/'owned.air').read_text(),policy,'OwnedMulti','owned-multi',source_domain=domain)

    def test_source_flag_and_receipt(self):
        f,_,r=self.lower()
        self.assertEqual([],r['gaps'])
        self.assertEqual([73,77,88,164],r['installedInFighter'])
        self.assertIs(f['movement']['noAirGuard'], True)
        receipt=r[FLAG]
        self.assertEqual(-2, receipt['state'])
        self.assertEqual('[State 42, local guard prohibition]', self.src.splitlines()[receipt['line']-1])
        self.assertTrue(receipt['finalLinked'])
        self.assertFalse(receipt['coreVerified'] or receipt['windowsVerified'] or r['releaseAccepted'])

    def test_joint_independent_static_globals(self):
        for source in (GLOBAL+DEFENSE.replace('[Statedef -2]',''), DEFENSE+GLOBAL.replace('[Statedef -2]','')):
            f,_,r=self.lower(source,defense=True)
            self.assertEqual([],r['gaps'])
            self.assertTrue(f['movement']['noAirGuard'])
            self.assertEqual({'numerator':1,'denominator':2},f['hitDefOnHitDefenseMultiplier'])
            self.assertTrue(r[FLAG]['finalLinked'] and r['constantOnHitDefense']['finalLinked'])

    def test_missing_opt_in_does_not_discard_source_controller(self):
        for flag in (False,None):
            f,_,r=self.lower(flag=flag)
            self.assertNotIn('noAirGuard',f['movement'])
            self.assertTrue(r['gaps'])
            self.assertFalse(r['installedInFighter'])

    def test_invalid_source_blocks_corpus(self):
        variants=['',GLOBAL.replace('flag=noairguard','flag=nojuggle'),
            GLOBAL.replace('trigger1=1','trigger1=life<500'),
            GLOBAL.replace('ignorehitpause=1','ignorehitpause=0'),
            GLOBAL.replace('ignorehitpause=1',''),
            GLOBAL+'enabled=0\n', GLOBAL+'enabled=var(5)\n',
            GLOBAL+'redirectid=0\n', GLOBAL+'flag2=nojuggle\n',
            GLOBAL+'persistent=0\n', GLOBAL+'flag=noairguard\n',
            GLOBAL.replace('[Statedef -2]','[Statedef -3]'),
            GLOBAL+'\n[Statedef -2]\n[State -2, duplicate]\ntype=Null\ntrigger1=1\n',
            GLOBAL+'\n[State -2, additional]\ntype=Null\ntrigger1=1\n',
            GLOBAL+'\n[Statedef 19382]\n[State 19382, competing]\ntype=AssertSpecial\ntrigger1=1\nflag=noairguard\n',
            GLOBAL+DEFENSE.replace('[Statedef -2]','')]
        for source in variants:
            with self.subTest(source=source):
                f,b,r=self.lower(source)
                self.assertNotIn('noAirGuard',f['movement'])
                self.assertFalse(f['moves'] or f['commands'] or b['moves'] or r['installedInFighter'])
                self.assertTrue(r['gaps'])

    def test_joint_invalid_defense_revokes_both(self):
        f,_,r=self.lower(GLOBAL+DEFENSE.replace('[Statedef -2]','').replace('value=0.5','value=var(1)'),defense=True)
        self.assertNotIn('noAirGuard',f['movement'])
        self.assertNotIn('hitDefOnHitDefenseMultiplier',f)
        self.assertFalse(r['installedInFighter'])

    def test_policy_and_domain_conflicts(self):
        for value in (True,False,None):
            with self.assertRaisesRegex(ValueError,FLAG):
                self.lower(policy_update={'noAirGuard':value})
        with self.assertRaisesRegex(ValueError,FLAG):
            self.lower(flag='true')
        with self.assertRaisesRegex(ValueError,FLAG):
            self.lower(domain_update={'routeModel':'E3'})

    def test_late_archive_gap_revokes_both(self):
        f,b,r=self.lower(GLOBAL+DEFENSE.replace('[Statedef -2]',''),defense=True)
        apply_archive_gaps(f,b,r,[{'file':'original.def','line':7,'field':'stcommon','reason':'unavailable'}])
        self.assertNotIn('noAirGuard',f['movement'])
        self.assertNotIn('hitDefOnHitDefenseMultiplier',f)
        self.assertFalse(r[FLAG]['finalLinked'] or r['constantOnHitDefense']['finalLinked'])
        self.assertFalse(r['installedInFighter'])

    def test_orphan_source_blocks_certificate(self):
        f,_,r=self.lower(extra_sources={'orphan.cns':'[State -2, orphan]\ntype=AssertSpecial\ntrigger1=1\nflag=noairguard\n'})
        self.assertNotIn('noAirGuard',f['movement'])
        self.assertFalse(r['installedInFighter'])

    def test_legacy_no_source_no_opt_in_exact(self):
        control=base.WholeRegistryTests()
        control.setUp()
        self.assertEqual(control.compile(),self.lower('',flag=None))

    def test_generated_fixture(self):
        f,_,r=self.lower()
        self.assertEqual([],r['gaps'])
        self.assertEqual(f,json.loads((ROOT/'tests/fixtures/r19t-constant-noairguard/fighter.json').read_text()))
