"""Tests for the independent PalFX corpus metadata audit and reference probe."""
from __future__ import annotations

import json
import os
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import palfx_corpus_audit as audit  # noqa: E402
import palfx_reference_probe as probe  # noqa: E402

TERRY_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'


DEF_TEXT = '''[Info]
Name = "Own Test"
Pal.Defaults = 1
[Files]
Cmd = own.cmd
St = first.cns
St1 = second.cns
St2 = third.cns
StCommon = common.cns
Sprite = own.sff
'''


def synthetic_members():
    first = '''
[Statedef 5900]
type = S
[State 5900, reset]
type = VarSet
triggerall = !var(39) = 1
trigger1 = roundsexisted = 0
trigger1 = time = 0
trigger1 = Life = 1
trigger2 = p2name = "A"
trigger2 = enemy,authorname = "B"
trigger3 = p3name = "C"
trigger3 = enemy,authorname = "D"
trigger4 = enemy,life > 0 && var(39) = 1
var(39) = 1
[State 5900, other]
type = ChangeState
trigger1 = Time = 0
value = 190
[Statedef 190]
type = S
[State 190, jump]
type = ChangeState
trigger1 = 1
value = 189
[Statedef 189]
type = S
anim = 1
[State 3000, late]
type = palfx
trigger1 = time = 0
add = 0,0,0
time = 1
'''
    second = '''
[Statedef 189]
type = S
anim = 2
[State 9000, dyn]
type = PalFX
triggerall = var(40) > 0
trigger1 = GameTime % 2 = 0
add = 60,60,60
mul = 220,220,220
time = 5
'''
    third = '''
[Statedef -2]
type = S
[State -2, life]
type = LifeSet
trigger1 = var(39) = 1
value = 1
[state ]
type = palfx
trigger1 = enemy,name = "X"
add = 255,0,0
time = 8
[State -2, opponent]
type = VarSet
trigger1 = Enemy(0),var(39) >= 0
var(39) = 2
'''
    cmd = '''
[Statedef -1]
type = S
[State -1, route]
type = ChangeState
trigger1 = 1
value = 5900
'''
    common = '''
[Statedef 190]
type = S
[State 190, noop]
type = Null
[State 190, p]
type = palfx
trigger1 = Time = 0
time = 1
'''
    return {
        'own.def': DEF_TEXT.encode(),
        'first.cns': first.encode('latin1'),
        'second.cns': second.encode('latin1'),
        'third.cns': third.encode('latin1'),
        'own.cmd': cmd.encode('latin1'),
        'common.cns': common.encode('latin1'),
    }


