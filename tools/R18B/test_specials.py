"""Real-source importer regression tests. Missing authorized resources fail explicitly."""
from copy import deepcopy
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_specials import ROOT, STATES, inspect, build, move_id, read_json


class SpecialImportTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.audit, cls.actions, cls.files = inspect(ROOT/'local-mugen/terry.zip')

    def inputs(self, mode):
        d = ROOT/f'data/characters/terry98-mvp-d-{mode}'
        return read_json(d/f'{mode}.fighter.json'), read_json(d/'binding.json')

    def test_independent_slots_keep_source_commands_timing_and_movement(self):
        expected = {1100: (13, 10, 18, 13, 23, '15/2', '4/5'),
                    1110: (17, 19, 20, 17, 36, '19/2', '9/5'),
                    1300: (5, 12, 21, 7, 25, '7/2', '6'),
                    1310: (9, 20, 19, 11, 35, '5', '15/2')}
        from fractions import Fraction
        value = lambda f: Fraction(f['numerator'], f['denominator'])
        for mode in ['default', 'mode2']:
            original, binding = self.inputs(mode)
            f, b = build(original, binding, mode, self.audit, self.actions)
            for state, (startup, active, recovery, takeoff, landing, vx, up) in expected.items():
                with self.subTest(mode=mode, state=state):
                    m = next(m for m in f['moves'] if m['moveId'] == move_id(state))
                    c = next(c for c in f['commands'] if c['commandId'] == m['commandId'])
                    self.assertEqual((startup, active, recovery), tuple(m[k] for k in ['startupFrames', 'activeFrames', 'recoveryFrames']))
                    self.assertEqual(['Down', 'DownBack', 'Back'], c['directions'])
                    self.assertEqual(16, c['maxSequenceFrames'])
                    self.assertEqual(5, m['actionBufferFrames'])
                    air = m['airMotion']
                    self.assertEqual((takeoff, landing), (air['takeoffFrame'], air['landingFrame']))
                    self.assertEqual((Fraction(vx), Fraction(up)), (value(air['forwardVelocity']), value(air['upwardVelocity'])))
                    self.assertEqual(landing, b['moveTimelines'][m['moveId']][1]['startTick'])
                    self.assertEqual(1100 == state, air.get('clampAtGround', False))
                    self.assertFalse(any(a.get('forceKnockdown') or a.get('universalFollowUp') for a in m['attacks']))

    def test_repeat_generation_is_identical_and_does_not_mutate_inputs(self):
        for mode in ['default', 'mode2']:
            original = self.inputs(mode)
            before = deepcopy(original)
            one = build(*original, mode, self.audit, self.actions)
            two = build(*one, mode, self.audit, self.actions)
            self.assertEqual(one, two)
            self.assertEqual(before, original)

    def test_old_moves_commands_and_binding_values_are_preserved(self):
        ids = {move_id(s) for s in STATES}
        for mode in ['default', 'mode2']:
            original, binding = self.inputs(mode)
            # Remove R18-B from the current input, then ensure migration changes only its entry routes.
            old = deepcopy(original)
            old['moves'] = [m for m in old['moves'] if m['moveId'] not in ids]
            old['commands'] = [c for c in old['commands'] if c['commandId'] not in ids]
            for m in old['moves']:
                m['cancels'] = [r for r in m.get('cancels', []) if r['targetMoveId'] not in ids]
                if m.get('reservedCancels') is not None:
                    m['reservedCancels'] = [r for r in m['reservedCancels'] if r['commandId'] not in ids]
            new, new_binding = build(old, binding, mode, self.audit, self.actions)
            cleaned = deepcopy(new)
            cleaned['moves'] = [m for m in cleaned['moves'] if m['moveId'] not in ids]
            cleaned['commands'] = [c for c in cleaned['commands'] if c['commandId'] not in ids]
            for m in cleaned['moves']:
                m['cancels'] = [r for r in m['cancels'] if r['targetMoveId'] not in ids]
                if m.get('reservedCancels') is not None:
                    m['reservedCancels'] = [r for r in m['reservedCancels'] if r['commandId'] not in ids]
            self.assertEqual(old, cleaned)
            for section in ['clips', 'moves', 'hitReactions', 'moveSounds', 'moveTimelines', 'effects']:
                for key, value in binding.get(section, {}).items():
                    self.assertEqual(value, new_binding[section][key])

    def test_strengths_have_separate_hit_payloads_and_reset_groups(self):
        f, _ = build(*self.inputs('default'), 'default', self.audit, self.actions)
        moves = {m['moveId']: m for m in f['moves']}
        for state, normal, counter, groups in [(1100, 18, 23, {1}), (1110, 22, 30, {1}),
                                                (1300, 10, 10, {1, 2, 3, 4}), (1310, 11, 11, {1, 2, 3, 4})]:
            m = moves[move_id(state)]
            self.assertEqual(groups, {a['contactGroup'] for a in m['attacks']})
            self.assertTrue(all((a['dynamicDamage']['normalBase'], a['dynamicDamage']['counterBase']) == (normal, counter) for a in m['attacks']))
            self.assertTrue(all(a['launchOnAirborneOnly'] == (state >= 1300) for a in m['attacks']))
            self.assertEqual([] if state < 1200 else [9, 12, 15] if state == 1300 else [17, 24, 27], m.get('contactResetTicks', []))


if __name__ == '__main__':
    unittest.main()
