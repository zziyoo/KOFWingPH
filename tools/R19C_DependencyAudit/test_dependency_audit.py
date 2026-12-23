"""Tests for the read-only dependency roadmap audit (no shared code modified)."""
from __future__ import annotations

import contextlib
import io
import json
import os
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import dependency_audit as audit  # noqa: E402

GROUPS_PATH = audit.ROOT / 'docs/r19c/hitdefattr-dependency-groups.json'


def synthetic_members():
    own = '''
[Statedef 5900]
type = S
[State 5900, VarSet]
type = VarSet
triggerall = !var(39) = 1
trigger1 = roundsexisted = 0
trigger1 = time = 0
trigger1 = Life = 1
trigger2 = p2name = "A"
trigger2 = enemy,authorname = "B"
trigger3 = p2name = "C"
trigger3 = enemy,authorname = "D"
var(39) = 1
[State 5900, go]
type = ChangeState
trigger1 = roundno = 1
value = 190
[Statedef 190]
type = S
anim = 0
[State 190, choose]
type = ChangeState
trigger1 = time = 1
trigger1 = var(0) = 0
value = 191
[State 190, alt]
type = ChangeState
trigger1 = time = 1
trigger1 = var(0) = 1
value = 192
[Statedef 191]
type = S
anim = 191
[State 191, end]
type = ChangeState
trigger1 = AnimElemTime(16) >= 4
value = 0
[Statedef 192]
type = S
anim = 192
[State 192, end]
type = ChangeState
trigger1 = 1
value = 0
[Statedef 181]
type = S
[State 181, win]
type = ChangeState
trigger1 = 1
value = 189
[Statedef 189]
type = S
anim = 9999
[Statedef -2]
type = S
[State -2, Life]
type = LifeSet
triggerall = numenemy = 1
trigger1 = var(39) = 1
value = 100
ignorehitpause = 1
[State -2, opponent]
type = VarSet
trigger1 = Enemy(0),var(39) >= 0
var(1) = 1
'''
    common = '''
[Statedef 190]
type = S
[State 190, generic]
type = ChangeState
trigger1 = Time = 0
value = 189
[Statedef 191]
type = S
[State 191, generic]
type = ChangeState
trigger1 = Time = 0
value = 0
'''
    cmd = '''
[Statedef -1]
type = S
[State -1, route]
type = ChangeState
trigger1 = 1
value = 5900
'''
    return {
        'own.def': b'[Info]\nPal.Defaults = 1\n[Files]\nCmd = own.cmd\nSt = own.cns\nStCommon = common.cns\n',
        'own.cns': own.encode('latin1'),
        'common.cns': common.encode('latin1'),
        'own.cmd': cmd.encode('latin1'),
    }


