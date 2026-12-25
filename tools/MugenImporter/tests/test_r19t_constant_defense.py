import json
import unittest

import test_whole_registry as base
FIX, ROOT = base.FIX, base.ROOT
from mugen_importer.combat import compile_character, apply_archive_gaps

FIELD = 'hitDefOnHitDefenseMultiplier'
FLAG = 'constantOnHitDefense'
GLOBAL = """
[Statedef -2]
[State 999, constant local defense]
type=DefenceMulSet
trigger1=1
value=0.5
onHit=1
mulType=0
ignorehitpause=1
"""

class ConstantOnHitDefenseTests(unittest.TestCase):
    def lower(self, tail=GLOBAL, flag=True, policy_update=None, domain_update=None, extra_sources=None):
        self.src = (FIX/'owned.cns').read_text() + tail
        self.air = (FIX/'owned.air').read_text()
        policy = json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())
        policy['fighter'].update(policy_update or {})
        domain = json.loads((FIX/'domain.json').read_text())
        if flag is not None:
            domain[FLAG] = flag
        domain.update(domain_update or {})
        return compile_character({**(extra_sources or {}),'owned.cns': self.src}, self.air, policy,
                                 'OwnedMulti', 'owned-multi', source_domain=domain)

    def test_literal_source_is_installed_only_after_complete_link(self):
        f, b, r = self.lower()
        self.assertEqual([], r['gaps'])
        self.assertEqual([73,77,88,164], r['installedInFighter'])
        self.assertEqual({'numerator':1, 'denominator':2}, f[FIELD])
        receipt = r['constantOnHitDefense']
        self.assertEqual('owned.cns', receipt['file'])
        self.assertEqual('[State 999, constant local defense]', self.src.splitlines()[receipt['line']-1])
        self.assertEqual(-2, receipt['state'])
        self.assertEqual(f[FIELD], receipt['ratio'])
        self.assertTrue(receipt['finalLinked'])
        self.assertFalse(receipt['coreVerified'])
        self.assertFalse(receipt['windowsVerified'])
        self.assertFalse(r['releaseAccepted'])

    def test_no_opt_in_never_silently_discards_global(self):
        for flag in (None, False):
            f, _, r = self.lower(flag=flag)
            self.assertNotIn(FIELD, f)
            self.assertFalse(r['installedInFighter'])
            self.assertTrue(r['gaps'])

    def test_legacy_registry_stays_identical_without_source_controller(self):
        f, b, r = self.lower(tail='', flag=None)
        control = base.WholeRegistryTests()
        control.setUp()
        self.assertEqual(control.compile(), (f,b,r))

    def test_exact_binary_constant_values_only(self):
        for raw, pair in [('0.25',(1,4)), ('1',(1,1)), ('2',(2,1)), ('4.0',(4,1))]:
            with self.subTest(raw=raw):
                f, _, r = self.lower(GLOBAL.replace('0.5',raw))
                self.assertEqual([],r['gaps'])
                self.assertEqual(dict(zip(('numerator','denominator'),pair)), f[FIELD])

    def test_unsupported_sources_cannot_close_or_install(self):
        variants = [
            '', GLOBAL.replace('value=0.5','value=0.96'),
            GLOBAL.replace('value=0.5','value=0'), GLOBAL.replace('value=0.5','value=-1'),
            GLOBAL.replace('value=0.5','value=var(5)'),
            GLOBAL.replace('value=0.5','value=1/2'),
            GLOBAL.replace('value=0.5','value=1e-1'),
            GLOBAL.replace('trigger1=1','trigger1=life<1000'),
            GLOBAL.replace('trigger1=1','trigger1=1\ntriggerall=1'),
            GLOBAL.replace('onHit=1','onHit=0'), GLOBAL.replace('onHit=1',''),
            GLOBAL.replace('mulType=0','mulType=1'), GLOBAL.replace('mulType=0',''),
            GLOBAL.replace('ignorehitpause=1','ignorehitpause=0'),
            GLOBAL.replace('ignorehitpause=1',''),
            GLOBAL+'redirectid=0\n', GLOBAL+'persistent=0\n',
            GLOBAL+'value=1\n', GLOBAL.replace('[Statedef -2]','[Statedef -3]'),
            GLOBAL + GLOBAL.replace('[Statedef -2]','[Statedef -3]'),
            GLOBAL+'\n[Statedef -2]\n[State -2, duplicate]\ntype=Null\ntrigger1=1\n',
            GLOBAL+'\n[State -2, additional]\ntype=Null\ntrigger1=1\n',
            GLOBAL+'\n[Statedef 19382]\n[State 19382, competing]\ntype=DefenceMulSet\ntrigger1=1\nvalue=1\n',
            GLOBAL+'\n[Statedef -3]\n[State -3, unknown]\ntype=VarAdd\ntrigger1=1\nv=0\nvalue=1\n',
        ]
        for source in variants:
            with self.subTest(source=source):
                f,b,r=self.lower(source)
                self.assertNotIn(FIELD,f)
                self.assertFalse(f['moves'] or f['commands'] or b['moves'] or r['installedInFighter'])
                self.assertTrue(r['gaps'])

    def test_policy_conflict_is_not_treated_as_source(self):
        for patch in ({FIELD:{'numerator':1,'denominator':4}},
                      {'damageRules':{'defenseMultiplier':{'numerator':2,'denominator':1},
                                      'hitstunDefenseMultiplier':{'numerator':1,'denominator':1}}}):
            with self.subTest(patch=patch):
                with self.assertRaisesRegex(ValueError, 'constantOnHitDefense'):
                    self.lower(policy_update=patch)
        with self.assertRaisesRegex(ValueError,'constantOnHitDefense'):
            self.lower(flag='true')
        with self.assertRaisesRegex(ValueError,'constantOnHitDefense'):
            self.lower(domain_update={'routeModel':'E3'})

    def test_missing_archive_dependency_revokes_install_and_receipt(self):
        f,b,r=self.lower()
        apply_archive_gaps(f,b,r,[{'file':'original.def','line':7,'field':'stcommon','reason':'unavailable'}])
        self.assertNotIn(FIELD,f)
        self.assertFalse(r['constantOnHitDefense']['finalLinked'])
        self.assertFalse(r['installedInFighter'])

    def test_orphan_state_is_not_a_complete_source_corpus(self):
        f,b,r=self.lower(extra_sources={'orphan.cns':'[State -2, orphan]\ntype=DefenceMulSet\ntrigger1=1\nvalue=2\n'})
        self.assertNotIn(FIELD,f)
        self.assertFalse(r['installedInFighter'])
        self.assertTrue(any('orphan' in gap['reason'] for gap in r['gaps']))

    def test_unsupported_positive_state_revokes_all_linkage(self):
        f,b,r=self.lower(GLOBAL+'\n[Statedef 50000]\ntype=S\nmovetype=A\nphysics=N\nanim=99999\n')
        self.assertNotIn(FIELD,f)
        self.assertFalse(f['moves'] or b['moves'] or r['installedInFighter'])
        self.assertFalse(r['constantOnHitDefense']['finalLinked'])

    def test_generated_runtime_fixture_matches_registry(self):
        f,_,r=self.lower()
        self.assertEqual([],r['gaps'])
        self.assertEqual(f,json.loads((ROOT/'tests/fixtures/r19t-constant-defense/fighter.json').read_text()))