class SyntheticPalFxAuditTests(unittest.TestCase):
    def test_file_order_matches_reference_compiler_order(self):
        sections = audit.parse_def(DEF_TEXT)
        order = audit.state_file_order(sections['files'])
        self.assertEqual(['first.cns', 'second.cns', 'third.cns', 'own.cmd', 'common.cns'], order)
        # st10 sorts after st2 numerically, not lexicographically.
        sections['files']['st10'] = 'ten.cns'
        order = audit.state_file_order(sections['files'])
        self.assertEqual(['first.cns', 'second.cns', 'third.cns', 'ten.cns', 'own.cmd', 'common.cns'], order)

    def test_parses_all_palfx_shapes_and_static_parameters(self):
        result = audit.audit_files(synthetic_members(), 'own.def')
        sites = result['palFxSites']
        self.assertEqual(4, len(sites))
        by_owner = {}
        for site in sites:
            by_owner.setdefault(site['state'], []).append(site)
        late = by_owner[189][0]
        self.assertEqual(('first.cns', 29, 30), (late['member'], late['headerLine'], late['typeLine']))
        self.assertEqual({'time': '1', 'add': '0,0,0'}, late['parameters'])
        self.assertTrue(late['parameterValuesStatic'])
        self.assertEqual(['time'], late['triggers']['symbols'])
        dynamic = next(site for site in by_owner[189] if site['member'] == 'second.cns')
        self.assertTrue(dynamic['parameters']['mul'] == '220,220,220')
        self.assertIn('var', dynamic['triggers']['symbols'])
        self.assertIn('gametime', dynamic['triggers']['symbols'])
        self.assertFalse(dynamic['parameters']['mul'] == 'dynamic')
        malformed_header = by_owner[-2][0]
        self.assertEqual(('third.cns', 8), (malformed_header['member'], malformed_header['headerLine']))
        self.assertEqual({'time': '8', 'add': '255,0,0'}, malformed_header['parameters'])
        self.assertEqual(1, len(by_owner[-2]))

    def test_opening_reachability_and_duplicate_directory_metadata(self):
        result = audit.audit_files(synthetic_members(), 'own.def')
        summary = result['summary']
        self.assertEqual({'189': 2, '190': 2}, summary['duplicateStateIds'])
        self.assertEqual([5900], [s['number'] for s in result['opening']['definitions']])
        reachable = summary['literalReachableFrom5900']
        self.assertIn(189, reachable)
        self.assertEqual([190], [c['literalTarget'] for c in result['opening']['controllers']
                                  if c['type'] == 'changestate'])
        reset = next(c for c in result['opening']['controllers'] if c['type'] == 'varset')
        self.assertEqual(4, reset['headerLine'])
        self.assertEqual({'var(39)': '1'}, reset['writes'])
        groups = reset['triggers']['groupCounts']
        self.assertEqual({'triggerall': 1, 'trigger1': 3, 'trigger2': 2,
                          'trigger3': 2, 'trigger4': 1}, groups)
        self.assertEqual(4, reset['triggers']['stringLiterals'])
        self.assertIn('p2name', reset['triggers']['symbols'])
        self.assertIn('authorname', reset['triggers']['symbols'])
        # Owner 189 is reachable through the synthetic literal edge 5900 -> 190 -> 189.
        self.assertTrue(next(s for s in result['palFxSites'] if s['state'] == 189)['ownerReachableFromOpening'])
        self.assertEqual([189, 190, 5900], summary['literalReachableFrom5900'])

    def test_var39_dataflow_separates_local_and_redirected_reads(self):
        result = audit.audit_files(synthetic_members(), 'own.def')
        flow = result['var39']
        self.assertEqual(2, len(flow['writes']))  # opening var(39)=1 and redirected-owner write var(39)=2
        local = [(r['member'], r['controller'], r['field']) for r in flow['localReads']]
        redirected = [(r['member'], r['controller']) for r in flow['redirectedReads']]
        self.assertEqual(3, len(flow['localReads']))
        self.assertEqual(1, len(flow['redirectedReads']))
        self.assertEqual([], flow['unknownReads'])
        self.assertIn(('third.cns', 'lifeset', 'trigger1'), local)
        self.assertIn(('first.cns', 'varset', 'triggerall'), local)
        # Scope counterexample: redirect wraps only `enemy,life`; var(39) is the local slot.
        self.assertIn(('first.cns', 'varset', 'trigger4'), local)
        self.assertIn(('third.cns', 'varset'), redirected)  # Enemy(0),var(39) redirect, not local flag
        self.assertNotIn(('first.cns', 'varset', 'trigger4'), redirected)

    def test_private_identity_and_nonliteral_parameters_are_not_emitted(self):
        members=synthetic_members()
        members['own.def']=members['own.def'].replace(b'Name = "Own Test"',b'Name = "SyntheticIdentitySecret"\nAuthor = "SyntheticAuthorSecret"')
        members['first.cns']=members['first.cns'].replace(b'var(39) = 1\n[State 5900, other]',
            b'var(39) = ifelse(name="SyntheticExpressionSecret",1,0)\nredirectid = ifelse(name="SyntheticRedirectSecret",1,2)\n[State 5900, other]')
        result=audit.audit_files(members,'own.def')
        serialized=json.dumps(result)
        for needle in ('SyntheticIdentitySecret','SyntheticAuthorSecret','SyntheticExpressionSecret','SyntheticRedirectSecret'):
            self.assertNotIn(needle,serialized)
        self.assertFalse({'name','displayname','author'} & set(result['files']))
        reset=next(c for c in result['opening']['controllers'] if c['type']=='varset')
        self.assertEqual('dynamic',reset['writes']['var(39)'])
        self.assertEqual('redirectid:dynamic',result['var39']['writes'][0]['scope'])

    def test_def_relative_state_path_precedes_archive_root(self):
        members=synthetic_members()
        nested={'fighter/'+name:body for name,body in members.items()}
        nested['first.cns']=b'[Statedef 5900]\n[State 5900, wrong]\ntype=Null\ntrigger1=1\n'
        result=audit.audit_files(nested,'fighter/own.def')
        self.assertEqual('fighter/first.cns',result['fileOrder'][0])
        self.assertTrue(any(c['type']=='varset' for c in result['opening']['controllers']))

    def test_probe_rejects_unpinned_source(self):
        import tempfile
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for name, expected in probe.PINNED_BLOBS.items():
                (root / name).write_text('not pinned', encoding='utf-8')
            with self.assertRaisesRegex(ValueError, 'not pinned'):
                probe.load_pinned(root)


