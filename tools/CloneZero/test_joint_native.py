"""Numeric evidence checks independent of the local Ikemen installation."""
import csv
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import joint_native as joint


class JointEvidence(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.text = joint.DOC.read_text(encoding='utf8')
        cls.data = json.loads(cls.text)

    def test_pins(self):
        expected = '5bb0a89ec1a73fa08cb942ec2a7628e5247304f5509bdf3cc97650601ccae183'
        self.assertEqual(expected, hashlib.sha256(self.text.encode()).hexdigest())
        baseline = json.loads((joint.audit.DOC / 'state1000.json').read_text(encoding='utf8'))
        self.assertEqual(baseline['provenance'], self.data['provenance'])
        self.assertEqual(joint.FIELDS, self.data['fields'])
        self.assertEqual([0, 1], [case['seat'] for case in self.data['cases']])

    def test_both_loans_and_projectiles(self):
        with (joint.audit.DOC / 'state1000.csv').open(encoding='utf8') as f:
            controls = list(csv.DictReader(f))
        for case in self.data['cases']:
            seat = case['seat']
            sign = 1 - 2*seat
            name = ('cz1000_p1_right_hit', 'cz1000_p2_left_hit')[seat]
            self.assertEqual(joint.audit.motion(seat, sign), case['scenario']['inputs'])
            self.assertEqual(joint.audit.CUTS, case['cuts'])
            self.assertEqual([[25, 0, 9000], [37, 9000, 5000], [37, 5000, 9001]], case['changes'])
            self.assertEqual(212, len(case['frames']))
            control = [r for r in controls if r['case'] == name]
            for t, (values, shot, original) in enumerate(zip(case['frames'], case['projectiles'], control, strict=True)):
                row = dict(zip(joint.FIELDS, values, strict=True))
                for key in joint.FIELDS[:-2]:
                    self.assertEqual(original[key], str(row[key]), (name, t, key))
                helper = (9000, t-25) if 26 <= t <= 37 else (9001, t-38) if 38 <= t <= 41 else ('', '')
                self.assertEqual(helper, (row['hState'], row['hTime']))
                incoming = [int(original['bId']), 8100, 10, -sign]
                outgoing = [int(original['aId']), 9001, 12, sign]
                self.assertEqual(incoming if 21 <= t <= 37 else outgoing if 39 <= t <= 57 else [], shot)

    def test_mirror_is_not_always_the_same_route(self):
        samples = {s['scenario']['name']: s for s in self.data['controls']}
        self.assertEqual(6, len(samples))
        baseline = json.loads((joint.audit.DOC/'state1000-route.json').read_text(encoding='utf8'))
        for label in ('hit', 'guard215', 'six_cancel', '6x', '23x'):
            source = 'block' if label == 'guard215' else label
            ref, = (s for s in baseline if s['scenario']['name'] == 'cz_route_' + source)
            self.assertEqual(ref['changes'], samples['mirror_'+label]['changes'])
        far = samples['mirror_block']
        self.assertEqual([[0, 0, 0, 0, 0, 0], [6, 210, 0, 0, 0, 0], [19, 1000, 208, 0, 0, 0]], far['changes'])
        near = samples['mirror_guard215']
        self.assertEqual([3, 5], [s['scenario']['inputs'][1]['startRS2'] for s in (far, near)])

    def test_restore_must_repeat_exact_projectile_observation(self):
        with tempfile.TemporaryDirectory() as tmp:
            normal, restored = Path(tmp)/'a', Path(tmp)/'b'
            normal.write_bytes(b'JOINT 0\nJOINT 1\n')
            restored.write_bytes(b'JOINT 0\nJOINT 1\nJOINT 1\n')
            joint.verify_observer_replay(normal, restored, [1], 2)
            for bad in (normal.read_bytes(), b'JOINT 0\nJOINT 2\nJOINT 1\n'):
                restored.write_bytes(bad)
                with self.assertRaises(ValueError):
                    joint.verify_observer_replay(normal, restored, [1], 2)
