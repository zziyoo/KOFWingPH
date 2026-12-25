"""Tests for the real State 0 / native Standing boundary evidence."""
from __future__ import annotations

import json
import os
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import native_standing_audit as audit  # noqa: E402
import native_standing_probe as probe  # noqa: E402

ROOT = HERE.parents[1]
GROUPS = ROOT / 'docs/r19c/hitdefattr-dependency-groups.json'


class HelperTests(unittest.TestCase):
    def test_file_order_and_symbolic_features(self):
        text = ('[Files]\nSt = hero.cns\nSt10 = later.cns\nSt2 = mid.cns\n'
                'Cmd = hero.cmd\nStCommon = common.cns\n')
        sections = audit.parse_def(text)
        resolved = audit.ordered_state_files(
            sections, 'pack/hero.def',
            {'pack/hero.cns', 'pack/later.cns', 'pack/mid.cns', 'pack/hero.cmd', 'pack/common.cns'})
        self.assertEqual(['st', 'st2', 'st10', 'cmd', 'stcommon'],
                         [row['key'] for row in resolved])
        self.assertEqual({'anim', 'animtime', 'var(10)'},
                         audit.symbols_in('Anim = 5 && AnimTime = 0 && var(10) = 2'))

    def test_quoted_identity_is_not_a_symbol_or_numeric_literal(self):
        value='name = "SyntheticSecret42" && var(17) = 1'
        self.assertEqual({'name','var(17)'},audit.symbols_in(value))
        row,_=audit.parse_controllers(['type=Null','trigger1='+value],1,1)
        self.assertEqual([1,17],row['numericLiterals'])

    def test_symbols_keep_function_like_triggers_but_factor_vars(self):
        self.assertEqual({'animtime', 'ishelper', 'var(59)'},
                         audit.symbols_in('AnimTime(1) >= 0 && IsHelper && var(59) = 1'))


class CommittedEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.ref = json.loads((HERE / 'native_standing_reference_evidence.json').read_text(encoding='utf-8'))
        cls.corpus = json.loads((HERE / 'native_standing_corpus_evidence.json').read_text(encoding='utf-8'))

    def test_probe_grades_and_counts(self):
        ref = self.ref
        self.assertEqual(22, ref['passed'])
        self.assertEqual(0, ref['failed'])
        self.assertEqual({probe.NATIVE_GRADE: 9, probe.MODEL_GRADE: 13}, ref['gradeCounts'])
        self.assertTrue(all(a['ok'] for a in ref['anchors']))
        self.assertFalse(ref['fullEngineRun'])
        self.assertFalse(ref['nativeStandingRuntimeRun'])
        grades = {c['name']: c['evidenceGrade'] for c in ref['cases']}
        for name in ('statedef_omitted_anim_does_not_call_change_anim',
                     'statedef_explicit_anim_calls_change_anim',
                     'statedef_anim_minus_one_skips_change',
                     'statedef_missing_ctrl_keeps_inherited_flag'):
            self.assertEqual(probe.NATIVE_GRADE, grades[name])
        for name in ('model_state0_changeanim_gate_and_mode_variable',
                     'model_intro_end_selfstates_zero_with_ctrl_one',
                     'model_round_reset_enters_5900_with_first_anim_ctrl_zero',
                     'model_native_standing_lacks_state0_body_effects'):
            self.assertEqual(probe.MODEL_GRADE, grades[name])

    def test_state_zero_metadata_and_shadow_classification(self):
        z = self.corpus['stateZero']
        self.assertEqual({'type', 'physics', 'sprpriority'}, set(z['headerFields']))
        self.assertEqual(('omitted', None), (z['headerAnim'], z['headerCtrl']))
        self.assertEqual({'afterimage': 1, 'changeanim': 1, 'changestate': 1,
                          'destroyself': 1, 'turn': 1, 'velset': 1}, z['controllerKinds'])
        self.assertEqual((89, 87), (z['literalIncomingEdges'], z['literalIncomingDistinctStates']))
        self.assertEqual({'1': 76, 'omitted': 13}, z['literalIncomingCtrlParams'])
        self.assertEqual([-3, -1], z['globalLiteralIncomingSources'])
        s = self.corpus['shadowStates']
        self.assertEqual(54, s['count'])
        self.assertEqual({'explicit': 54}, s['headerAnimCounts'])
        self.assertEqual({'1': 49, 'omitted': 5}, s['edgeCtrlParamCounts'])
        self.assertEqual({'reject': 54}, s['nativeStandingSubstitutionCounts'])
        self.assertEqual({'real-source-state-0': 54}, s['requiredBodyCounts'])
        self.assertEqual(54, s['blockingReasonCounts']['state0-afterimage-time0'])
        self.assertEqual(5, s['blockingReasonCounts']['state0-ctrl-inherited-when-edge-omits-ctrl'])
        for row in s['rows']:
            self.assertEqual(0, row['literalTarget'])
            self.assertEqual(1, row['edgeCountToZero'])
            self.assertEqual('reject', row['nativeStandingSubstitution'])
            self.assertIn('state0-changeanim-inherited-anim-or-clock', row['blockingReasons'])

    def test_shadow_group_is_located_by_metadata_not_hardcoded_ids(self):
        group = self.corpus['reportShadowGroup']['group']
        self.assertEqual('state-entry-transition', group['category'])
        self.assertEqual('dependency', group['field'])
        self.assertEqual(54, group['occurrences'])
        self.assertEqual(54, len(self.corpus['reportShadowGroup']['sourceOwners']))

    def test_artifacts_are_redacted(self):
        for path in (HERE / 'native_standing_reference_evidence.json',
                     HERE / 'native_standing_corpus_evidence.json'):
            text = path.read_text(encoding='utf-8')
            for needle in ('C:/', 'C:\\', 'Users/', 'Desktop'):
                self.assertNotIn(needle, text)
        corpus_text = (HERE / 'native_standing_corpus_evidence.json').read_text(encoding='utf-8')
        for needle in ('trigger1 =', 'else if', 'Terry Bogard', 'ikaruga'):
            self.assertNotIn(needle, corpus_text)


@unittest.skipUnless(os.environ.get('R19C_TERRY_ZIP'), 'authorized Terry ZIP not provided')
class RealArchiveTests(unittest.TestCase):
    def test_corpus_matches_committed_evidence(self):
        result = audit.audit(Path(os.environ['R19C_TERRY_ZIP']), GROUPS)
        committed = json.loads((HERE / 'native_standing_corpus_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(committed['stateZero'], result['stateZero'])
        self.assertEqual(committed['shadowStates'], result['shadowStates'])
        self.assertEqual(committed['allLiteralZeroSources'], result['allLiteralZeroSources'])


@unittest.skipUnless(os.environ.get('R19C_REF_SOURCE') and os.environ.get('R19C_GO'),
                     'pinned reference source and Go toolchain not provided')
class ReferenceProbeTests(unittest.TestCase):
    def test_probe_matches_committed_evidence(self):
        result = probe.run_probe(Path(os.environ['R19C_REF_SOURCE']), Path(os.environ['R19C_GO']))
        committed = json.loads((HERE / 'native_standing_reference_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(committed['sourceBlobSha1Verified'], result['sourceBlobSha1Verified'])
        self.assertEqual(committed['passed'], result['passed'])
        self.assertEqual(committed['gradeCounts'], result['gradeCounts'])
        self.assertTrue(all(a['ok'] for a in result['anchors']))
        self.assertEqual(0, result['failed'])


if __name__ == '__main__':
    unittest.main()
