"""Authored neutral Helper. The destination StateDef explicitly repeats the source AIR."""
import json
from pathlib import Path
import sys
import unittest

import test_r19e5_root_only as e5
import test_r19e19_single_transition as e19
import test_r19e20_inherited_animation as e20

KEY = 'repeatOwnedLocalExplicitAnimationRestart'
MARKER = {**e19.MARKER, KEY: True}


def restart(s):
    return s.replace('anim=2201\nsprpriority=-7\n', 'anim=2201\n', 1).replace(
        'anim=2202\n[State 782', 'anim=2201\n[State 782', 1)


class ExplicitRestartTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        e19.SingleTransitionTests.setUpClass()

    @classmethod
    def tearDownClass(cls):
        e19.SingleTransitionTests.tearDownClass()

    def compile(self, name, mutate=lambda s: s, marker=MARKER):
        return e19.SingleTransitionTests().compile(name, lambda s: mutate(restart(s)), marker)

    def test_explicit_default_air(self):
        _, binding, report = self.compile('restart')
        self.assertEqual([], report['gaps'])
        plan = report['sourceObjectPlan']
        self.assertIs(True, plan[KEY])
        self.assertNotIn(e20.KEY, plan)
        src, = plan['definitions']
        dst, = src['states']
        self.assertEqual(2201, dst['explicitAnimation'])
        for row, state in ((src, 781), (dst, 782)):
            p = row['program']
            self.assertEqual((state, 2201, [0, 1], 0, 3),
                             (p['state'], p['animation'], p['frameStarts'], p['objectLoopTick'], row['totalFrames']))
        self.assertEqual(['sourceObject_2201'], [k for k in binding['clips'] if k.startswith('sourceObject_')])

    def test_matching_air_does_not_turn_a_sentinel_into_an_action(self):
        key = 'Neutral/lantern.air'
        original = e5.RootOnlyTests.members[key]
        try:
            # Supply the actions so a missing AIR cannot mask a bad header.
            e5.RootOnlyTests.members[key] = original + b'\n[Begin Action -1]\n1800,3,0,0,1\n1800,2,0,0,2\n[Begin Action 0]\n1800,3,0,0,1\n1800,2,0,0,2\n'
            for case, compiler, old, number in (
                ('distinct-source', e19.SingleTransitionTests(), 2201, -1),
                ('distinct-destination', e19.SingleTransitionTests(), 2202, -1),
                ('restart-negative', self, 2201, -1),
                ('restart-zero', self, 2201, 0),
            ):
                with self.subTest(case=case):
                    _, _, r = compiler.compile(case, lambda s: s.replace(f'anim={old}', f'anim={number}'))
                    self.assertTrue(r['gaps'])
                    self.assertNotIn('sourceObjectPlan', r)
            _, _, r = e20.InheritedAnimationTests().compile(
                'inherited-zero', lambda s: s.replace('anim=2201', 'anim=0'))
            self.assertEqual([], r['gaps'])
            d, = r['sourceObjectPlan']['definitions']
            self.assertEqual([0, 0], [row['program']['animation'] for row in (d, d['states'][0])])
        finally:
            e5.RootOnlyTests.members[key] = original

    def test_restart_states_must_be_positive_and_exclusive_to_the_helper(self):
        for old, new in (('781', '0'), ('782', '0'), ('value=410', 'value=781'), ('value=410', 'value=782')):
            with self.subTest(old=old, new=new):
                def mutate(s):
                    self.assertIn(old, s)
                    return s.replace(old, new)
                _, _, r = self.compile(f'isolated-{old}-{new}', mutate)
                self.assertTrue(r['gaps'])
                self.assertNotIn('sourceObjectPlan', r)

    def test_marker_is_exact_and_exclusive(self):
        for marker in (e19.MARKER, e20.MARKER):
            _, _, r = self.compile('without-' + str(len(marker)), marker=marker)
            self.assertTrue(r['gaps'])
            self.assertNotIn('sourceObjectPlan', r)
        for i, marker in enumerate(({**MARKER, KEY: False}, {**MARKER, KEY: 1},
                                    {**MARKER, e20.KEY: True}, {k:v for k,v in MARKER.items() if k != e19.KEY})):
            with self.subTest(i=i), self.assertRaises(ValueError):
                self.compile('bad-marker-' + str(i), marker=marker)

    def test_reject_unproved_source_or_destination(self):
        for i, (old, new) in enumerate((
            ('anim=2201\n', ''), ('anim=2201', 'anim=var(13)'), ('anim=2201', 'anim=2201\nanim=2201'),
            ('anim=2201', 'anim=2201\nsprpriority=1'), ('anim=2201', 'anim=2202'),
            ('anim=2201\n[State 782', '[State 782'), ('anim=2201\n[State 782', 'anim=2202\n[State 782'),
            ('anim=2201\n[State 782', 'anim=var(13)\n[State 782'),
            ('anim=2201\n[State 782', 'anim=2201\nanim=2201\n[State 782'),
            ('anim=2201\n[State 782', 'anim=2201\nsprpriority=2\n[State 782'),
            ('value=782', 'value=17'), ('value=782', 'value=410'),
            ('value=782', 'value=781'), ('value=782', 'value=var(36)'), ('value=782', 'value=782\nanim=2201'),
            ('value=782', 'value=782\nignorehitpause=1'), ('type=ChangeState', 'type=SelfState'),
            ('[Statedef 782]\ntype=S', '[Statedef 782]\ntype=U'),
            ('var(13)=17', 'var(13)=var(36)'), ('trigger1=Time=4\npersistent', 'trigger1=Time>4\npersistent'),
            ('[State 782, null]', '[State 782, extra]\ntype=DestroySelf\ntrigger1=Time=3\n[State 782, null]'),
            ('[Statedef 782]', '[State 781, extra]\ntype=ChangeAnim\ntrigger1=Time=1\nvalue=2201\n[Statedef 782]'),
            ('[State 782, null]', '[State 782, return]\ntype=ChangeState\ntrigger1=Time=3\nvalue=781\n[State 782, null]'),
        )):
            def mutate(s):
                head, body = s.split('[Statedef 781]')
                self.assertIn(old, body)
                return head + '[Statedef 781]' + body.replace(old, new, 1)
            with self.subTest(i=i):
                _, _, r = self.compile('bad-' + str(i), mutate)
                self.assertTrue(r['gaps'])
                self.assertNotIn('sourceObjectPlan', r)
        for action in ('0', '-1', 'var(36)', '777777'):
            with self.subTest(action=action):
                _, _, r = self.compile('both-' + action, lambda s: s.replace('anim=2201', 'anim=' + action))
                self.assertTrue(r['gaps'])
                self.assertNotIn('sourceObjectPlan', r)


