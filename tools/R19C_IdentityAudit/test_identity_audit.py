"""Tests for identity predicate reference probe, corpus audit and contract."""
from __future__ import annotations

import json
import os
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import identity_audit as audit  # noqa: E402
import identity_probe as probe  # noqa: E402


class HelperTests(unittest.TestCase):
    def test_expression_scope_and_string_counts(self):
        expression = 'enemy,authorname = "X" && p2name = "Y"'
        doc = audit.parse_expression(expression).document()
        identity, var_reads, strings = [], [], []
        audit.walk_expression(doc, None, identity, var_reads, strings)
        pairs = {(h['symbol'], h['scope']) for h in identity}
        self.assertIn(('authorname', 'enemy'), pairs)
        self.assertIn(('p2name', None), pairs)
        self.assertEqual(2, len(strings))
        self.assertEqual([], var_reads)

    def test_var_read_scope_follows_ast_not_prefix(self):
        expression = 'enemy,life > 0 && var(12) = 1'
        doc = audit.parse_expression(expression).document()
        identity, var_reads, strings = [], [], []
        audit.walk_expression(doc, None, identity, var_reads, strings)
        self.assertEqual([{'slot': 12, 'scope': None}], var_reads)
        expression2 = 'Enemy(1),var(12) = 1'
        doc2 = audit.parse_expression(expression2).document()
        identity2, var_reads2, strings2 = [], [], []
        audit.walk_expression(doc2, None, identity2, var_reads2, strings2)
        self.assertEqual([{'slot': 12, 'scope': 'enemy(1)'}], var_reads2)

    def test_generic_controller_analysis_does_not_hardcode_slot_state_or_line(self):
        ctl = {'member': 'x.cns', 'file': 'x.cns', 'line': 777, 'state': 888,
               'entries': [
                   ('type', 'VarSet'),
                   ('trigger1', 'p2name = "A" && enemy,authorname = "B"'),
                   ('var(12)', '1'),
               ]}
        row = audit.analyze_controller(ctl)
        self.assertEqual([12], [w['slot'] for w in row['varWrites']])
        self.assertEqual('varset', row['controller'])
        group = row['identityGroups'][0]
        self.assertIn(('p2name', None), group['identitySymbols'])
        self.assertIn(('authorname', 'enemy'), group['identitySymbols'])
        self.assertEqual(2, group['stringLiteralCount'])

    def test_dynamic_redirect_scope_does_not_emit_identity_text(self):
        ctl={'file':'own.cns','member':'own.cns','line':9,'state':718,
             'entries':[('type','VarSet'),('trigger1','p2name="X"'),('var(12)','1'),
                        ('redirectid','ifelse(name="SyntheticPrivateRedirect",1,2)')]}
        row=audit.analyze_controller(ctl)
        self.assertNotIn('SyntheticPrivateRedirect',json.dumps(row))
        self.assertEqual('redirectid:dynamic',row['varWrites'][0]['scope'])

    def test_noninteger_variable_index_does_not_abort_metadata_audit(self):
        doc=audit.parse_expression('var(1.5) = 0').document()
        row=audit.walk_expression(doc)
        self.assertEqual([],row['varReads'])

    def test_identity_contract_gates(self):
        valid = {
            'seat': 0, 'characterKey': 'hero', 'name': 'Alpha', 'author': 'Team A',
            'displayName': 'Alpha Display',
            'source': {'definitionSha256': 'abc'},
        }
        self.assertTrue(audit.validate_identity_table([valid])['ok'])
        self.assertFalse(audit.validate_identity_table([])['ok'])
        duplicate = [valid, dict(valid)]
        result = audit.validate_identity_table(duplicate)
        self.assertFalse(result['ok'])
        self.assertTrue(any('duplicate-seat-ambiguous' in e for e in result['errors']))
        no_name = dict(valid, name='')
        self.assertTrue(any('missing-name' in e for e in
                            audit.validate_identity_table([no_name])['errors']))
        no_author = dict(valid, author=None)
        self.assertTrue(audit.validate_identity_table([no_author])['ok'])
        required = audit.validate_identity_table([no_author], required_symbols={'authorname'})
        self.assertFalse(required['ok'])
        self.assertTrue(any('missing-author-for-predicate' in e for e in required['errors']))
        no_prov = dict(valid, source={})
        self.assertFalse(audit.validate_identity_table([no_prov])['ok'])
        bad_seat = dict(valid, seat=True)
        self.assertFalse(audit.validate_identity_table([bad_seat])['ok'])


class CommittedEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.ref = json.loads((HERE / 'identity_reference_evidence.json').read_text(encoding='utf-8'))
        cls.corpus = json.loads((HERE / 'identity_corpus_evidence.json').read_text(encoding='utf-8'))

    def test_probe_grades(self):
        ref = self.ref
        self.assertEqual(22, ref['passed'])
        self.assertEqual(0, ref['failed'])
        self.assertEqual({probe.NATIVE_GRADE: 6, probe.MODEL_GRADE: 16}, ref['gradeCounts'])
        self.assertTrue(all(a['ok'] for a in ref['anchors']))
        self.assertFalse(ref['fullEngineRun'])
        grades = {c['name']: c['evidenceGrade'] for c in ref['cases']}
        self.assertEqual(probe.NATIVE_GRADE, grades['native_string_eq_case_insensitive'])
        self.assertEqual(probe.NATIVE_GRADE, grades['native_undefined_vs_string_eq_false_ne_true'])
        self.assertEqual(probe.MODEL_GRADE, grades['model_two_seat_p2name_resolves_opponent_not_self'])
        self.assertEqual(probe.MODEL_GRADE, grades['model_p2name_relative_to_redirect_target'])

    def test_corpus_identity_and_slot_flow(self):
        counts = self.corpus['counts']
        self.assertEqual(85, counts['controllersWithIdentityTriggers'])
        self.assertEqual(192, counts['identitySiteCount'])
        self.assertEqual({'authorname': 78, 'name': 43, 'p2name': 67, 'p4name': 4},
                         counts['identitySymbolCounts'])
        self.assertEqual({'local': 79, 'redirected': 113}, counts['identityScopeCounts'])
        self.assertEqual(4, counts['candidateFlagControllers'])
        self.assertEqual([5, 36, 37, 39], counts['candidateSlots'])
        flows = {row['slot']: row for row in self.corpus['slotFlows']}
        flow = flows[39]
        self.assertEqual(1, len(flow['candidateWriters']))
        writer = flow['candidateWriters'][0]
        self.assertEqual(('common_kof.cns', 4019, 5900),
                         (writer['file'], writer['line'], writer['state']))
        self.assertEqual((2, 16, 1), (flow['localReadCount'], flow['redirectedReadCount'],
                                      flow['globalConsumerCount']))
        self.assertEqual({-2, 5900}, set(flow['localReadStates']))
        self.assertEqual({'enemy(0)': 8, 'enemy(1)': 8}, flow['redirectScopes'])
        consumer = flow['globalConsumers'][0]
        self.assertEqual((-2, 'lifeset', 'trigger1'), (consumer['state'], consumer['controller'],
                                                     consumer['field']))
        self.assertEqual({5, 36, 37, 39}, set(flows))

    def test_artifacts_are_redacted(self):
        for path in (HERE / 'identity_reference_evidence.json',
                     HERE / 'identity_corpus_evidence.json'):
            text = path.read_text(encoding='utf-8')
            for needle in ('C:/', 'C:\\', 'Users/', 'Desktop'):
                self.assertNotIn(needle, text)
        corpus_text = (HERE / 'identity_corpus_evidence.json').read_text(encoding='utf-8')
        for needle in ('Terry Bogard', 'ikaruga', 'trigger1 =', 'p2name = "', 'authorname = "'):
            self.assertNotIn(needle, corpus_text)


@unittest.skipUnless(os.environ.get('R19C_TERRY_ZIP'), 'authorized Terry ZIP not provided')
class RealArchiveTests(unittest.TestCase):
    def test_corpus_matches_committed_evidence(self):
        result = audit.audit_archive(Path(os.environ['R19C_TERRY_ZIP']))
        committed = json.loads((HERE / 'identity_corpus_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(committed['counts'], result['counts'])
        self.assertEqual(committed['slotFlows'], result['slotFlows'])
        self.assertEqual(committed['candidateFlagControllers'], result['candidateFlagControllers'])


@unittest.skipUnless(os.environ.get('R19C_REF_SOURCE') and os.environ.get('R19C_GO'),
                     'pinned reference source and Go toolchain not provided')
class ReferenceProbeTests(unittest.TestCase):
    def test_probe_matches_committed_evidence(self):
        result = probe.run_probe(Path(os.environ['R19C_REF_SOURCE']), Path(os.environ['R19C_GO']))
        committed = json.loads((HERE / 'identity_reference_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(committed['sourceBlobSha1Verified'], result['sourceBlobSha1Verified'])
        self.assertEqual(committed['passed'], result['passed'])
        self.assertEqual(committed['gradeCounts'], result['gradeCounts'])
        self.assertTrue(all(a['ok'] for a in result['anchors']))
        self.assertEqual(0, result['failed'])


if __name__ == '__main__':
    unittest.main()
