import os
from pathlib import Path
import unittest

from strong_tackle_audit import inspect_source, read_trace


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


if __name__ == '__main__':
    unittest.main()