class MatrixRegressionTests(unittest.TestCase):
    def test_all_fourteen_receipts_keep_e20_coverage(self):
        docs = Path(__file__).resolve().parents[3] / 'docs'
        for mode, count in (('standard', 5), ('ordered', 5), ('neutral', 4)):
            name = mode + '-receipt.json'
            def coverage(directory):
                row = json.loads((docs / directory / name).read_text(encoding='utf-8'))
                # Local manifest paths and compiler contents differ between revisions.
                row.pop('manifestSha256')
                row.pop('compilerSha256')
                return row
            with self.subTest(mode=mode):
                actual = coverage('r19-explicit-animation-restart')
                self.assertEqual(count, len(actual['cases']))
                self.assertEqual(count, actual['totals']['compiledCases'])
                self.assertEqual(coverage('r19-e20-five-case'), actual)


if __name__ == '__main__':
    if len(sys.argv) == 3 and sys.argv[1] in ('--emit', '--emit-outro'):
        out = Path(sys.argv[2])
        out.mkdir(parents=True, exist_ok=False)
        ExplicitRestartTests.setUpClass()
        try:
            def timing(s):
                src, dst = s.split('[Statedef 782]')
                if sys.argv[1] == '--emit-outro':
                    src = src.replace('Time=4', 'Time=8')
                return src + '[Statedef 782]' + dst
            t = ExplicitRestartTests()
            fighter, _, r = t.compile('runtime', timing)
            t.assertEqual([], r['gaps'])
            (out / 'fighter.json').write_text(json.dumps(fighter))
            (out / 'source-object-plan.json').write_text(json.dumps(r['sourceObjectPlan']))
        finally:
            ExplicitRestartTests.tearDownClass()
    else:
        unittest.main()