class SyntheticDependencyTests(unittest.TestCase):
    def test_opening_parameters_do_not_expose_nonliteral_identity_values(self):
        members=synthetic_members()
        members['own.cns']=members['own.cns'].replace(b'var(39) = 1\n[State 5900, go]',
            b'var(39) = ifelse(name="SyntheticPrivateValue",1,0)\nredirectid = ifelse(name="SyntheticPrivateRedirect",1,2)\n[State 5900, go]')
        result=audit.static_analysis(members,'own.def',{'counts':{}})
        serialized=json.dumps(result)
        self.assertNotIn('SyntheticPrivateValue',serialized)
        self.assertNotIn('SyntheticPrivateRedirect',serialized)
        self.assertEqual('dynamic',result['openingControllers'][0]['writes']['var(39)'])
        self.assertEqual('redirectid:dynamic',result['var39']['writes'][0]['scope'])

    def test_negative_duplicate_is_not_a_nonnegative_first_definition_proof(self):
        members=synthetic_members()
        members['common.cns']+=b'\n[Statedef -2]\n[State -2, other]\ntype=Null\ntrigger1=1\n'
        result=audit.static_analysis(members,'own.def',{'counts':{}})
        duplicate=result['duplicates']['-2']
        self.assertIsNone(duplicate['selected'])
        self.assertEqual([],duplicate['suppressed'])
        self.assertEqual('negative-state-precedence-unresolved',duplicate['rule'])

    def test_state_file_def_relative_paths_win(self):
        members={'nested/'+n:v for n,v in synthetic_members().items()}
        members['own.cns']=b'[Statedef 5900]\n[State 5900, decoy]\ntype=Null\ntrigger1=1\n'
        result=audit.static_analysis(members,'nested/own.def',{'counts':{}})
        self.assertEqual('nested/own.cns',result['openingControllers'][0]['member'])
        self.assertEqual('varset',result['openingControllers'][0]['type'])

    def test_grouped_conditions_retain_all_ast_operands(self):
        summary=audit.condition_summary({'entries':[('trigger1','var(39)=1 && time=0 && alive')]})
        self.assertEqual('complete',summary['status'])
        self.assertEqual({'var','time','alive'},set(summary['symbols']))

    def test_first_definition_wins_for_duplicate_190_and_191(self):
        result = audit.static_analysis(synthetic_members(), 'own.def', {'counts': {}})
        dups = result['duplicates']
        self.assertEqual({'190', '191'}, set(dups))
        for n, own_line in (('190', 17), ('191', 33)):
            self.assertEqual('own.cns', dups[n]['selected']['member'])
            self.assertEqual([{'member': 'common.cns', 'line': 2 if n == '190' else 8}],
                             dups[n]['suppressed'])
        self.assertEqual([191, 192], result['state190']['selectedOutgoingLiteralTargets'])
        self.assertTrue(result['state190']['reachableFrom5900'])
        self.assertEqual([0, 190, 191, 192, 5900], result['literalReachableFrom5900'])
        self.assertFalse(result['state189ReachableFrom5900'])
        self.assertEqual([181], result['predecessorsOf189'])

    def test_opening_4019_conditions_and_var39_dataflow(self):
        result = audit.static_analysis(synthetic_members(), 'own.def', {'counts': {}})
        opening = result['openingControllers']
        self.assertEqual(['varset', 'changestate'], [c['type'] for c in opening])
        go = next(c for c in opening if c['type'] == 'changestate')
        self.assertEqual(190, go['literalTarget'])
        var = next(c for c in opening if c['type'] == 'varset')
        self.assertEqual({'var(39)': '1'}, var['writes'])
        self.assertEqual({'trigger1': 3, 'trigger2': 2, 'trigger3': 2, 'triggerall': 1},
                         var['triggers']['groupCounts'])
        self.assertEqual(4, var['triggers']['stringLiterals'])
        self.assertIn('p2name', var['triggers']['symbols'])
        self.assertIn('authorname', var['triggers']['symbols'])
        flow = result['var39']
        self.assertEqual(1, len(flow['writes']))
        self.assertEqual(2, len(flow['localReads']))
        self.assertEqual(1, len(flow['globalConsumers']))
        consumer = flow['globalConsumers'][0]
        self.assertEqual((-2, 'lifeset', '1'), (consumer['state'], consumer['type'], consumer['ignorehitpause']))
        self.assertEqual({'trigger1': 1, 'triggerall': 1}, consumer['triggerGroups'])
        self.assertEqual(1, len(flow['redirectedReads']))
        self.assertEqual('varset', flow['redirectedReads'][0]['controller'])


    def test_line_4019_with_only_trigger1_zero_reports_no_fixed_conditions(self):
        lines = ['[Statedef 5900]', 'type = S'] + [''] * 4016 + [
            '[State 5900, VarSet]',
            'type = VarSet',
            'trigger1 = 0',
            'var(39) = 1',
            '[State 5900, go]',
            'type = ChangeState',
            'trigger1 = time = 0',
            'value = 190',
            '[Statedef 190]',
            'type = S',
        ]
        members = {
            'own.def': b'[Files]\nSt = own.cns\n',
            'own.cns': ('\n'.join(lines) + '\n').encode('latin1'),
        }
        result = audit.static_analysis(members, 'own.def', {'counts': {}})
        row = next(c for c in result['openingControllers'] if c['line'] == 4019)
        summary = row['conditionSummary']
        self.assertEqual({'trigger1': ['0']}, summary['groups'])
        self.assertEqual([], summary['symbols'])
        self.assertEqual([], summary['redirectTargets'])
        self.assertEqual(0, summary['stringLiterals'])
        self.assertEqual(0, summary['unknownNodes'])
        self.assertEqual(0, summary['parseErrors'])
        self.assertEqual('complete', summary['status'])
        rendered = json.dumps(summary, ensure_ascii=False).lower()
        for leaked in ('life', 'roundsexisted', 'p2name', 'authorname', 'time'):
            self.assertNotIn(leaked, rendered)
        findings = json.dumps(audit.build_static_opening_findings(result), ensure_ascii=False).lower()
        for leaked in ('roundsexisted', 'p2name', 'authorname'):
            self.assertNotIn(leaked, findings)

    def test_enemy_life_conjunction_keeps_local_var39_scope(self):
        own = '''
[Statedef 5900]
type = S
[State 5900, VarSet]
type = VarSet
trigger1 = enemy,life > 0 && var(39) = 1
var(39) = 1
'''
        members = {
            'own.def': b'[Files]\nSt = own.cns\n',
            'own.cns': own.encode('latin1'),
        }
        result = audit.static_analysis(members, 'own.def', {'counts': {}})
        flow = result['var39']
        self.assertEqual(1, len(flow['localReads']))
        self.assertEqual(0, len(flow['redirectedReads']))
        self.assertEqual([], flow['unknownReads'])
        self.assertEqual('trigger1', flow['localReads'][0]['field'])
        row = next(c for c in result['openingControllers'] if c['type'] == 'varset')
        summary = row['conditionSummary']
        self.assertEqual(['enemy'], summary['redirectTargets'])
        rendered = summary['groups']['trigger1'][0]
        self.assertIn('redirect[enemy](life)', rendered)
        self.assertIn('var(39)', rendered)
        self.assertNotIn('redirect[enemy](var(39))', rendered)

    def test_unsupported_or_unparseable_rules_are_marked_unknown(self):
        own = '''
[Statedef 5900]
type = S
[State 5900, VarSet]
type = VarSet
trigger1 = var(39) = @
var(39) = 1
'''
        members = {
            'own.def': b'[Files]\nSt = own.cns\n',
            'own.cns': own.encode('latin1'),
        }
        result = audit.static_analysis(members, 'own.def', {'counts': {}})
        row = next(c for c in result['openingControllers'] if c['type'] == 'varset')
        summary = row['conditionSummary']
        self.assertEqual('partial-unknown', summary['status'])
        self.assertEqual(1, summary['parseErrors'])
        self.assertEqual({'trigger1': ['<parse-error>']}, summary['groups'])
        self.assertIn('unknown', json.dumps(audit.build_static_opening_findings(result)).lower())
        flow = result['var39']
        self.assertEqual([], flow['localReads'])
        self.assertEqual([], flow['redirectedReads'])
        self.assertEqual(1, len(flow['unknownReads']))
        self.assertEqual('expression-parse-error', flow['unknownReads'][0]['reason'])


    def test_global_consumer_requires_ast_confirmed_local_var39_read(self):
        own = '''
[Statedef 5900]
type = S
[Statedef -2]
type = S
[State -2, RedirectedOnly]
type = LifeSet
trigger1 = Enemy(0),var(39) = 1
value = 100
[State -2, MixedConjunction]
type = LifeSet
trigger1 = enemy,life > 0 && var(39) = 1
value = 100
'''
        members = {
            'own.def': b'[Files]\nSt = own.cns\n',
            'own.cns': own.encode('latin1'),
        }
        result = audit.static_analysis(members, 'own.def', {'counts': {}})
        flow = result['var39']
        self.assertEqual(1, len(flow['localReads']))
        self.assertEqual(1, len(flow['redirectedReads']))
        self.assertEqual(1, len(flow['globalConsumers']))
        # Redirected-only trigger must not be counted as a local consumer, and the
        # controller line of the mixed conjunction is the only admitted one.
        consumer_lines = [c['line'] for c in flow['globalConsumers']]
        mixed_line = 10
        redirected_line = 6
        self.assertEqual([mixed_line], consumer_lines)
        self.assertNotIn(redirected_line, consumer_lines)

    def test_cli_without_archive_keeps_public_output_and_marks_opening_unavailable(self):
        result = audit.build_evidence(GROUPS_PATH, None)
        self.assertEqual(72, result['groupsDocument']['groupCount'])
        self.assertNotIn('unity', result)
        self.assertEqual('not-generated', result['staticOpeningFindings']['source'])
        self.assertFalse(result['staticOpeningFindings']['archiveProvided'])
        buffer = io.StringIO()
        with contextlib.redirect_stdout(buffer):
            code = audit.main(['--groups', str(GROUPS_PATH)])
        self.assertEqual(0, code)
        output = json.loads(buffer.getvalue())
        self.assertEqual(72, output['groups'])
        self.assertEqual(14, output['clusters'])
        self.assertIn('hitDefAttr', output)


