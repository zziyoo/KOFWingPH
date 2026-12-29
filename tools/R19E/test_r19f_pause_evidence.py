"""Synthetic contract tests; not original-engine captures."""
import hashlib
import json
from pathlib import Path
import tempfile
import unittest

import r19f_pause_evidence as proof


def payload(seat=1, mode=0, outcome='hit'):
    name = f'terry-300-{seat}-{mode}-{outcome}'
    frames = []
    for frame in range(1, 38):
        for phase in ('before-command', 'after-collision', 'end'):
            chars = [{'pn': p, 'state': 300 if p == seat else 0,
                      'vars': {'var10': mode if p == seat else 0, 'helper40000var0': [0]},
                      'gethit': False, 'guarded': False, 'hitPause': 0, 'hitShake': 0, 'hitId': 0}
                     for p in (1, 2)]
            if frame in (16, 33) and phase in ('after-collision', 'end'):
                owner, target = chars[seat-1],chars[2-seat]
                owner['hitPause'] = 12 if phase == 'after-collision' else 11
                owner['hitDef'] = {'hitPause': [11, 13], 'guardPause': [11, 11], 'id': 30}
                target.update(gethit=phase == 'after-collision', guarded=outcome == 'guard',
                              hitShake=11 if outcome == 'guard' else 13, hitId=30)
            frames.append(dict(case=name, frame=frame, phase=phase, chars=chars))
    return name, frames


def save(root, name, frames, **changes):
    root.mkdir()
    write = lambda path, obj:(root/path).write_text(json.dumps(obj), encoding='utf-8')
    metadata = {**proof.PINS, 'executed_cases': [name], **changes}
    raw = ''.join(json.dumps(r)+'\n' for r in frames).encode()
    (root/f'{name}.jsonl').write_bytes(raw)
    write('run-metadata.json', metadata)
    write(f'{name}-metadata.json', {**metadata, 'case': name, 'trace_sha256':hashlib.sha256(raw).hexdigest()})
    (root/f'{name}-stderr.txt').write_text(f'COMBAT_RESEARCH_DONE {name}\n')
    return root


class PauseEvidence(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)

    def test_actual_contact_phases_and_attacking_seat_key(self):
        name, frames = payload(2, 2, 'guard')
        run = save(self.root/'verified', name, frames)
        result = proof.verify_case(run, name, 2, 2, 'guard')
        self.assertEqual((2, 2, 'guard'), (result['attacker'], result['modeVar10'], result['outcome']))
        self.assertEqual([16, 33], [r['frame'] for r in result['contacts']])
        self.assertEqual([0, 0], [r['helper40000var0'] for r in result['contacts']])

    def test_partial_is_not_complete_and_dual_seats_distinct(self):
        paths = []
        for seat, mode, outcome in proof.EXPECTED:
            name, frames = payload(seat, mode, outcome)
            paths.append((save(self.root/name, name, frames), name, seat, mode, outcome))
        self.assertFalse(proof.verify_matrix(paths[:4])['matrixComplete'])
        self.assertTrue(proof.verify_matrix(paths)['matrixComplete'])
        with self.assertRaisesRegex(ValueError, 'duplicate'):
            proof.verify_matrix(paths + paths[:1])

    def test_rejects_mismatched_pin_and_missing_duplicate_or_nonzero_helper(self):
        for i, slots in enumerate(([], [0, 0], [1], [False])):
            name, frames = payload()
            row = next(r for r in frames if r['frame']==16 and r['phase']=='after-collision')
            row['chars'][0]['vars']['helper40000var0']=slots
            with self.assertRaisesRegex(ValueError, 'unique zero'):
                proof.verify_case(save(self.root/f'object{i}',name,frames), name, 1, 0, 'hit')
        name, frames = payload()
        with self.assertRaisesRegex(ValueError, 'pin'):
            proof.verify_case(save(self.root/'engine',name,frames,executable_sha256='d'*64),name,1,0,'hit')

    def test_pinned_result_cannot_be_transferred_to_another_mode_or_material(self):
        name, frames = payload()
        path = save(self.root/'actual',name,frames)
        with self.assertRaisesRegex(ValueError, 'mode'):
            proof.verify_case(path,name,1,2,'hit')
        with (path/f'{name}.jsonl').open('ab') as f:f.write(b'\n')
        with self.assertRaisesRegex(ValueError, 'digest'):
            proof.verify_case(path,name,1,0,'hit')
