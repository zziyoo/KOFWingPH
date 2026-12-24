#!/usr/bin/env python3
"""Regression tests for the read-only helper 30000 audit."""
from __future__ import annotations

import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOL_DIR = ROOT / 'tools' / 'R19M_Helper30000Audit'
EVID_DIR = ROOT / 'docs' / 'r19m'
sys.path.insert(0, str(TOOL_DIR))
import helper30000_timing as timing  # noqa: E402


def load(name):
    return json.loads((EVID_DIR / name).read_text(encoding='utf-8'))


def scenario(data, sid):
    return next(s for s in data['scenarios'] if s['id'] == sid)


def events(tick, name=None):
    return [e for e in tick['events'] if name is None or e['event'] == name]


class CommittedEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.corpus = load('helper30000-corpus-evidence.json')
        cls.graph = load('helper30000-dependency-graph.json')
        cls.native = load('helper-native-evidence.json')
        cls.timing = load('helper-timing-scenarios.json')

    def test_corpus_summary_exact_counts(self):
        self.assertEqual({
            'controllers': 2824, 'helperControllers': 51,
            'helper30000CreationSites': 1, 'state30000DefinitionSites': 1,
            'var59WriteSites': 3, 'var59ReadOccurrences': 341,
            'var59ReadFieldSites': 340, 'parseErrors': 0,
        }, {k: self.corpus['summary'][k] for k in (
            'controllers', 'helperControllers', 'helper30000CreationSites',
            'state30000DefinitionSites', 'var59WriteSites',
            'var59ReadOccurrences', 'var59ReadFieldSites', 'parseErrors')})

    def test_creation_controller_metadata_and_gate(self):
        site = self.corpus['creation']['sites'][0]
        self.assertEqual((-1, 'Terry.cmd', 1843, 'helper'),
                         (site['state'], site['file'], site['line'], site['controller']))
        self.assertEqual({
            'type': 'Helper', 'helpertype': 'Normal', 'stateno': '30000',
            'id': '30000', 'pos': '9999,9999', 'keyctrl': '1',
            'pausemovetime': '2147483647', 'supermovetime': '2147483647',
            'name': '<redacted>',
        }, site['fields'])
        ts = site['triggerSummary']
        self.assertIsNone(ts['triggerAll'])
        self.assertEqual(1, ts['branchCount'])
        self.assertEqual('((! numhelper(30000)) && (! var(59)))', ts['condition'])
        self.assertEqual(2, ts['branches'][0]['exprCount'])
        self.assertTrue(self.corpus['creation']['syncAfterCreationSameState'])
        self.assertLess(self.corpus['creation']['sites'][0]['line'],
                        next(w['line'] for w in self.corpus['var59']['writes']
                             if w['kind'] == 'root_sync_from_helper'))

    def test_state30000_definition_and_controller_order(self):
        self.assertEqual({'movetype': 'A', 'ctrl': '0', 'anim': '0'},
                         self.corpus['state30000']['entryFields'])
        controllers = [c['controller'] for c in self.corpus['state30000']['controllersInOrder']]
        self.assertEqual(['selfstate', 'assertspecial', 'hitby', 'attackdist',
                          'varset', 'varset', 'destroyself'], controllers)
        self.assertEqual([2717, 2722, 2727, 2733, 2738, 2754, 2762],
                         [c['line'] for c in self.corpus['state30000']['controllersInOrder']])

    def test_var59_write_sites(self):
        writes = self.corpus['var59']['writes']
        self.assertEqual(3, len(writes))
        minus = next(w for w in writes if w['literal'] == -1)
        plus = next(w for w in writes if w['literal'] == 1)
        sync = next(w for w in writes if w['kind'] == 'root_sync_from_helper')
        self.assertEqual(('helper_local_literal', 30000, 2738),
                         (minus['kind'], minus['state'], minus['line']))
        self.assertEqual(12, minus['triggerSummary']['branchCount'])
        self.assertEqual([2] * 11 + [1],
                         [b['commandMentions'] for b in minus['triggerSummary']['branches']])
        self.assertEqual(23, sum(b['stringLiteralCount'] for b in minus['triggerSummary']['branches']))
        self.assertIn('roundstate', minus['triggerSummary']['branches'][11]['symbols'])
        self.assertIsNone(minus['triggerSummary']['triggerAll'])

        self.assertEqual(('helper_local_literal', 30000, 2754),
                         (plus['kind'], plus['state'], plus['line']))
        self.assertEqual('((! var(59)) && (! root -> var(59)))',
                         plus['triggerSummary']['triggerAll'])
        self.assertEqual(3, plus['triggerSummary']['branchCount'])
        self.assertEqual([1, 5, 7],
                         [b['commandMentions'] for b in plus['triggerSummary']['branches']])
        self.assertEqual(13, sum(b['stringLiteralCount'] for b in plus['triggerSummary']['branches']))

        self.assertEqual((-1, 'Terry.cmd', 1950, '1', 'helper(30000) -> var(59)', 'root_sync_from_helper'),
                         (sync['state'], sync['file'], sync['line'],
                          sync['ignorehitpause'], sync['rhsSummary'], sync['kind']))
        self.assertEqual(1, sync['triggerSummary']['branchCount'])
        self.assertIn('helper(30000)', sync['triggerSummary']['condition'])
        self.assertIn('numhelper(30000)', sync['triggerSummary']['condition'])

    def test_var59_read_scopes_and_predicates(self):
        reads = self.corpus['var59']['reads']
        self.assertEqual({'helper(30000)': 2, 'local': 305, 'root': 34},
                         reads['scopeCounts'])
        self.assertEqual(30, reads['stateCount'])
        self.assertEqual({'helper(30000)': {'occurrences': 2, 'controllerSites': 1},
                          'numhelper(30000)': {'occurrences': 2, 'controllerSites': 2},
                          'ishelper(30000)': {'occurrences': 1, 'controllerSites': 1}},
                         {k: self.corpus['summary']['predicateCallSites'][k]
                          for k in ('helper(30000)', 'numhelper(30000)', 'ishelper(30000)')})
        guard = self.corpus['var59']['guardsInStateMinus1'][0]
        self.assertEqual((-1, 'Terry.cmd', 1922, 'changestate'),
                         (guard['state'], guard['file'], guard['line'], guard['controller']))
        self.assertEqual('(ishelper(30000) && (stateno != 30000))',
                         guard['triggerSummary']['condition'])

    def test_round_and_pause_metadata(self):
        rl = self.corpus['roundLifecycle']
        self.assertFalse(rl['defHasIntPersistIndex'])
        self.assertEqual(2, len(rl['state5900VarRangeSets']))
        for reset in rl['state5900VarRangeSets']:
            self.assertEqual([0, 59], reset['effectiveRange'])
            self.assertEqual('((roundsexisted = 0))', reset['triggerSummary']['condition'])
        self.assertEqual({'pausemovetime': 2147483647, 'supermovetime': 2147483647},
                         rl['helper30000ControllerFields'])

    def test_graph_nodes_edges_and_non_edges(self):
        node_ids = {n['id'] for n in self.graph['nodes']}
        for nid in ('helper_30000_birth', 'numhelper_30000', 'helper_lookup_30000',
                    'helper_slot_pool', 'command_buffer_helper', 'helper_var59',
                    'root_var59', 'root_sync_minus1', 'destroy_self', 'pause_gate'):
            self.assertIn(nid, node_ids)
        edges = {(e['from'], e['to'], e['relation']) for e in self.graph['edges']}
        self.assertIn(('helper_var59', 'root_sync_minus1', 'reads'), edges)
        self.assertIn(('root_sync_minus1', 'root_var59', 'writes'), edges)
        self.assertIn(('command_buffer_helper', 'helper_var59', 'writes'), edges)
        self.assertIn(('root_var59', 'destroy_self', 'gates'), edges)
        self.assertIn(('destroy_self', 'numhelper_30000', 'excludes'), edges)
        self.assertIn(('pause_gate', 'root_state_minus1_clock', 'skips_when_root_pauseBool'), edges)
        self.assertFalse(any(e['from'] == 'helper_var59' and e['to'] == 'root_var59'
                             and e['relation'] == 'writes' for e in self.graph['edges']))
        self.assertTrue(self.graph['nonEdges'])

    def test_native_evidence_anchor_and_semantics(self):
        self.assertEqual('native-function-measured', self.native['evidenceGrades']['nativeCases'])
        self.assertEqual((31, 31), (self.native['anchorPassed'], self.native['anchorTotal']))
        self.assertTrue(all(c['ok'] for c in self.native['anchorChecks']))
        r = self.native['nativeCases']['results']
        self.assertEqual(0, r['numhelper_missing'])
        self.assertTrue(r['helper_trigger_missing_nil'])
        self.assertEqual(2, r['numhelper_30000_live_count'])
        self.assertEqual(3, r['numhelper_0_live_count'])
        self.assertEqual(11, r['helper_trigger_first_id'])
        self.assertEqual(12, r['helper_trigger_second_id'])
        self.assertEqual(12, r['helper_trigger_after_A_destroy_first_id'])
        self.assertEqual(1, r['numhelper_after_A_destroy_count'])
        self.assertEqual([2, 1], r['run_order_helperA_before_idle_root'])
        self.assertEqual([5, 2, 3, 1, 4, 6], r['run_order_priority_table'])
        self.assertTrue(r['newhelper_reused_pointer_is_slot1'])
        self.assertEqual(1, r['newhelper_reused_slot'])
        self.assertEqual(4, r['newhelper_slot_count_unchanged'])
        self.assertEqual(0, r['newhelper_var_reset_by_init'])
        self.assertEqual(1, r['newhelper_prepare_called'])
        self.assertEqual([False, False, False, True], r['newhelper_keyctrl_default'])
        self.assertTrue(r['newhelper_helpermax_refused_nil'])
        self.assertEqual(2, r['newhelper_appended_slot'])
        self.assertTrue(r['newhelper_appended_creation_last'])

    def test_fixture_and_model_self_consistency(self):
        self.assertEqual(13, len(self.timing['scenarios']))
        self.assertEqual(10, self.timing['fixtureChecksPassed'])
        self.assertEqual(10, self.timing['fixtureChecksTotal'])
        self.assertTrue(all(c['ok'] for c in self.timing['fixtureChecks']))

    def test_scenario_baseline_and_order(self):
        d = self.timing
        s = scenario(d, 'baseline_minus1_root_idle')
        self.assertEqual(['helper_created', 'helper_command_ignored_cmd_nil'],
                         [e['event'] for e in s['ticks'][0]['events']][-2:])
        self.assertEqual([], [e for e in s['ticks'][0]['events']
                              if e['event'] == 'helper_write_var59'])
        self.assertEqual((-1, -1), (s['ticks'][1]['root_var59'],
                                    s['ticks'][1]['state0_observed_var59']))
        self.assertEqual(['helper_write_var59', 'root_sync_write'],
                         [e['event'] for e in s['ticks'][1]['events']])
        self.assertEqual(['helper_destroy_self'],
                         [e['event'] for e in s['ticks'][2]['events']])
        self.assertEqual(-1, s['finalRootVar59'])

        s = scenario(d, 'baseline_plus1_root_idle')
        self.assertEqual((1, 1), (s['ticks'][1]['root_var59'],
                                  s['ticks'][1]['state0_observed_var59']))
        self.assertEqual(['helper_write_var59', 'root_sync_write'],
                         [e['event'] for e in s['ticks'][1]['events']])
        self.assertEqual(1, s['finalRootVar59'])
        self.assertEqual(['helper_destroy_self'],
                         [e['event'] for e in s['ticks'][2]['events']])

        s = scenario(d, 'plus1_root_attacking_sync_delayed')
        self.assertEqual(['root', 'h100'], s['ticks'][1]['run_order'])
        self.assertEqual((0, 0), (s['ticks'][1]['root_var59'],
                                  s['ticks'][1]['state0_observed_var59']))
        self.assertEqual(['helper_write_var59'],
                         [e['event'] for e in s['ticks'][1]['events']])
        self.assertEqual((1, 1), (s['ticks'][2]['root_var59'],
                                  s['ticks'][2]['state0_observed_var59']))
        self.assertEqual(['root_sync_write', 'helper_destroy_self'],
                         [e['event'] for e in s['ticks'][2]['events']])

        s = scenario(d, 'creation_tick_command_ignored')
        self.assertTrue(any(e['event'] == 'helper_command_ignored_cmd_nil'
                            for e in s['ticks'][0]['events']))
        for tick in s['ticks']:
            self.assertFalse(any(e['event'] == 'helper_write_var59' for e in tick['events']))
        self.assertEqual((0, 1), (s['finalRootVar59'], s['finalActiveHelperCount']))

    def test_scenario_missing_and_multi_helpers(self):
        d = self.timing
        s = scenario(d, 'missing_helper_root_zero')
        self.assertEqual(0, s['finalActiveHelperCount'])
        for tick in s['ticks']:
            self.assertEqual((0, 0), (tick['root_var59'], tick['state0_observed_var59']))
            self.assertIsNone(tick['first_helper_id'])
        s = scenario(d, 'missing_helper_root_plus1_stale')
        self.assertEqual(0, s['finalActiveHelperCount'])
        for tick in s['ticks']:
            self.assertEqual((1, 1), (tick['root_var59'], tick['state0_observed_var59']))
            self.assertEqual([], [e for e in tick['events'] if e['event'] == 'helper_created'])

        s = scenario(d, 'two_helpers_oldest_zero_blocks_newer')
        self.assertEqual(2, s['finalActiveHelperCount'])
        for tick in s['ticks']:
            self.assertEqual(0, tick['root_var59'])
            self.assertEqual(100, tick['first_helper_id'])
            self.assertFalse(any(e['event'] in ('root_sync_write', 'helper_destroy_self')
                                 for e in tick['events']))
        s = scenario(d, 'two_helpers_oldest_plus1_destroys_both')
        self.assertEqual(1, s['ticks'][0]['root_var59'])
        self.assertEqual(['root_sync_write'], [e['event'] for e in s['ticks'][0]['events']])
        self.assertEqual(['helper_destroy_self', 'helper_destroy_self'],
                         [e['event'] for e in s['ticks'][1]['events']])
        self.assertEqual(0, s['finalActiveHelperCount'])

    def test_scenario_side_and_pause(self):
        d = self.timing
        s = scenario(d, 'side_teamside_facing_change_link_survives')
        self.assertEqual(0, s['ticks'][0]['helpers'][0]['teamside_at_birth'])
        self.assertEqual(1, s['ticks'][1]['root_teamside'])
        self.assertEqual(-1, s['ticks'][1]['root_facing'])
        self.assertEqual(['root_teamside_changed', 'root_position_facing_swapped',
                          'helper_write_var59', 'root_sync_write'],
                         [e['event'] for e in s['ticks'][1]['events']])
        self.assertEqual(0, s['ticks'][1]['helpers'][0]['teamside_at_birth'])
        self.assertEqual(1, s['finalRootVar59'])

        for sid in ('pause_root_frozen_helper_writes_sync_after',
                    'superpause_root_frozen_helper_writes_sync_after'):
            s = scenario(d, sid)
            self.assertEqual((0, None), (s['ticks'][1]['root_var59'],
                                         s['ticks'][1]['state0_observed_var59']))
            self.assertTrue(s['ticks'][1]['root_paused'])
            self.assertEqual(['helper_write_var59', 'root_paused_skip_state_minus1_and_state0'],
                             [e['event'] for e in s['ticks'][1]['events']])
            self.assertEqual(0, s['ticks'][2]['root_var59'])
            self.assertEqual((1, 1), (s['ticks'][3]['root_var59'],
                                      s['ticks'][3]['state0_observed_var59']))
            self.assertEqual(['root_sync_write'], [e['event'] for e in s['ticks'][3]['events']])
            self.assertEqual(['helper_destroy_self'], [e['event'] for e in s['ticks'][4]['events']])
            self.assertEqual(0, s['finalActiveHelperCount'])

        s = scenario(d, 'hitpause_sync_runs_creation_skipped')
        self.assertTrue(s['ticks'][1]['root_hitpause'])
        self.assertEqual((1, None), (s['ticks'][1]['root_var59'],
                                     s['ticks'][1]['state0_observed_var59']))
        self.assertIn('helper_write_var59', [e['event'] for e in s['ticks'][1]['events']])
        self.assertIn('root_sync_write', [e['event'] for e in s['ticks'][1]['events']])
        self.assertIn('root_hitpause_state0_skipped', [e['event'] for e in s['ticks'][1]['events']])
        self.assertEqual(1, s['finalRootVar59'])

        s = scenario(d, 'pause_blocks_creation_until_resume')
        self.assertEqual(0, len(s['ticks'][0]['helpers']))
        self.assertTrue(s['ticks'][0]['root_paused'])
        self.assertEqual(['helper_created', 'helper_command_ignored_cmd_nil'],
                         [e['event'] for e in s['ticks'][1]['events']])
        self.assertEqual(['helper_write_var59', 'root_sync_write'],
                         [e['event'] for e in s['ticks'][2]['events']])
        self.assertEqual(1, s['finalRootVar59'])

    def test_desensitized_outputs(self):
        files = list((TOOL_DIR / 'fixtures').glob('*')) + list(EVID_DIR.glob('*')) + [
            TOOL_DIR / 'helper30000_audit.py',
            TOOL_DIR / 'helper30000_probe.py',
            TOOL_DIR / 'helper30000_timing.py',
            ROOT / 'docs' / 'R19M_HELPER30000_AUDIT.md',
        ]
        needles = ('C' + ':/', 'C:' + chr(92), '/' + 'c/' + 'Users', 'Desktop' + '/')
        for path in files:
            if path.is_dir():
                continue
            text = path.read_text(encoding='utf-8')
            for needle in needles:
                self.assertNotIn(needle, text, f'{path.name} contains local path marker {needle!r}')
        for name in ('m_fixture.cns', 'm_fixture.cmd', 'm_fixture.def'):
            text = (TOOL_DIR / 'fixtures' / name).read_text(encoding='utf-8')
            self.assertTrue(all(ord(ch) < 128 for ch in text), name)


