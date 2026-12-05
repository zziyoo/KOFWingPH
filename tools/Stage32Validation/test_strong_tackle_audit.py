import os
from pathlib import Path
import unittest

from strong_tackle_audit import helper_clock, inspect_source, read_helper_trace, read_trace


@unittest.skipUnless(os.environ.get('NEWKOF_TERRY_AUDIT'), 'requires pinned local original assets')
class StrongTackleAuditTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.root = Path(os.environ['NEWKOF_TERRY_AUDIT'])
        cls.audit = inspect_source(cls.root)

    def test_source_identity_and_distinct_actions(self):
        self.assertFalse(self.audit['state1201Exists'])
        self.assertEqual([1210, 1215], self.audit['stateChain'])
        self.assertEqual([52, 52, 16], [self.audit['actions'][str(n)]['duration'] for n in (1210, 1211, 1215)])
        self.assertEqual('~F, D, DF, y', self.audit['command']['command'])
        self.assertEqual('14', self.audit['command']['time'])

    def test_impossible_last_hitdef_is_preserved(self):
        hitdefs = [r for r in self.audit['controllers'] if r['type'] == 'HitDef' and r.get('attr', [''])[0]]
        self.assertEqual(2, len(hitdefs))
        self.assertIn('AnimElemTime(14) >= 0 && AnimElemTime(14) < 0', hitdefs[1]['trigger6'])
        self.assertEqual('50', hitdefs[1]['id'][0])
        self.assertEqual('floor(((10-var(21))/var(23))*fvar(7)),floor(1*fvar(7))', hitdefs[1]['damage'][0])

    def test_strong_tackle_has_no_helper_or_projectile_to_reverse(self):
        types = {row['type'] for row in self.audit['controllers']}
        self.assertNotIn('Helper', types)
        self.assertNotIn('Projectile', types)

    def test_parent_is_the_rescued_profile(self):
        self.assertEqual('52a4b108a32ded9497d8f6384fc3fa6e03b382b178f8f00954a6c12729f61586',
                         self.audit['parentSha256']['default.fighter.json'])

    def test_original_late_contact_keeps_the_prior_hitdef(self):
        path = self.root / ('local-mugen/stage32-native-latch-contact-r1/results/'
                            'default-standing-heavy-kick-1210-latched-late-contact.jsonl')
        if not path.exists():
            self.skipTest('requires the original late-contact probe; see README')
        trace = read_trace(path)
        self.assertEqual([(34, 77)], [(r['frame'], r['amount']) for r in trace['hpChanges']])
        contact, = (r for r in trace['retainedHitDef'] if r['frame'] == 33)
        self.assertEqual((13, 1, 1, 96), (contact['element'], contact['variance'], contact['divisor'], contact['rawHitDef']))

    def test_trace_reader_rejects_missing_completion(self):
        import json
        import tempfile
        from hashlib import sha256
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / 'case.jsonl'
            data = b'{"phase":"end","frame":0,"chars":[]}\n'
            path.write_bytes(data)
            path.with_name('case-metadata.json').write_text(json.dumps({'trace_sha256': sha256(data).hexdigest()}))
            with self.assertRaisesRegex(ValueError, 'completion'):
                read_trace(path)

    def probe_clock(self, name, start, end):
        path = self.root / ('local-mugen/stage32-native-helper-probe-r1/results/' + name + '.jsonl')
        if not path.exists():
            self.skipTest('requires the extended Helper-clock probe; see README')
        return helper_clock(read_helper_trace(path), start, end)

    def test_strong_helper_var15_writes_decays_and_expires(self):
        clock = self.probe_clock('default-standing-heavy-kick-1200-helper-strong-release', 5, 9)
        self.assertEqual([0, 11, 7, 3, -1], [clock[f][2] for f in range(5, 10)])
        self.assertEqual([0] * 5, [clock[f][1] for f in range(5, 10)])
        self.assertEqual((10, 1210), (clock[5][0], clock[6][0]))

    def test_held_strong_helper_decays_by_one_and_stops_at_zero(self):
        clock = self.probe_clock('default-standing-heavy-kick-1200-helper-strong-held', 6, 24)
        self.assertEqual(list(range(11, -1, -1)), [clock[f][2] for f in range(6, 18)])
        self.assertEqual([0] * 7, [clock[f][2] for f in range(18, 25)])

    def test_weak_helper_clock_is_independent_of_the_strong_one(self):
        clock = self.probe_clock('default-standing-heavy-kick-1200-helper-weak-only', 5, 10)
        self.assertEqual([11, 7, 3, -1], [clock[f][1] for f in range(6, 10)])
        self.assertEqual([0] * 5, [clock[f][2] for f in range(6, 11)])
        self.assertEqual(1200, clock[6][0])

    def test_expired_strong_motion_can_be_rewritten(self):
        clock = self.probe_clock('default-standing-heavy-kick-1200-helper-strong-expiry', 19, 24)
        self.assertTrue(clock[20][3])
        self.assertEqual([11, 7, 3, -1], [clock[f][2] for f in range(21, 25)])

    def test_strong_helper_decays_during_hitpause_while_root_command_is_kept(self):
        clock = self.probe_clock('default-standing-heavy-kick-1200-helper-strong-hitpause', 19, 23)
        self.assertEqual([True] * 4, [clock[f][3] for f in range(19, 23)])
        self.assertEqual([11, 7, 3], [clock[f][2] for f in range(20, 23)])
        self.assertEqual([2, 1, 0], [clock[f][4] for f in range(20, 23)])

    def test_same_frame_light_and_heavy_pick_the_weak_tackle(self):
        path = self.root / ('local-mugen/stage32-native-competition-r1/results/'
                            'default-standing-heavy-kick-1200-competition-xy.jsonl')
        if not path.exists():
            self.skipTest('requires the same-frame light+heavy probe; see README')
        rows = read_helper_trace(path)
        states = {row['frame']: row['chars'][0] for row in rows if row['phase'] == 'after-command'}
        self.assertEqual(1200, states[6]['state'])
        self.assertEqual([11, 7, 3], [states[f]['helperRisingTackle'] for f in range(6, 9)])
        self.assertEqual([11, 7, 3], [states[f]['helperRisingTackleStrong'] for f in range(6, 9)])

    def test_late_310_attempt_fails_to_reverse_the_strong_tackle(self):
        for name in ('late10', 'late16'):
            path = self.root / ('local-mugen/stage32-native-reversal-miss-probe-r1/results/'
                                f'default-standing-heavy-kick-1200-reversal-miss-310-{name}.jsonl')
            if not path.exists():
                self.skipTest('requires the late 310 reversal-miss probe; see README')
            rows = read_helper_trace(path)
            reversible = [char for row in rows if row['phase'] in ('after-command', 'end')
                          for char in row['chars'] if char.get('moveReversed', 0) > 0]
            self.assertEqual([], reversible, f'{name}: late 310 must not reverse 1210')
            drops = []
            previous = 1000
            for row in rows:
                if row['phase'] != 'end':
                    continue
                life = row['chars'][1]['life']
                if life != previous:
                    drops.append(previous - life)
                    previous = life
            self.assertEqual([69, 29, 15, 15, 15, 7], drops, f'{name}: full 1210 damage sequence')


if __name__ == '__main__':
    unittest.main()