@unittest.skipUnless(os.environ.get('R19C_TERRY_ZIP'), 'authorized Terry ZIP not provided')
class RealTerryPalFxAuditTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.result = audit.audit_archive(Path(os.environ['R19C_TERRY_ZIP']), 'Terry-KOF98.def')

    def test_real_palfx_sites_and_opening_reachability(self):
        r = self.result
        self.assertEqual(TERRY_SHA256, r['archiveSha256'])
        s = r['summary']
        self.assertEqual(9, s['palFxSiteCount'])  # 8 importer-visible sites plus [state ] under -2
        self.assertEqual([-2, 189, 5120, 5201, 5210, 5616], s['palFxOwnerStates'])
        self.assertEqual([181, 182, 183, 184], s['predecessorsOf189'])
        self.assertFalse(s['state189ReachableFromOpening'])
        self.assertIn(190, s['literalReachableFrom5900'])
        self.assertIn(0, s['literalReachableFrom5900'])
        late = next(x for x in r['palFxSites'] if x['state'] == 189)
        self.assertEqual((746, 747), (late['headerLine'], late['typeLine']))
        self.assertEqual({'time': '1', 'add': '0,0,0'}, late['parameters'])
        self.assertFalse(late['ownerReachableFromOpening'])
        self.assertEqual(8, s['openingControllerCount'])
        reset = next(c for c in r['opening']['controllers'] if c['headerLine'] == 4019)
        self.assertEqual('varset', reset['type'])
        self.assertEqual({'var(39)': '1'}, reset['writes'])
        self.assertEqual({'triggerall': 1, 'trigger1': 3, 'trigger2': 2, 'trigger3': 2},
                         reset['triggers']['groupCounts'])
        self.assertEqual({'writes': 1, 'localReads': 2, 'redirectedReads': 16},
                         {'writes': len(r['var39']['writes']),
                          'localReads': len(r['var39']['localReads']),
                          'redirectedReads': len(r['var39']['redirectedReads'])})
        local_life = next(x for x in r['var39']['localReads']
                          if x['controller'] == 'lifeset' and x['state'] == -2)
        self.assertEqual(42, local_life['line'])
        self.assertEqual(1, len(r['var39']['writes']))



class CommittedPalFxAuditTests(unittest.TestCase):
    def test_committed_metadata_and_probe_evidence_match(self):
        meta = json.loads((HERE / 'palfx_corpus_metadata.json').read_text(encoding='utf-8'))
        self.assertEqual(TERRY_SHA256, meta['archiveSha256'])
        self.assertFalse({'name','displayname','author'} & set(meta['files']))
        self.assertEqual(9, meta['summary']['palFxSiteCount'])
        evidence = json.loads((HERE / 'palfx_reference_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(probe.PIN, evidence['pin'])
        self.assertEqual(0, evidence['failed'])
        self.assertEqual(35, evidence['passed'])
        self.assertEqual({probe.NATIVE_GRADE: 20, probe.MODEL_GRADE: 15},
                         evidence['gradeCounts'])
        self.assertTrue(all(c.get('evidenceGrade') in (probe.NATIVE_GRADE, probe.MODEL_GRADE)
                            for c in evidence['cases']))
        grades = {c['name']: c['evidenceGrade'] for c in evidence['cases']}
        for name in ('static_param_units', 'controller_replace_clears_prior_fields',
                     'sin_second_refresh_values', 'stack_own_and_all'):
            self.assertEqual(probe.NATIVE_GRADE, grades[name])
        for name in ('helper_ownpal_not_affected_by_later_parent',
                     'pause_freezes_local_but_global_steps',
                     'pause_freezes_explod', 'tickNextFrame_gate_freezes_explod',
                     'round_reset_clears_owner_defaults', 'match_reset_global_inactive'):
            self.assertEqual(probe.MODEL_GRADE, grades[name])
        self.assertIn(probe.NATIVE_GRADE, evidence['gradeDefinitions'])
        self.assertEqual(16, len(evidence['anchors']))
        self.assertTrue(all(a['ok'] for a in evidence['anchors']))
        names = {c['name'] for c in evidence['cases']}
        for required in ('static_param_units', 'time_one_visible_with_zero_remaining',
                         'controller_replace_clears_prior_fields', 'sin_second_refresh_values',
                         'stack_own_and_all', 'helper_ownpal_not_affected_by_later_parent',
                         'helper_shared_sees_parent_effect_write', 'pause_freezes_local_but_global_steps',
                         'explod_ownpal_birth_refresh_no_tick', 'round_reset_owner_inactive_after_step'):
            self.assertIn(required, names)


@unittest.skipUnless(os.environ.get('R19C_PALFX_REF_SOURCE') and os.environ.get('R19C_PALFX_GO'),
                     'pinned public engine source and Go toolchain not provided')
class ReferenceProbeIntegrationTests(unittest.TestCase):
    def test_reference_probe_runs_green(self):
        result = probe.run_probe(Path(os.environ['R19C_PALFX_REF_SOURCE']),
                                 Path(os.environ['R19C_PALFX_GO']))
        self.assertEqual(0, result['failed'])
        self.assertGreaterEqual(result['passed'], 35)
        self.assertEqual({probe.NATIVE_GRADE: 20, probe.MODEL_GRADE: 15},
                         result['gradeCounts'])
        self.assertTrue(all(a['ok'] for a in result['anchors']))


if __name__ == '__main__':
    unittest.main()
