#!/usr/bin/env python3
"""Independent tests for the R19N helper 30000 CMD semantics audit.

Run from the repository root:
  python -B -m unittest tools.R19N_Helper30000CmdAudit.test_helper30000_cmd_audit -v

Static evidence tests always run.  When archive / pinned-source / Go inputs are
available through R19N_* or R19C_* environment variables, the tools are rerun
into a temporary directory and compared with the committed evidence JSON.
"""
from __future__ import annotations

import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT / 'tools' / 'R19N_Helper30000CmdAudit'
EVID = ROOT / 'docs' / 'r19n'


def load(name):
    return json.loads((EVID / name).read_text(encoding='utf-8'))


def env_any(*names):
    for name in names:
        value = os.environ.get(name)
        if value:
            return value
    return None


class CorpusEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.corpus = load('helper30000-cmd-corpus-evidence.json')

    def test_archive_and_cmd_totals(self):
        c = self.corpus
        self.assertEqual(c['evidenceGrade'], 'archive-metadata')
        self.assertEqual(c['archiveSha256'], '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698')
        self.assertEqual(c['def']['file'], 'Terry-KOF98.def')
        self.assertEqual(c['def']['mugenVersion'], '1.0')
        self.assertFalse(c['def']['ikemenVersionDeclared'])
        self.assertTrue(c['def']['compatModeApplied'])
        self.assertEqual(c['cmdFile']['file'], 'Terry.cmd')
        self.assertEqual(c['cmdFile']['sectionCount'], 327)
        self.assertEqual(c['cmdFile']['commandSectionCount'], 88)
        self.assertEqual(c['cmdFile']['uniqueNames'], 66)
        self.assertEqual(c['cmdFile']['duplicateNameGroups'], 4)
        self.assertEqual(c['cmdFile']['duplicateDefinitionCounts'], [11, 11, 2, 2])
        self.assertEqual(c['cmdFile']['referencedUniqueNames'], 13)
        self.assertEqual(c['cmdFile']['referencedDefinitions'], 33)
        self.assertEqual(c['cmdFile']['commandSectionDuplicateKeyLines'], 0)

    def test_remap_and_defaults(self):
        self.assertEqual(self.corpus['remap']['sectionLine'], 65)
        self.assertEqual(self.corpus['remap']['declared'],
                         {'x': 'x', 'y': 'y', 'z': 'z', 'a': 'a', 'b': 'b', 'c': 'c', 's': 's'})
        self.assertEqual(self.corpus['remap']['effectiveButtonMap'],
                         {'x': 'CK_x', 'y': 'CK_y', 'z': 'CK_z', 'a': 'CK_a', 'b': 'CK_b',
                          'c': 'CK_c', 's': 'CK_s', 'd': 'CK_d', 'w': 'CK_w', 'm': 'CK_m'})
        d = self.corpus['defaults']
        self.assertEqual(d['sectionLine'], 75)
        self.assertEqual(d['explicitFields'], ['command.time', 'command.buffer.time'])
        self.assertEqual((d['time'], d['stepTimeRaw'], d['stepTimeAfterFallback'], d['bufferTime']),
                         (15, -1, 15, 1))
        self.assertTrue(d['autoGreater'] and d['bufferHitpause'] and d['bufferPauseend'] and d['bufferShared'])

    def test_write_conditions_wiring(self):
        writes = self.corpus['writeConditions']
        self.assertEqual([(w['varWrite'], w['line'], w['branchCount'], w['commandOccurrences']) for w in writes],
                         [(-1, 2738, 12, 23), (1, 2754, 3, 13)])
        neg, pos = writes
        self.assertIsNone(neg['triggerAllGuard'])
        self.assertEqual([b['field'] for b in neg['branches']],
                         ['trigger%d' % i for i in range(1, 13)])
        for b in neg['branches'][:11]:
            self.assertEqual((b['logic'], b['commandRefs']), ('AND', [b['commandRefs'][0], 'cmd_02']))
            self.assertIsNone(b['roundStateGate'])
        self.assertEqual(neg['branches'][11]['logic'], 'single')
        self.assertEqual(neg['branches'][11]['commandRefs'], ['cmd_13'])
        self.assertEqual(neg['branches'][11]['roundStateGate'], [0, 1])
        self.assertIn('roundstate', neg['branches'][11]['redactedCondition'])
        self.assertEqual(pos['triggerAllGuard'], '((! var(59)) && (! root -> var(59)))')
        self.assertEqual([b['logic'] for b in pos['branches']], ['single', 'OR', 'OR'])
        self.assertEqual(pos['branches'][0]['commandRefs'], ['cmd_13'])
        self.assertEqual(pos['branches'][1]['commandRefs'],
                         ['cmd_02', 'cmd_09', 'cmd_10', 'cmd_11', 'cmd_12'])
        self.assertEqual(pos['branches'][2]['commandRefs'],
                         ['cmd_01', 'cmd_03', 'cmd_04', 'cmd_05', 'cmd_06', 'cmd_07', 'cmd_08'])

    def test_summary_counts(self):
        s = self.corpus['summary']
        self.assertEqual(s['writeControllers'], 2)
        self.assertEqual(s['commandOccurrences'], {'-1': 23, '1': 13, 'total': 36})
        self.assertEqual(s['uniqueReferencedNames'], 13)
        self.assertEqual(s['referencedDefinitions'], 33)
        self.assertEqual(s['sameNameMultiDefinitionReferencedNames'], 2)
        self.assertEqual(s['sameNameDefinitionCounts'], [11, 11])
        self.assertEqual(s['stepCountHistogram'], {'1': 33})
        self.assertEqual((s['multiStepDefinitions'], s['andSteps'], s['orSteps'], s['greaterSteps']),
                         (0, 0, 0, 0))
        self.assertEqual(s['flagCounts'], {'slash': 11, 'tilde': 0, 'dollar': 12, 'star': 0,
                                           'chargeRequired': 0})
        self.assertEqual(s['behaviorCounts'], {'press': 22, 'hold': 11})
        self.assertEqual((s['timeHistogram'], s['bufferTimeHistogram'], s['stepTimeHistogram']),
                         ({'1': 33}, {'1': 33}, {'1': 33}))
        self.assertEqual(s['bufferFlagValueCounts'],
                         {'bufferHitpause=true': 33, 'bufferPauseend=true': 33, 'bufferShared=true': 33})
        self.assertEqual(s['compatTransformsChangedDefinitions'], 0)
        self.assertEqual(s['parseErrors'], 0)

    def test_referenced_definitions_and_multivariants(self):
        cmds = self.corpus['referencedCommands']
        self.assertEqual([c['id'] for c in cmds], ['cmd_%02d' % i for i in range(1, 14)])
        by_id = {c['id']: c for c in cmds}
        self.assertEqual([by_id[i]['definitionCount'] for i in ('cmd_02', 'cmd_13')], [11, 11])
        for cid, c in by_id.items():
            if cid not in ('cmd_02', 'cmd_13'):
                self.assertEqual(c['definitionCount'], 1, cid)
            self.assertEqual(sum(d['stepCount'] for d in c['definitions']), len(c['definitions']))
            for d in c['definitions']:
                self.assertEqual(d['stepCount'], 1)
                self.assertEqual(d['loopOrder'], [0])
                self.assertEqual(d['parseErrors'], [])
                self.assertEqual(d['parameters']['time'], 1)
                self.assertEqual(d['parameters']['stepTime'], 1)
                self.assertEqual(d['parameters']['bufferTime'], 1)
                self.assertEqual(d['parameters']['explicitFields'], ['time'])
                self.assertTrue(d['parameters']['bufferHitpause'])
                self.assertTrue(d['parameters']['bufferPauseend'])
                self.assertTrue(d['parameters']['bufferShared'])
                self.assertEqual(d['compatibility']['modeApplied'], True)
                self.assertFalse(d['compatibility']['slashChanged'])
                self.assertFalse(d['compatibility']['bufferForcedToOne'])
                self.assertEqual(d['steps'][0]['logic'], 'single-key')
                self.assertEqual(len(d['steps'][0]['keys']), 1)
        # cmd_13 is the slash-hold group: 11 keys, 4 dollar directions, all hold.
        c13 = by_id['cmd_13']
        self.assertTrue(all(d['timingClass'] == 'hold_single_step' for d in c13['definitions']))
        self.assertTrue(all(d['compatibility']['holdOnlyAfterPropagation'] for d in c13['definitions']))
        c13_keys = [d['steps'][0]['keys'][0]['mappedKey'] for d in c13['definitions']]
        self.assertEqual(c13_keys, ['CK_a', 'CK_b', 'CK_c', 'CK_x', 'CK_y', 'CK_z',
                                    'CK_s', 'CK_F', 'CK_B', 'CK_U', 'CK_D'])
        self.assertEqual(sum(1 for d in c13['definitions'] for k in d['steps'][0]['keys']
                             if k['flags']['dollar']), 4)
        # cmd_02 is the un-slashed press group with the same 11 key variants.
        c02 = by_id['cmd_02']
        self.assertTrue(all(d['timingClass'] == 'press_single_step' for d in c02['definitions']))
        self.assertEqual([d['steps'][0]['keys'][0]['mappedKey'] for d in c02['definitions']], c13_keys)
        self.assertEqual(sum(1 for d in c02['definitions'] for k in d['steps'][0]['keys']
                             if k['flags']['dollar']), 4)
        # All referenced keys resolve to a documented physical/input mapping.
        for c in cmds:
            for d in c['definitions']:
                for k in d['steps'][0]['keys']:
                    mp = k['mapping']
                    self.assertIn('inputSlot', mp)
                    self.assertIn('bufferField', mp)
                    self.assertIn('components', mp)
        f_key = by_id['cmd_09']['definitions'][0]['steps'][0]['keys'][0]
        self.assertEqual(f_key['mappedKey'], 'CK_F')
        self.assertTrue(f_key['flags']['dollar'])
        self.assertEqual(f_key['mapping']['inputSlot'], 'buttons[3]')
        self.assertEqual(f_key['mapping']['bufferField'], 'Fb')
        self.assertEqual(f_key['mapping']['components'], ['CK_R'])

    def test_key_mapping_reference_and_no_leak(self):
        mapping = self.corpus['keyMappingReference']
        self.assertIn('runtime keyboard/joystick configuration', mapping['hardwareBinding'])
        self.assertEqual(mapping['keys']['CK_a'], {'inputSlot': 'buttons[4]', 'bufferField': 'ab',
                                                   'components': ['a'], 'physicalAlias': 'a'})
        self.assertEqual(mapping['keys']['CK_F']['bufferField'], 'Fb')
        text = (EVID / 'helper30000-cmd-corpus-evidence.json').read_text(encoding='utf-8')
        for needle in ('C' + ':/', 'C:' + chr(92), '/' + 'c/Users', 'Desktop' + '/', '323' + '60'):
            self.assertNotIn(needle, text)
        self.assertNotIn('"name"', text)
        self.assertNotIn('"commandString"', text)


class NativeEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.doc = load('helper30000-cmd-native-evidence.json')
        cls.n = cls.doc['native']
        cls.parse = {c['id']: c for c in cls.n['parseCases']}
        cls.compat = {c['id']: c for c in cls.n['compatCases']}
        cls.state = {c['id']: c for c in cls.n['stateCases']}
        cls.single = {c['id']: c for c in cls.n['singleCases']}
        cls.pause = {c['id']: c for c in cls.n['pauseCases']}
        cls.lists = {c['id']: c for c in cls.n['listCases']}

    def test_pins_and_anchors(self):
        self.assertEqual(self.doc['evidenceGrade'], 'native-function-measured')
        self.assertEqual(self.doc['pin'], '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0')
        self.assertEqual(self.doc['pinnedBlobs'], {
            'input.go': '68f7f0bed4d277ee790f0c017d225ee7e3309f39',
            'common.go': 'a741eab79603480e04b31b126971a21dcec71e7c',
            'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
            'compiler.go': 'd83faf938e32869c1da03ee37be7405e14140a58',
            'compiler_functions.go': '59d2e42218b59e916875348ceba8140f5f42ae17',
            'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
        })
        self.assertEqual(self.doc['anchorTotal'], 26)
        self.assertTrue(all(c['ok'] for c in self.doc['anchorChecks']))

    def test_parse_structure(self):
        def keys(case_id):
            return self.parse[case_id]['parsed']['steps'][0]['keys'][0]

        self.assertEqual(self.parse['single_press_a']['parsed']['stepCount'], 1)
        self.assertEqual(keys('single_press_a')['key'], 'CK_a')
        self.assertFalse(any(keys('single_press_a')[f] for f in ('slash', 'tilde', 'dollar', 'star')))
        self.assertTrue(keys('dollar_direction_F')['dollar'])
        self.assertEqual(keys('dollar_direction_F')['key'], 'CK_F')
        self.assertTrue(keys('slash_hold_a')['slash'])
        self.assertTrue(keys('release_a')['tilde'])
        self.assertEqual(keys('charge_release_a')['chargeTime'], 5)
        self.assertEqual(self.parse['dir_to_button_same_tick']['parsed']['loopOrder'], [0, 1])
        self.assertEqual(self.parse['multi_step_buttons']['parsed']['loopOrder'], [1, 0])
        self.assertEqual(self.parse['greater_step']['parsed']['steps'][1]['greater'], True)
        ag = self.parse['autogreater_repeated_direction']['parsed']
        self.assertEqual(ag['stepCount'], 3)
        self.assertEqual([s['greater'] for s in ag['steps']], [False, True, True])
        self.assertEqual([s['keys'][0]['tilde'] for s in ag['steps']], [False, True, False])
        self.assertEqual(self.parse['no_autogreater_repeated_direction']['parsed']['stepCount'], 2)
        self.assertIn('Cannot use both', self.parse['invalid_plus_and_or']['error'])
        self.assertIn('Empty command step', self.parse['invalid_empty_second_step']['error'])

    def test_compat_transforms(self):
        and_case = self.compat['compat_slash_and_step_buftime5']
        self.assertEqual([k['slash'] for k in and_case['before']['steps'][0]['keys']], [True, False])
        self.assertEqual([k['slash'] for k in and_case['after']['steps'][0]['keys']], [True, True])
        self.assertEqual((and_case['before']['maxbuftime'], and_case['after']['maxbuftime']), (5, 1))
        or_case = self.compat['compat_slash_or_step_buftime5']
        self.assertEqual([k['slash'] for k in or_case['after']['steps'][0]['keys']], [True, False])
        self.assertEqual(or_case['after']['maxbuftime'], 5)
        self.assertEqual(or_case['logCount'], 0)
        hold_case = self.compat['compat_hold_only_a_buftime5']
        self.assertEqual((hold_case['before']['maxbuftime'], hold_case['after']['maxbuftime']), (5, 1))
        single_case = self.compat['compat_single_a_buftime5']
        self.assertEqual(single_case['after']['maxbuftime'], 5)
        archive_case = self.compat['compat_archive_slash_F_buftime1']
        self.assertEqual(archive_case['after']['maxbuftime'], 1)
        self.assertFalse(archive_case['after']['steps'][0]['keys'][0]['dollar'])

    def test_state_counters(self):
        press = [t['state'] for t in self.state['state_press_a']['ticks']]
        self.assertEqual(press, [1, 2, -1, -2, 1])
        slash = [t['state'] for t in self.state['state_slash_a']['ticks']]
        self.assertEqual(slash, [1, 2, 3, -1, -2])
        dollar = [t['state'] for t in self.state['state_dollar_F']['ticks']]
        self.assertEqual(dollar, [1, 2, 1, 2, 0, 1])
        self.assertEqual([t['held'] for t in self.state['state_dollar_F']['ticks']],
                         ['F', 'F', 'F,B', 'F,B', '', 'F'])
        charge = [(t['state'], t['stateCharge']) for t in self.state['state_charge_release_5a']['ticks']]
        self.assertEqual(charge[4], (-5, 4))
        self.assertEqual(charge[5], (1, 5))
        self.assertEqual(charge[6], (0, -1))

    def assert_timeline(self, case, complete, buftime):
        self.assertEqual([int(t['cmd']['completeframe']) for t in case['ticks']], complete)
        self.assertEqual([t['cmd']['curbuftime'] for t in case['ticks']], buftime)

    def test_single_step_clocks(self):
        self.assert_timeline(self.single['single_press_time1_buf1'], [1, 0, 0, 1], [1, 0, 0, 1])
        self.assert_timeline(self.single['single_press_time15_buf1'], [1, 0, 0], [1, 0, 0])
        self.assert_timeline(self.single['single_press_time1_buf3'], [1, 0, 0, 0, 0, 1], [3, 2, 1, 0, 0, 3])
        self.assert_timeline(self.single['slash_hold_a_buf1'], [1, 1, 1, 0, 1], [1, 1, 1, 0, 1])
        self.assert_timeline(self.single['release_tilde_a'], [0, 0, 1, 0], [0, 0, 1, 0])
        self.assertTrue(all(t['cmd']['completeframe'] == 0
                            for t in self.single['charge_release_5a_pass']['ticks'][:5]))
        self.assertEqual(self.single['charge_release_5a_pass']['ticks'][5]['cmd']['completeframe'], 1)
        self.assertTrue(all(t['cmd']['completeframe'] == 0
                            for t in self.single['charge_release_5a_short']['ticks']))

    def test_multi_step_and_helper_ai(self):
        self.assert_timeline(self.single['dir_to_button_F_a_same_tick'], [1, 0], [1, 0])
        self.assert_timeline(self.single['buttons_a_b_same_tick'], [0, 0, 0, 1], [0, 0, 0, 1])
        # '>' native quirk: step-0 F press is an unallowed recent key for step 1, so F,>a fails.
        self.assert_timeline(self.single['greater_F_then_a_clean'], [0, 0, 0], [0, 0, 0])
        self.assert_timeline(self.single['greater_F_then_a_plus_b_extra'], [0, 0, 0], [0, 0, 0])
        self.assertEqual(self.single['helper_ai_no_slash_a']['ticks'][0]['cmd']['completeframe'], 0)
        self.assertEqual(self.single['helper_ai_with_slash_a']['ticks'][0]['cmd']['completeframe'], 1)
        self.assertEqual(self.single['ai_root_no_slash_a']['ticks'][0]['cmd']['completeframe'], 1)

    def test_pause_clock_semantics(self):
        self.assert_timeline(self.pause['hitpause_buffered_with_extra'], [1, 0, 0, 0, 0], [2, 2, 2, 1, 0])
        self.assert_timeline(self.pause['hitpause_buffer_disabled'], [1, 0, 0], [1, 0, 0])
        self.assert_timeline(self.pause['pauseend_buffered_with_extra'], [1, 0, 0, 0], [2, 2, 1, 0])
        self.assert_timeline(self.pause['pauseend_buffer_disabled'], [1, 0, 0], [1, 0, 0])
        self.assert_timeline(self.pause['winmugen_extra_frame_plus_hitpause'], [1, 0, 0, 0, 0], [3, 3, 2, 1, 0])

    def test_multi_step_window_sweeps(self):
        expected = {
            'F_a_time2_step2': list(range(0, 2)),
            'F_a_time10_step2': list(range(0, 2)),
            'F_a_time5_step5': list(range(0, 5)),
            'F_a_time10_step10': list(range(0, 10)),
            'F_a_time3_step10': list(range(0, 3)),
        }
        observed = {}
        for name, rows in self.n['windowSweeps'].items():
            observed[name] = [r['gapNeutralTicks'] for r in rows if r['secondTick']['completeframe']]
        self.assertEqual(observed, expected)

    def test_same_name_variants_and_shared(self):
        shared_true = self.lists['shared_true_variant_cleared']['ticks']
        self.assertEqual([t['groupState'] for t in shared_true], [False, True, False, False])
        self.assertEqual(shared_true[1]['variants'][1]['completed'], [])
        self.assertEqual(shared_true[2]['variants'][1]['completed'], [])
        shared_false = self.lists['shared_false_variant_kept']['ticks']
        self.assertEqual(shared_false[1]['variants'][1]['completed'], [0])
        self.assertEqual(shared_false[2]['groupState'], True)
        self.assertEqual(shared_false[2]['variants'][1]['curbuftime'], 1)
        self.assertEqual([t['groupState'] for t in self.lists['same_name_or_variants']['ticks']],
                         [True, False, True])


class ModelEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.model = load('helper30000-cmd-model-evidence.json')
        cls.corpus = load('helper30000-cmd-corpus-evidence.json')
        cls.native = load('helper30000-cmd-native-evidence.json')

    def test_model_grade_and_crosschecks(self):
        self.assertEqual(self.model['evidenceGrade'], 'static-source-anchor-plus-model')
        self.assertEqual(self.model['nativeEvidenceGrade'], 'native-function-measured')
        self.assertEqual(self.model['nativeAnchorTotal'], 26)
        self.assertTrue(all(self.model['crossChecks'].values()))
        self.assertTrue(all(c['ok'] for c in self.model['windowFormulaChecks']))
        self.assertEqual(self.model['archiveStructure'], {
            'referencedNames': 13, 'referencedDefinitions': 33, 'allSingleStep': True,
            'sameNameMultiDefinitionRefs': ['cmd_02', 'cmd_13'],
            'pressDefinitions': 22, 'holdDefinitions': 11, 'dollarDefinitions': 12,
        })

    def test_replay_outcomes(self):
        outcomes = {s['id']: s for s in self.model['scenarios']}
        self.assertEqual([s['finalVar59'] for s in self.model['scenarios']],
                         [-1, -1, 1, -1, 0, -1, -1])
        fresh = outcomes['fresh_press_a_round0_negative_preempts_positive']
        self.assertEqual(fresh['ticks'][0]['activeCommandRefs'], ['cmd_01', 'cmd_02', 'cmd_13'])
        self.assertTrue(fresh['ticks'][0]['negativeFires'])
        self.assertTrue(fresh['ticks'][0]['positiveMatchIgnoringGuard'])
        self.assertFalse(fresh['ticks'][0]['positiveGuardOk'])
        self.assertEqual(fresh['ticks'][0]['var59After'], -1)
        r2 = outcomes['fresh_press_a_round2_still_negative_via_ungated_pair']
        self.assertTrue(r2['ticks'][0]['negativeFires'])
        self.assertFalse(r2['ticks'][1]['negativeFires'])
        self.assertEqual(r2['finalVar59'], -1)
        pre = outcomes['preheld_slash_a_round2_reaches_positive_branch1']
        self.assertEqual(pre['ticks'][0]['activeCommandRefs'], ['cmd_13'])
        self.assertTrue(pre['ticks'][0]['positiveFires'])
        self.assertEqual(pre['ticks'][0]['var59After'], 1)
        self.assertEqual(pre['ticks'][1]['var59After'], 1)
        pre0 = outcomes['preheld_slash_a_round0_negative_branch12']
        self.assertTrue(pre0['ticks'][0]['negativeFires'])
        self.assertEqual(pre0['finalVar59'], -1)
        blocked = outcomes['preheld_slash_a_round2_root_var_truthy_blocks_positive']
        self.assertFalse(blocked['ticks'][0]['positiveGuardOk'])
        self.assertEqual(blocked['finalVar59'], 0)
        dollar = outcomes['dollar_F_conflict_tick_retriggers_pair_round2']
        self.assertIn('cmd_09', dollar['ticks'][2]['activeCommandRefs'])
        self.assertTrue(dollar['ticks'][2]['negativeFires'])
        self.assertEqual(dollar['finalVar59'], -1)

    def test_measured_rules_match_native_ticks(self):
        rules = self.model['measuredNativeRules']
        self.assertEqual(rules['hitpauseBuffered']['ticks'][0]['curbuftime'], 2)
        self.assertEqual(rules['hitpauseDisabled']['ticks'][0]['curbuftime'], 1)
        self.assertEqual(rules['slashHold']['ticks'][1]['curbuftime'], 1)
        self.assertEqual(rules['dollarDirectionState']['ticks'][2]['state'], 1)
        self.assertEqual(rules['windowSweeps']['F_a_time10_step10']['acceptedNeutralGaps'],
                         list(range(0, 10)))
        # Every referenced native case id appears in the native evidence document.
        native_ids = set()
        for group in ('parseCases', 'compatCases', 'stateCases', 'singleCases', 'pauseCases', 'listCases'):
            native_ids.update(c['id'] for c in self.native['native'][group])
        for rule in rules.values():
            for key in ('nativeCase',):
                if key in rule:
                    self.assertIn(rule[key], native_ids)
            for case_id in rule.get('nativeCases', []):
                self.assertIn(case_id, native_ids)

    def test_redaction_and_no_local_paths(self):
        for name in ('helper30000-cmd-corpus-evidence.json',
                     'helper30000-cmd-native-evidence.json',
                     'helper30000-cmd-model-evidence.json'):
            text = (EVID / name).read_text(encoding='utf-8')
            for needle in ('C' + ':/', 'C:' + chr(92), '/' + 'c/Users', 'Desktop' + '/', '323' + '60'):
                self.assertNotIn(needle, text, f'{name} contains local path fragment')
            json.loads(text)