class CommittedRoadmapEvidenceTests(unittest.TestCase):
    def setUp(self):
        self.doc = json.loads(GROUPS_PATH.read_text(encoding='utf-8'))
        self.evidence = json.loads((HERE / 'dependency_roadmap_evidence.json').read_text(encoding='utf-8'))

    def test_clusters_cover_every_group_exactly_once(self):
        ids = [g['id'] for g in self.doc['groups']]
        self.assertEqual(72, len(ids))
        clusters = self.evidence['clusters']
        assigned = [gid for c in clusters for gid in c['groupIds']]
        self.assertEqual(72, len(assigned))
        self.assertEqual(set(ids), set(assigned))
        self.assertEqual(72, self.evidence['clusterTotals']['groups'])
        self.assertEqual(1083, self.evidence['clusterTotals']['occurrences'])
        self.assertEqual(1083, sum(c['occurrences'] for c in clusters))
        by = {c['cluster']: c for c in clusters}
        self.assertEqual((1, 88), (by['state_header_anim']['groupCount'], by['state_header_anim']['positiveOwnerStateCount']))
        self.assertEqual((1, 54), (by['terminal_state0']['groupCount'], by['terminal_state0']['positiveOwnerStateCount']))
        self.assertEqual((1, 13), (by['palfx_palette']['groupCount'], by['palfx_palette']['positiveOwnerStateCount']))
        self.assertEqual('upstream-cascade', by['cascade']['classification'])
        self.assertEqual('explicitly-unsupported', by['explicitly_unsupported_or_invalid']['classification'])
        self.assertEqual('direct-source-semantics', by['direct_source_dedup']['classification'])
        self.assertIn('190/191', by['direct_source_dedup']['title'])
        self.assertEqual('pending-final-integration-review; not a new development task',
                         self.evidence['hitDefAttrStatus']['status'])

    def test_hitdefattr_status_is_pending_review_not_new_work(self):
        b = self.evidence['hitDefAttrStatus']
        self.assertEqual((5, 0), (b['parseIssueSitesBefore'], b['parseIssueSitesAfter']))
        self.assertEqual((73, 72), (b['diagnosticGroupsBefore'], b['diagnosticGroupsAfter']))
        self.assertEqual((255, 256), (b['conditionParsedUniqueStatesBefore'], b['conditionParsedUniqueStatesAfter']))
        self.assertEqual(0, self.evidence['groupsDocument']['counts']['parseIssueSites'])
        self.assertEqual(72, self.evidence['groupsDocument']['counts']['independentDiagnosticRootGroups'])
        self.assertEqual(256, self.evidence['groupsDocument']['counts']['conditionParsedUniqueStates'])
        self.assertNotIn('hitdefattr', {c['cluster'] for c in self.evidence['clusters']})

    def test_opening_190_4019_and_report_first_failures(self):
        u = self.evidence['unity']
        self.assertEqual(263, u['stateHeadsTotal'])
        self.assertEqual((260, 3), (u['positiveStateHeads'], u['globalStateHeads']))
        self.assertEqual(261, u['distinctStateIds'])
        self.assertEqual({'member': 'B1.5泰利（98版）/Terry.cns', 'line': 881},
                         u['duplicates']['190']['selected'])
        self.assertEqual([{'member': 'B1.5泰利（98版）/common_kof.cns', 'line': 1355}],
                         u['duplicates']['190']['suppressed'])
        self.assertEqual([191, 192, 193, 194, 195],
                         u['state190']['selectedOutgoingLiteralTargets'])
        self.assertTrue(u['state190']['reachableFrom5900'])
        self.assertFalse(u['state189ReachableFrom5900'])
        self.assertEqual([181, 182, 183, 184], u['predecessorsOf189'])
        self.assertIn(190, u['literalReachableFrom5900'])
        opening = {c['line']: c for c in u['openingControllers']}
        self.assertEqual(8, len(opening))
        self.assertEqual(190, opening[4038]['literalTarget'])
        v = opening[4019]
        self.assertEqual({'var(39)': '1'}, v['writes'])
        self.assertEqual({'triggerall': 1, 'trigger1': 3, 'trigger2': 2, 'trigger3': 2},
                         v['triggers']['groupCounts'])
        self.assertEqual(4, v['triggers']['stringLiterals'])
        self.assertEqual(['authorname', 'enemy', 'life', 'p2name', 'roundsexisted', 'time', 'var'],
                         v['triggers']['symbols'])
        flow = u['var39']
        self.assertEqual(1, len(flow['writes']))
        self.assertEqual(2, len(flow['localReads']))
        self.assertEqual(16, len(flow['redirectedReads']))
        consumer = flow['globalConsumers'][0]
        self.assertEqual((-2, 42, 'lifeset', '1'),
                         (consumer['state'], consumer['line'], consumer['type'], consumer['ignorehitpause']))
        self.assertTrue(consumer['writesLifeField'])

        ra = self.evidence['reportAnalysis']
        self.assertEqual(0, ra['parseIssueSites'])
        self.assertEqual((72, 1083, 0),
                         (ra['computedRootGroups'], ra['computedGapOccurrences'],
                          ra['computedUpstreamConsequences']))
        self.assertEqual((258, 201, 57, 180),
                         (ra['nonnegativeDistinctStates'], ra['statesWithFirstFailureGap'],
                          ra['statesWithoutGap'], ra['singleRootStates']))
        self.assertEqual(88, len(ra['onlyAnimOmittedRootStates']))
        self.assertEqual(54, len(ra['onlyShadowState0RootStates']))
        self.assertIn(5900, ra['onlyAnimOmittedRootStates'])
        self.assertEqual([['e46672ba54f568cf', 'adapter', "'anim'"]], ra['state5900Gaps'])
        self.assertEqual([['97ede4808ed7bdc3', 'statedef',
                            'ambiguous duplicate source state 190']], ra['state190Gaps'])
        self.assertEqual([['97ede4808ed7bdc3', 'statedef',
                            'ambiguous duplicate source state 191']], ra['state191Gaps'])

    def test_evidence_is_redacted(self):
        text = (HERE / 'dependency_roadmap_evidence.json').read_text(encoding='utf-8')
        for needle in ('C:/', 'Users/', 'Desktop'):
            self.assertNotIn(needle, text)
        self.assertFalse(self.evidence['runtimeAcceptancePerformed'])


