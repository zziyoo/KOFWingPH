"""Boundary tests for Clone Zero HitDef trigger-group verification and section ownership.

All counterexamples below are synthetic (not copied from private CNS blocks).
"""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import audit_hitdefs  # noqa: E402
import build_clone_zero as builder  # noqa: E402


def make_action(times):
    return {'action': 901, 'frames': [{'time': t, 'group': 1, 'index': i} for i, t in enumerate(times)]}


def make_state(fields, section='State 901, strike'):
    return {
        'section': 'Statedef 901',
        'line': 1,
        'header': {'anim': '901'},
        'controllers': [{
            'section': section,
            'line': 10,
            'fields': [{'key': k, 'value': v, 'line': 11 + i} for i, (k, v) in enumerate(
                [('type', 'HitDef'), ('ID', '901')] + fields)],
        }],
    }


class VerifiedHitDefTriggerTests(unittest.TestCase):
    def test_same_group_time_zero_accepted(self):
        result = builder.verified_hitdef(
            make_state([('trigger1', '!var(9)'), ('trigger1', 'Time = 0')]),
            make_action([2, 3]), time_zero=True)
        self.assertEqual(result['id'], 901)
        self.assertTrue(result['requiresVar9Clear'])
        self.assertEqual(result['tick'], 0)
        self.assertEqual(result['triggerLines'], [13, 14])

    def test_triggerall_plus_group_is_still_conjunction(self):
        result = builder.verified_hitdef(
            make_state([('TriggerAll', '!var(9)'), ('trigger1', 'Time=0')]),
            make_action([2, 3]), time_zero=True)
        self.assertEqual(result['tick'], 0)

    def test_cross_group_or_rejected(self):
        # (!var(9)) OR (Time=0) is not (!var(9) AND Time=0).
        with self.assertRaises(SystemExit):
            builder.verified_hitdef(
                make_state([('trigger1', '!var(9)'), ('trigger2', 'Time = 0')]),
                make_action([2, 3]), time_zero=True)

    def test_extra_or_group_rejected_even_when_shared_atoms_present(self):
        # (trigger1 AND time=0) OR (trigger2 = !var(9)) can fire without Time=0.
        with self.assertRaises(SystemExit):
            builder.verified_hitdef(
                make_state([
                    ('trigger1', '!var(9)'), ('trigger1', 'Time=0'),
                    ('trigger2', '!var(9)'),
                ]),
                make_action([2, 3]), time_zero=True)

    def test_extra_and_atom_or_duplicate_exec_in_other_group_rejected(self):
        for extra in [
            [('trigger1', 'Life > 100')],
            [('trigger1', 'AnimElem = 2')],
            [('triggerall', 'MoveContact')],
        ]:
            with self.subTest(extra=extra), self.assertRaises(SystemExit):
                builder.verified_hitdef(
                    make_state([('trigger1', '!var(9)'), ('trigger1', 'Time=0')] + extra),
                    make_action([2, 3]), time_zero=True)

    def test_missing_var9_or_missing_exec_rejected(self):
        with self.assertRaises(SystemExit):
            builder.verified_hitdef(
                make_state([('trigger1', 'Time=0')]), make_action([2]), time_zero=True)
        with self.assertRaises(SystemExit):
            builder.verified_hitdef(
                make_state([('trigger1', '!var(9)')]), make_action([2]), time_zero=True)

    def test_animelem_positive_valid_index_computes_tick(self):
        result = builder.verified_hitdef(
            make_state([('trigger1', '!var(9)'), ('trigger1', 'AnimElem = 3')]),
            make_action([2, 3, 4, 5]), time_zero=False)
        self.assertEqual(result['tick'], 5)

    def test_animelem_zero_negative_and_out_of_range_rejected_cleanly(self):
        for elem in (0, -1, 5, 99):
            with self.subTest(elem=elem), self.assertRaises(SystemExit) as ctx:
                builder.verified_hitdef(
                    make_state([('trigger1', '!var(9)'), ('trigger1', f'AnimElem = {elem}')]),
                    make_action([2, 3, 4, 5]), time_zero=False)
            self.assertIn('AnimElem', str(ctx.exception))

    def test_non_integer_or_non_trigger_key_rejected(self):
        with self.assertRaises(SystemExit):
            builder.verified_hitdef(
                make_state([('triggerfoo', '!var(9)'), ('trigger1', 'Time=0')]),
                make_action([2]), time_zero=True)

    def test_real_source_implemented_hitdefs_still_verify(self):
        import json
        parsed = json.loads(builder.PARSED.read_text(encoding='utf-8'))
        st = builder.states(parsed)
        from mugen_importer.air import parse_air
        raw_air = next(builder.RAW_AIR.rglob('*.air'))
        actions, _ = parse_air(raw_air.read_text(encoding='latin1'))
        by_no = {a['action']: a for a in actions}
        for state_no, spec in list(builder.MOVES.items()) + list(builder.SPECIALS.items()):
            action = by_no[int(st[state_no]['header']['anim'])]
            hd = builder.verified_hitdef(st[state_no], action,
                                         time_zero=state_no not in builder.SPECIALS)
            self.assertTrue(hd['requiresVar9Clear'], state_no)


class SectionOwnerTests(unittest.TestCase):
    def test_section_label_never_changes_owner(self):
        self.assertIsNone(audit_hitdefs.section_owner(None, 'State 230, stray label'))
        self.assertEqual(audit_hitdefs.section_owner(100, 'State -2, label'), 100)
        self.assertEqual(audit_hitdefs.section_owner(100, 'State 999, label'), 100)
        self.assertEqual(audit_hitdefs.section_owner(100, 'Statedef 205'), 205)

    def test_sequential_ownership_after_minus2_and_mismatched_labels(self):
        sequence = ['Statedef 100', 'State -2, helper', 'State 250, mislabel', 'State -1, cmd']
        owner = None
        owners = []
        for sec in sequence:
            if sec.lower().startswith('statedef'):
                owner = int(sec.split()[1])
            else:
                owner = audit_hitdefs.section_owner(owner, sec)
            owners.append(owner)
        self.assertEqual(owners, [100, 100, 100, 100])


if __name__ == '__main__':
    unittest.main()