class ReproductionTests(unittest.TestCase):
    """Re-run tools when authorized inputs are present; otherwise skip cleanly."""

    def _python(self, *args):
        return subprocess.run([sys.executable, '-B', *args], cwd=ROOT, capture_output=True,
                              text=True, timeout=300, check=True)

    def test_model_reproduces_from_committed_evidence(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / 'model.json'
            self._python('tools/R19N_Helper30000CmdAudit/helper30000_cmd_model.py',
                         '--corpus', 'docs/r19n/helper30000-cmd-corpus-evidence.json',
                         '--native', 'docs/r19n/helper30000-cmd-native-evidence.json',
                         '--out', str(out))
            self.assertEqual(json.loads(out.read_text(encoding='utf-8')), load('helper30000-cmd-model-evidence.json'))

    def test_corpus_reproduces_when_archive_available(self):
        archive = env_any('R19N_ARCHIVE', 'R19C_TERRY_ZIP')
        if not archive:
            self.skipTest('no archive env (R19N_ARCHIVE / R19C_TERRY_ZIP)')
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / 'corpus.json'
            self._python('tools/R19N_Helper30000CmdAudit/helper30000_cmd_audit.py',
                         '--archive', archive, '--out', str(out))
            self.assertEqual(json.loads(out.read_text(encoding='utf-8')), load('helper30000-cmd-corpus-evidence.json'))

    def test_native_probe_reproduces_when_source_and_go_available(self):
        source = env_any('R19N_REF_SOURCE', 'R19C_REF_SOURCE')
        go = env_any('R19N_GO', 'R19C_GO')
        if not source or not go:
            self.skipTest('no pinned source/go env (R19N_REF_SOURCE/R19N_GO or R19C_*)')
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / 'native.json'
            self._python('tools/R19N_Helper30000CmdAudit/helper30000_cmd_probe.py',
                         '--source', source, '--go', go, '--out', str(out))
            self.assertEqual(json.loads(out.read_text(encoding='utf-8')), load('helper30000-cmd-native-evidence.json'))


if __name__ == '__main__':
    unittest.main()
