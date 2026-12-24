"""Tests for the R19C-L State 0 Turn condition/timing audit."""
from __future__ import annotations

import json
import os
import sys
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(HERE))
import state0_turn_audit as audit  # noqa: E402
import turn_reference_probe as probe  # noqa: E402

REF_EVIDENCE = HERE / 'turn_reference_evidence.json'
CORPUS_EVIDENCE = HERE / 'state0_turn_corpus_evidence.json'
FIXTURES = HERE / 'fixtures'


def _ref():
    return json.loads(REF_EVIDENCE.read_text(encoding='utf-8'))


def _corpus():
    return json.loads(CORPUS_EVIDENCE.read_text(encoding='utf-8'))


def _native_row(data, case_id, row_id):
    case = next(c for c in data['nativeCases'] if c['id'] == case_id)
    if case_id == 'set_facing_and_turn_controller':
        for block in case['rows']:
            for row in block['rows']:
                if row['id'] == row_id:
                    return row
        raise KeyError(row_id)
    return next(r for r in case['rows'] if r['id'] == row_id)


def _timing(data, case_id):
    return next(t for t in data['timingCases'] if t['id'] == case_id)


class ReferenceProbeTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = _ref()

    def test_evidence_grades_and_anchors(self):
        self.assertEqual('native-function-measured',
                         self.data['evidenceGrades']['nativeCases'])
        self.assertEqual('static-source-anchor-plus-model',
                         self.data['evidenceGrades']['timingModel'])
        self.assertEqual('not-run', self.data['evidenceGrades']['fullEngineRun'])
        self.assertFalse(self.data['fullEngineRun']['performed'])
        self.assertEqual(26, len(self.data['sourceAnchors']))
        self.assertTrue(all(c['ok'] for c in self.data['sourceAnchors']))
        for case in self.data['nativeCases']:
            self.assertEqual('native-function-measured', case['evidenceGrade'])
        for case in self.data['timingCases']:
            self.assertEqual('static-source-anchor-plus-model', case['evidenceGrade'])

    def test_ctrl_truth_table_native(self):
        rows = _native_row(self.data, 'ctrl_trigger_truth_table', None) if False else None
        case = next(c for c in self.data['nativeCases'] if c['id'] == 'ctrl_trigger_truth_table')
        self.assertEqual(16, len(case['rows']))
        for row in case['rows']:
            f = row['flags']
            expected = f['scfCtrl'] and not f['standby'] and not f['dizzy'] and not f['guardbreak']
            self.assertEqual(expected, row['result'], f)

    def test_p2dist_x_native_values_and_lt(self):
        expectations = {
            'missing_p2': (True, 0, 0, False),
            'front_100': (False, 100, 100, False),
            'behind_100_facing_left': (False, -100, -100, True),
            'same_x_zero': (False, 0, 0, False),
            'sub_epsilon_snaps_zero': (False, 0, 0, False),
            'localscl_self2': (False, 50, 50, False),
            'old_version_truncates_positive': (False, 100, 100, False),
            'old_version_truncates_negative': (False, -100, -100, True),
            'new_version_keeps_fraction': (False, 100.9, 100, False),
        }
        for rid, (undef, tof, toi, ltz) in expectations.items():
            row = _native_row(self.data, 'p2dist_x_values_and_lt_zero', rid)
            self.assertEqual(undef, row['isUndefined'], rid)
            self.assertAlmostEqual(tof, row['toF'], places=3, msg=rid)
            self.assertEqual(toi, row['toI'], rid)
            self.assertEqual(ltz, row['ltZero'], rid)

    def test_should_face_p2_native_matrix(self):
        expected = {
            'behind_facing_plus': True, 'ahead_facing_plus': False,
            'behind_facing_minus': True, 'front_facing_minus': False,
            'same_x_no_z': False, 'same_x_z_tiebreak_true': True,
            'same_x_z_tiebreak_false': False,
            'same_x_center_z_pos_tiebreak_true': True,
            'missing_p2_no_backup': False, 'missing_p2_backup_behind': True,
            'missing_p2_backup_ahead': False,
            'p2_noturntarget_with_backup_behind': False,
            'missing_p2_backup_noturntarget': False,
        }
        for rid, value in expected.items():
            row = _native_row(self.data, 'should_face_p2_matrix', rid)
            self.assertEqual(value, row['result'], rid)

    def test_auto_turn_native_matrix(self):
        stand = _native_row(self.data, 'auto_turn_guard_and_effect_matrix', 'stand_flips_and_anim5')
        self.assertEqual(-1, stand['facing'])
        self.assertEqual(5, stand['animNo'])
        self.assertEqual([5], stand['animCalls'])
        self.assertEqual(-5, stand['velX'])
        crouch = _native_row(self.data, 'auto_turn_guard_and_effect_matrix', 'crouch_flips_and_anim6')
        self.assertEqual(6, crouch['animNo'])
        air = _native_row(self.data, 'auto_turn_guard_and_effect_matrix', 'air_flips_without_anim_change')
        self.assertEqual(0, air['animNo'])
        self.assertEqual(-1, air['facing'])
        self.assertFalse(air.get('animCalls'))
        already = _native_row(self.data, 'auto_turn_guard_and_effect_matrix', 'anim_already_5_no_repeat_change')
        self.assertEqual(5, already['animNo'])
        self.assertFalse(already.get('animCalls'))
        self.assertEqual(-1, already['facing'])
        for blocked in ('helper_blocked', 'noautoturn_flag_blocked', 'stage_autoturn_false_blocked',
                        'noturntarget_blocked', 'p2_ahead_blocked'):
            row = _native_row(self.data, 'auto_turn_guard_and_effect_matrix', blocked)
            self.assertEqual(1, row['facing'], blocked)
            self.assertEqual(0, row['animNo'], blocked)
            self.assertEqual(5, row['velX'], blocked)
        backup = _native_row(self.data, 'auto_turn_guard_and_effect_matrix', 'missing_p2_backup_behind_flips')
        self.assertEqual(-1, backup['facing'])
        self.assertEqual([5], backup['animCalls'])

    def test_set_facing_and_turn_run_native(self):
        flip = _native_row(self.data, 'set_facing_and_turn_controller', 'flip_positive_to_negative')
        self.assertEqual((-1, -5), (flip['facing'], flip['velX']))
        same = _native_row(self.data, 'set_facing_and_turn_controller', 'same_sign_noop')
        self.assertEqual((1, 5), (same['facing'], same['velX']))
        zero = _native_row(self.data, 'set_facing_and_turn_controller', 'zero_arg_noop')
        self.assertEqual((1, 5), (zero['facing'], zero['velX']))
        turn = _native_row(self.data, 'set_facing_and_turn_controller', 'explicit_turn_twice')
        self.assertEqual(-1, turn['afterFirst']['facing'])
        self.assertEqual(-5, turn['afterFirst']['velX'])
        self.assertEqual(1, turn['afterSecond']['facing'])
        self.assertEqual(5, turn['afterSecond']['velX'])

    def test_team_mode_model(self):
        rows = self.data['teamModeModel']['rows']
        self.assertEqual(['single', 'simul', 'turns', 'tag'], [r['name'] for r in rows])
        self.assertEqual([True, False, True, False], [r['allowedByState0Turn'] for r in rows])
        self.assertEqual('single', self.data['teamModeModel']['teamsideMinusOneTreatedAs'])

    def test_timing_order_scenarios(self):
        cases = {t['id']: t for t in self.data['timingCases']}
        self.assertEqual(23, len(cases))
        self.assertEqual([('commandUpdate.autoTurn', 1)],
                         [(x['stage'], x['tick']) for x in cases['fight_ctrl_true_autoturn_behind']['flipStages']])
        self.assertEqual(5, cases['fight_ctrl_true_autoturn_behind']['finalAnimNo'])
        explicit = cases['fight_ctrl_false_explicit_turn']
        self.assertEqual([('actionRun.State0Turn', 1)],
                         [(x['stage'], x['tick']) for x in explicit['flipStages']])
        self.assertEqual(0, explicit['finalAnimNo'])
        for no_flip in ('fight_ctrl_false_var59_off', 'fight_teammode_simul_blocks_explicit',
                        'fight_teammode_tag_blocks_explicit', 'same_x_no_z_no_turn',
                        'same_x_z_tiebreak_no_raw_ctrl', 'missing_p2_no_backup',
                        'missing_p2_backup_behind_ctrl_false'):
            self.assertEqual([], cases[no_flip]['flipStages'], no_flip)
            self.assertEqual(1, cases[no_flip]['finalFacing'], no_flip)
        for flip_id in ('fight_teammode_turns_allows_explicit',
                        'fight_teamside_minus1_single_fallback',
                        'fight_noturntarget_blocks_autoturn_but_explicit_fires',
                        'post_round_stage_autoturn_off_explicit_turn',
                        'side_swap_explicit_turn_three_ticks',
                        'change_state_ex_ikemenver_blocks_autoturn_explicit_fallback',
                        'change_state_ex_nofacep2_blocks_only_autoturn'):
            self.assertEqual(1, len(cases[flip_id]['flipStages']), flip_id)
            self.assertEqual('actionRun.State0Turn', cases[flip_id]['flipStages'][0]['stage'], flip_id)

    def test_timing_autoturn_paths_and_same_x_missing_p2(self):
        cases = {t['id']: t for t in self.data['timingCases']}
        post = cases['post_round_autoturn_without_ctrl']
        self.assertEqual('commandUpdate.autoTurn', post['flipStages'][0]['stage'])
        self.assertEqual(5, post['finalAnimNo'])
        dizzy = cases['fight_raw_ctrl_true_dizzy_autoturn_then_ctrl_false']
        self.assertEqual([('commandUpdate.autoTurn', 1)],
                         [(x['stage'], x['tick']) for x in dizzy['flipStages']])
        ztie = cases['same_x_z_tiebreak_enabled_ctrl_true']
        self.assertEqual([('commandUpdate.autoTurn', 1)],
                         [(x['stage'], x['tick']) for x in ztie['flipStages']])
        backup = cases['missing_p2_backup_behind_ctrl_true']
        self.assertEqual([('commandUpdate.autoTurn', 1)],
                         [(x['stage'], x['tick']) for x in backup['flipStages']])
        for tick in backup['ticks']:
            state_turn = next(s for s in tick['stages'] if s['stage'] == 'actionRun.State0Turn')
            self.assertEqual('undefined', state_turn['condition']['p2DistX'])
            self.assertFalse(state_turn['fired'])

    def test_fight_entry_and_change_state_ex_order(self):
        cases = {t['id']: t for t in self.data['timingCases']}
        entry = cases['fight_entry_from_intro_ctrl_granted']
        entry_stage = entry['ticks'][0]['stages'][0]
        self.assertEqual('stepRoundState.fightEntry', entry_stage['stage'])
        self.assertFalse(entry_stage['changeStateExAutoTurnGuard']['minusLeZero'])
        self.assertFalse(entry_stage['changeStateExAutoTurn']['triggered'])
        self.assertEqual('commandUpdate.autoTurn', entry['flipStages'][0]['stage'])
        change = cases['change_state_ex_ctrl0_autoturn_first']
        self.assertEqual([('changeStateEx.autoTurn', 0)],
                         [(x['stage'], x['tick']) for x in change['flipStages']])
        self.assertEqual(5, change['finalAnimNo'])
        omitted = cases['change_state_ex_keeps_ctrl_when_omitted']
        self.assertEqual('changeStateEx.autoTurn', omitted['flipStages'][0]['stage'])
        blocked = cases['change_state_ex_ikemenver_blocks_autoturn_explicit_fallback']
        self.assertEqual('actionRun.State0Turn', blocked['flipStages'][0]['stage'])
        self.assertEqual(0, blocked['finalAnimNo'])

    def test_probe_replay_matches_committed(self):
        source = os.environ.get('R19C_REF_SOURCE')
        go = os.environ.get('R19C_GO')
        if not source or not go:
            self.skipTest('R19C_REF_SOURCE and R19C_GO not provided')
        replayed = probe.run_probe(Path(source), Path(go), FIXTURES / 'timing_cases.json')
        self.assertEqual(self.data, replayed)


class CorpusAuditTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.data = _corpus()

    def test_state0_turn_gate_metadata(self):
        z = self.data['stateZero']
        self.assertEqual([{'file': 'common_kof.cns', 'line': 30}], z['definitions'])
        self.assertEqual({'type': 'S', 'physics': 'S', 'sprpriority': '0'}, z['headerFields'])
        self.assertEqual('omitted', z['headerAnim'])
        self.assertEqual('omitted', z['headerCtrl'])
        self.assertEqual(6, z['controllerCount'])
        self.assertEqual({'afterimage': 1, 'changeanim': 1, 'changestate': 1,
                          'destroyself': 1, 'turn': 1, 'velset': 1}, z['controllerKinds'])
        turn = z['turn']
        self.assertEqual(61, turn['line'])
        self.assertEqual(3, len(turn['triggerLogic']['trigger1']))
        sig = turn['conditionSignature']
        for part in ('var(59) = 1', 'ctrl = 0', 'teammode = single', 'teammode = turns',
                     'p2dist x < 0'):
            self.assertIn(part, sig)
        deps = turn['dependencies']
        self.assertEqual(['< 0'], deps['p2distXComparisons'])
        self.assertEqual(['single', 'turns'], deps['teamModeValues'])
        self.assertTrue(deps['ctrl'] and deps['p2distX'] and deps['teamMode'] and deps['var59'])

    def test_all_turn_controllers_grouped(self):
        tc = self.data['turnControllers']
        self.assertEqual(29, tc['count'])
        self.assertEqual(14, len(tc['groups']))
        self.assertEqual(29, sum(g['count'] for g in tc['groups']))
        by_states = {tuple(g['states']): g for g in tc['groups']}
        self.assertIn(tuple(range(30, 40)), by_states)
        self.assertEqual(10, by_states[tuple(range(30, 40))]['count'])
        self.assertIn((21, 22, 7600, 99999), by_states)
        self.assertIn((120, 130, 131), by_states)
        self.assertIn((700, 710), by_states)
        self.assertIn((0,), by_states)
        self.assertIn((53,), by_states)
        self.assertIn((40,), by_states)
        self.assertIn((30100,), by_states)
        self.assertIn((30250,), by_states)
        self.assertIn((9900,), by_states)
        self.assertIn((820,), by_states)
        self.assertIn((5201,), by_states)
        self.assertIn((5210,), by_states)
        self.assertIn((5608,), by_states)
        for item in tc['items']:
            self.assertEqual(0, item['parseErrorCount'], item['state'])
        state120 = next(i for i in tc['items'] if i['state'] == 120)
        self.assertIn('statetype = S', state120['conditionSignature'])
        self.assertIn('statetype = C', state120['conditionSignature'])
        state30100 = next(i for i in tc['items'] if i['state'] == 30100)
        self.assertIn('enemynear(var(1))', state30100['conditionSignature'])
        self.assertTrue(state30100['dependencies']['var1EnemyIndex'])
        state40 = next(i for i in tc['items'] if i['state'] == 40)
        self.assertTrue(state40['dependencies']['triggerVarAssignments'])

    def test_cross_mode_variables(self):
        mv = self.data['modeVariables']
        v59 = mv['var(59)']
        self.assertEqual(341, v59['readOccurrences'])
        self.assertEqual(3, v59['writeSiteCount'])
        writes = v59['writeSites']
        self.assertEqual({(w['file'], w['state'], w['line']) for w in writes},
                         {('Terry.cns', 30000, 2738), ('Terry.cns', 30000, 2754),
                          ('Terry.cmd', -1, 1950)})
        literal_vals = {w['rhs'].get('value') for w in writes if w['rhs']['kind'] == 'literal'}
        self.assertEqual({-1, 1}, literal_vals)
        self.assertIn("helper(30000),var(59)",
                      next(w['rhs']['redacted'] for w in writes if w['file'] == 'Terry.cmd'))
        for st in (0, 120, 130, 131):
            self.assertIn(st, v59['readStates'])
            turn = next(i for i in self.data['turnControllers']['items'] if i['state'] == st)
            self.assertTrue(turn['dependencies']['var59'])
        self.assertEqual(21, mv['var(16)']['writeSiteCount'])
        self.assertEqual(44, mv['var(16)']['readOccurrences'])
        self.assertEqual(3, mv['var(22)']['writeSiteCount'])
        self.assertEqual(2, mv['sysvar(3)']['writeSiteCount'])
        self.assertEqual(5, mv['sysvar(3)']['readOccurrences'])
        self.assertGreaterEqual(mv['var(1)']['writeSiteCount'], 18)
        self.assertEqual(7, mv['var(10)']['writeSiteCount'])
        for item in self.data['turnControllers']['items']:
            for read in item['varReads']:
                self.assertFalse(read['fn'] == 'var' and read['slot'] == 10)

    def test_state5900_resets_and_team_mode_usage(self):
        resets = self.data['state5900Resets']
        self.assertEqual(2, len(resets))
        self.assertEqual(['int', 'float'], [r['kind'] for r in resets])
        for r in resets:
            self.assertEqual((5900, 4000, 4005)[0], r['state'])
            self.assertEqual('default(0)', r['first'])
            self.assertEqual('default(59)', r['last'])
            self.assertEqual('(((roundsexisted = 0)))', r['conditionSignature'])
        self.assertEqual(34, self.data['teamModeControllers']['count'])
        self.assertEqual([0, 120, 130, 131],
                         self.data['teamModeControllers']['turnControllerStates'])
        ids = [i['id'] for i in self.data['missingPublicInterfaces']]
        self.assertEqual(len(ids), len(set(ids)))
        self.assertGreaterEqual(len(ids), 9)
        for need in ('trigger-expression-evaluator', 'ctrl-query-two-levels',
                     'p2dist-x-query', 'team-mode-query', 'auto-turn-policy-hooks',
                     'explicit-turn-controller'):
            self.assertIn(need, ids)

    def test_fixture_is_original_and_same_gate_shape(self):
        text = (FIXTURES / 'state0_turn_fixture.cns').read_text(encoding='utf-8')
        self.assertIn('R19C-L original synthetic State 0 Turn fixture', text)
        self.assertIn('var(20) = 1 && ctrl = 0', text)
        self.assertIn('teammode = single || teammode = turns', text)
        self.assertIn('p2dist x < 0', text)
        for forbidden in ('Terry', 'terry.zip', 'B1.5', '32360'):
            self.assertNotIn(forbidden, text)
        cases = json.loads((FIXTURES / 'timing_cases.json').read_text(encoding='utf-8'))
        self.assertEqual(23, len(cases))
        self.assertEqual(len(cases), len({c['id'] for c in cases}))

    def test_committed_artifacts_redacted(self):
        for path in (REF_EVIDENCE, CORPUS_EVIDENCE):
            text = path.read_text(encoding='utf-8')
            for needle in ('C:' + '/Users', 'C:\\' + 'Users', '/c/' + 'Users',
                           'Desk' + 'top/NewKOF', '323' + '60',
                           'local-' + 'mugen', 'terry.' + 'zip', 'B1.5'):
                self.assertNotIn(needle, text, f'{path.name} contains forbidden marker')

    def test_live_audit_matches_committed(self):
        archive = os.environ.get('R19C_TERRY_ZIP')
        if not archive:
            self.skipTest('R19C_TERRY_ZIP not provided')
        self.assertEqual(self.data, audit.audit(Path(archive)))


if __name__ == '__main__':
    unittest.main()
