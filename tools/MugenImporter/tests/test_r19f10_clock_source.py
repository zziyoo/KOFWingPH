"""The unified importer must carry *creator* budgets, not input masks or fabricated unlimited flags."""
import unittest
from test_r19f7_global_source import compile_owned
from test_r19f8_bank import SOURCE


def with_clock(source, fields):
    return source.replace('stateno=801\nkeyctrl=1', 'stateno=801\n' + fields + '\nkeyctrl=1')


class SourcePauseClockTests(unittest.TestCase):
    def compile_ok(self, source):
        _, _, report = compile_owned(source)
        self.assertEqual([], report['gaps'])
        self.assertEqual([181, 188], report['coverage']['linked'])
        self.assertEqual([801, 802], report['coverage']['objectDependencyClosed'])
        return report['sourceObjectPlan']

    def test_literal_clock_on_actual_global_creator_not_on_input(self):
        cases = [
            ('pausemovetime=3', 3, 0), ('supermovetime=2', 0, 2),
            ('pausemovetime=2147483647\nsupermovetime=-1', 2147483647, -1),
            ('pausemovetime=-2147483648\nsupermovetime=-3', -2147483648, -3),
            ('pausemovetime=0', 0, 0),
        ]
        for fields, pause, super_pause in cases:
            with self.subTest(fields=fields):
                plan = self.compile_ok(with_clock(SOURCE, fields))
                global_rule, = [r for r in plan['spawnRules'] if r['phase'] == 'GlobalTick']
                self.assertEqual({'pauseMoveTime': pause, 'superMoveTime': super_pause}, global_rule['pauseClock'])
                inp, = [d['input'] for d in plan['definitions'] if 'input' in d]
                self.assertEqual((0, 0), (inp['sampleDuring'], inp['advanceDuring']))
                self.assertTrue(all('pauseClock' not in d for d in plan['definitions']))

    def test_unmodified_legacy_plan_has_no_clock(self):
        self.assertTrue(all('pauseClock' not in r for r in self.compile_ok(SOURCE)['spawnRules']))

    def test_out_of_range_dynamic_and_duplicate_are_not_coerced(self):
        for fields in ('pausemovetime=2147483648','supermovetime=-2147483649','pausemovetime=var(0)',
                       'supermovetime=1.5','pausemovetime=2\npausemovetime=2'):
            with self.subTest(fields=fields):
                f, _, r = compile_owned(with_clock(SOURCE, fields))
                self.assertEqual([], f['moves'])
                self.assertNotIn('sourceObjectPlan', r)
                self.assertTrue(any(g.get('field') in ('pausemovetime','supermovetime','helper') for g in r['gaps']))

    def test_logic_without_input_reached_through_parent_uses_own_clock(self):
        spawn = """[State 801, parent creates a clocked child]
type=Helper
trigger1=time=3
persistent=0
id=79
stateno=804
pausemovetime=3
"""
        body = """
[Statedef 804]
type=S
movetype=I
physics=N
anim=1803
[State 804, initialize]
type=VarSet
trigger1=time=0
var(0)=0
"""
        _, _, r = compile_owned(SOURCE.replace('[State 801, independent facing]', spawn+'[State 801, independent facing]')+body)
        self.assertEqual([], r['gaps'])
        plan = r['sourceObjectPlan']
        rule, = [x for x in plan['spawnRules'] if x['phase']=='ParentTick']
        self.assertEqual({'pauseMoveTime':3, 'superMoveTime':0}, rule['pauseClock'])
        self.assertNotIn('input', next(d for d in plan['definitions'] if d['sourceId']==79))

    def test_combat_budget_fails_closed_until_contact_clock_is_proven(self):
        f, _, r = compile_owned(SOURCE.replace('stateno=802\n','stateno=802\npausemovetime=2\n'))
        self.assertFalse(f['moves'])
        self.assertNotIn('sourceObjectPlan', r)
        self.assertTrue(any('combat' in g['reason'].lower() and 'clock' in g['reason'].lower() for g in r['gaps']))
