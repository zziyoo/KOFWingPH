"""Tests for the implicit-animation reference probe and corpus audit."""
from __future__ import annotations

import json
import os
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import implicit_anim_corpus as corpus  # noqa: E402
import implicit_anim_probe as probe  # noqa: E402


class HelperTests(unittest.TestCase):
    def test_def_parsing_and_pinned_file_order(self):
        text = ('[Files]\nSt = hero.cns\nSt2 = extra.cns\nSt1 = moves.cns\n'
                'StCommon = common.cns\nCmd = hero.cmd\nCns = constants.cns\n')
        sections = corpus.parse_def(text)
        resolved = corpus.ordered_state_files(sections, 'pack/hero.def',
                                              {'pack/hero.cns', 'pack/extra.cns',
                                               'pack/moves.cns', 'pack/common.cns',
                                               'pack/hero.cmd', 'pack/constants.cns'})
        self.assertEqual(['st', 'st1', 'st2', 'cmd', 'stcommon'],
                         [row['key'] for row in resolved])
        self.assertTrue(all(row['member'].startswith('pack/') for row in resolved))

    def test_condition_feature_extraction_is_symbolic(self):
        self.assertEqual({'anim', 'animtime', 'var(10)'},
                         corpus.static_symbols('Anim = 5 && AnimTime = 0 && var(10) = 2'))
        self.assertEqual('static-literal', corpus.classify_changeanim('1'))
        self.assertEqual('conditional', corpus.classify_changeanim('ifelse(var(10)=2,1,0)'))
        self.assertEqual('expression', corpus.classify_changeanim('var(2)+1'))
        self.assertEqual({'modeVariable': 'var(10)', 'conditionEquals': 2,
                          'whenTrue': 1, 'whenFalse': 0},
                         corpus.parse_changeanim_value('ifelse(var(10)=2,1,0)'))
        self.assertEqual({}, corpus.parse_changeanim_value('var(2)+1'))

    def test_quoted_identity_is_not_a_symbol_or_numeric_literal(self):
        value='name = "SyntheticSecret42" && var(17) = 1'
        self.assertEqual({'name','var(17)'},corpus.static_symbols(value))
        row,_=corpus.parse_controller(['type=Null','trigger1='+value],1,1,'test')
        self.assertEqual([1,17],row['numericLiterals'])

    def test_omitted_header_distinct_from_explicit(self):
        states = [
            {'id': 0, 'entries': {}, 'controllers': []},
            {'id': 5, 'entries': {'anim': '5'}, 'controllers': []},
        ]
        omitted = [s for s in states if 'anim' not in s['entries']]
        explicit = [s for s in states if 'anim' in s['entries']]
        self.assertEqual([0], [s['id'] for s in omitted])
        self.assertEqual([5], [s['id'] for s in explicit])


class CommittedEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.reference = json.loads((HERE / 'implicit_anim_reference_evidence.json').read_text(encoding='utf-8'))
        cls.corpus = json.loads((HERE / 'implicit_anim_corpus_evidence.json').read_text(encoding='utf-8'))

    def test_probe_results_have_evidence_grades(self):
        ref = self.reference
        self.assertEqual(24, ref['passed'])
        self.assertEqual(0, ref['failed'])
        self.assertEqual({probe.NATIVE_GRADE: 9, probe.MODEL_GRADE: 15}, ref['gradeCounts'])
        self.assertTrue(all(a['ok'] for a in ref['anchors']))
        self.assertFalse(ref['fullEngineRun'])
        grades = {c['name']: c['evidenceGrade'] for c in ref['cases']}
        for name in ('anim_table_get_is_fresh_copy', 'anim_action_wraps_at_loopstart',
                     'anim_set_anim_elem_recomputes_clock', 'anim_held_last_frame_stays'):
            self.assertEqual(probe.NATIVE_GRADE, grades[name])
        for name in ('model_omitted_header_keeps_anim_and_clock',
                     'model_explicit_header_same_number_restarts',
                     'model_changestate_explicit_anim_same_number_restarts',
                     'model_target_time_zero_controllers_run_same_tick'):
            self.assertEqual(probe.MODEL_GRADE, grades[name])

    def test_corpus_counts_and_state_zero_metadata(self):
        c = self.corpus['counts']
        self.assertEqual((263, 260, 3), (c['stateHeads'], c['positiveStateHeads'], c['globalStateHeads']))
        self.assertEqual(258, c['distinctPositiveStateIds'])
        self.assertEqual({'190': 2, '191': 2}, c['duplicatePositiveStateIds'])
        self.assertEqual((168, 92, 90, 88),
                         (c['explicitAnimHeads'], c['omittedAnimHeads'],
                          c['omittedSelectedDistinctIds'], c['omittedAnimRootLikeIds']))
        self.assertEqual([190, 191], c['omittedSuppressedDefinitionIds'])
        self.assertEqual([9901, 9902], c['omittedObjectBodyIds'])
        self.assertEqual(67, c['omittedWithChangeAnim'])
        self.assertEqual(23, c['omittedWithoutChangeAnim'])
        self.assertEqual(53, c['omittedWithAnimationClockTrigger'])
        self.assertEqual(sum(self.corpus['omittedCategories'].values()), c['omittedSelectedDistinctIds'])
        rows = {row['state']: row for row in self.corpus['omittedStateRows']}
        self.assertEqual('special-state-zero', rows[0]['category'])
        self.assertEqual('later-changeanim-controller', rows[5900]['category'])
        self.assertEqual({'modeVariable': 'var(10)', 'conditionEquals': 2,
                          'whenTrue': 1, 'whenFalse': 0},
                         rows[0]['changeAnimValues'][0])
        self.assertEqual(89, len(self.corpus['stateZero']['incomingTransitions']))
        self.assertEqual(87, len({e['fromState'] for e in self.corpus['stateZero']['incomingTransitions']}))
        self.assertEqual({'afterimage', 'changeanim', 'changestate', 'destroyself', 'turn', 'velset'},
                         set(self.corpus['stateZero']['controllerKinds']))

    def test_committed_artifacts_are_redacted(self):
        for path in (HERE / 'implicit_anim_reference_evidence.json',
                     HERE / 'implicit_anim_corpus_evidence.json'):
            text = path.read_text(encoding='utf-8')
            for needle in ('C:/', 'C:\\', 'Users/', 'Desktop'):
                self.assertNotIn(needle, text)
        corpus_text = (HERE / 'implicit_anim_corpus_evidence.json').read_text(encoding='utf-8')
        # Symbolic metadata only: no expression strings from the source.
        for needle in ('trigger1 =', 'Anim !=', 'var(10) = 2', 'ifelse('):
            self.assertNotIn(needle, corpus_text)


@unittest.skipUnless(os.environ.get('R19C_TERRY_ZIP'), 'authorized Terry ZIP not provided')
class RealArchiveTests(unittest.TestCase):
    def test_corpus_matches_committed_evidence(self):
        result = corpus.audit_archive(Path(os.environ['R19C_TERRY_ZIP']))
        committed = json.loads((HERE / 'implicit_anim_corpus_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(committed['counts'], result['counts'])
        self.assertEqual(committed['omittedCategories'], result['omittedCategories'])
        self.assertEqual(committed['stateZero']['incomingTransitions'],
                         result['stateZero']['incomingTransitions'])


@unittest.skipUnless(os.environ.get('R19C_REF_SOURCE') and os.environ.get('R19C_GO'),
                     'pinned reference source and Go toolchain not provided')
class ReferenceProbeTests(unittest.TestCase):
    def test_reference_probe_matches_committed_evidence(self):
        result = probe.run_probe(Path(os.environ['R19C_REF_SOURCE']), Path(os.environ['R19C_GO']))
        committed = json.loads((HERE / 'implicit_anim_reference_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(committed['sourceBlobSha1Verified'], result['sourceBlobSha1Verified'])
        self.assertEqual(committed['passed'], result['passed'])
        self.assertEqual(committed['gradeCounts'], result['gradeCounts'])
        self.assertTrue(all(a['ok'] for a in result['anchors']))
        self.assertEqual(0, result['failed'])


if __name__ == '__main__':
    unittest.main()