@unittest.skipUnless(os.environ.get('R19C_TERRY_ZIP'), 'authorized Terry ZIP not provided')
class RealArchiveDependencyTests(unittest.TestCase):
    def test_static_real_analysis_matches_committed_evidence(self):
        result = audit.build_evidence(GROUPS_PATH, Path(os.environ['R19C_TERRY_ZIP']))
        committed = json.loads((HERE / 'dependency_roadmap_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(committed['unity'], result['unity'])


@unittest.skipUnless(os.environ.get('R19C_TERRY_ZIP') and os.environ.get('R19C_DEPENDENCY_POLICY')
                     and os.environ.get('R19C_DEPENDENCY_DOMAIN'),
                     'authorized archive, policy and domain not provided')
class RealCompileDependencyTests(unittest.TestCase):
    def test_compile_report_analysis_matches_committed_evidence(self):
        import subprocess
        head=subprocess.run(['git','rev-parse','HEAD'],cwd=audit.ROOT,capture_output=True,text=True)
        clean=subprocess.run(['git','diff','--quiet','HEAD','--','tools/MugenImporter'],
                             cwd=audit.ROOT,capture_output=True,text=True)
        if head.returncode or clean.returncode or not head.stdout.strip().startswith('aa8792bcbaa07bcc084b9b8e158353cd2332a04e'):
            self.skipTest('exact historical report comparison requires the original aa8792b importer checkout; use the audit CLI for a fresh current report')
        result = audit.build_evidence(GROUPS_PATH, Path(os.environ['R19C_TERRY_ZIP']),
                                      policy_path=Path(os.environ['R19C_DEPENDENCY_POLICY']),
                                      domain_path=Path(os.environ['R19C_DEPENDENCY_DOMAIN']))
        committed = json.loads((HERE / 'dependency_roadmap_evidence.json').read_text(encoding='utf-8'))
        self.assertEqual(committed['reportAnalysis'], result['reportAnalysis'])


if __name__ == '__main__':
    unittest.main()