class ReproducibilityTests(unittest.TestCase):
    def test_timing_model_reproduces_committed_output(self):
        committed = load('helper-timing-scenarios.json')
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / 'timing.json'
            subprocess.run([
                sys.executable, '-B', str(TOOL_DIR / 'helper30000_timing.py'),
                '--scenarios', str(TOOL_DIR / 'fixtures' / 'scenarios.json'),
                '--fixture-dir', str(TOOL_DIR / 'fixtures'), '--out', str(out),
            ], check=True, capture_output=True)
            self.assertEqual(committed, json.loads(out.read_text(encoding='utf-8')))

    def test_pinned_native_probe_reproduces_committed_evidence(self):
        source = os.environ.get('R19C_REF_SOURCE') or os.environ.get('R19M_REF_SOURCE')
        go = os.environ.get('R19C_GO') or os.environ.get('R19M_GO')
        if not source or not (Path(source) / 'src').is_dir() and not (Path(source) / 'char.go').is_file():
            self.skipTest('pinned reference source cache not provided')
        if not go or not Path(go).exists():
            # Allow PATH-resolved go when explicitly available.
            if not go:
                go = 'go'
            else:
                self.skipTest('go executable not provided')
        committed = load('helper-native-evidence.json')
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / 'native.json'
            proc = subprocess.run([
                sys.executable, '-B', str(TOOL_DIR / 'helper30000_probe.py'),
                '--source', source, '--go', str(go), '--out', str(out),
            ], capture_output=True, text=True)
            if proc.returncode != 0:
                self.fail(proc.stderr[-1500:])
            got = json.loads(out.read_text(encoding='utf-8'))
            self.assertEqual(committed['anchorChecks'], got['anchorChecks'])
            self.assertEqual(committed['nativeCases'], got['nativeCases'])

    def test_archive_audit_reproduces_committed_evidence(self):
        archive = os.environ.get('R19C_TERRY_ZIP') or os.environ.get('R19M_ARCHIVE')
        if not archive or not Path(archive).is_file():
            self.skipTest('authorized archive not provided')
        committed = load('helper30000-corpus-evidence.json')
        committed_graph = load('helper30000-dependency-graph.json')
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / 'corpus.json'
            graph = Path(tmp) / 'graph.json'
            proc = subprocess.run([
                sys.executable, '-B', str(TOOL_DIR / 'helper30000_audit.py'),
                '--archive', archive, '--out', str(out), '--graph-out', str(graph),
            ], capture_output=True, text=True)
            if proc.returncode != 0:
                self.fail(proc.stderr[-1500:])
            self.assertEqual(committed, json.loads(out.read_text(encoding='utf-8')))
            self.assertEqual(committed_graph, json.loads(graph.read_text(encoding='utf-8')))


if __name__ == '__main__':
    unittest.main()
