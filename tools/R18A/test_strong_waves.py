"""Source-backed integration tests: missing local material is a failure, never a skip."""
from copy import deepcopy
import json
from pathlib import Path
import tempfile
import unittest

from build_strong_waves import ROOT, build, inspect, migrate, read_json, sample


class StrongWaveImportTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.files, cls.actions, cls.roots = inspect(ROOT / "local-mugen/terry.zip")

    def test_source_has_distinct_release_and_root_durations(self):
        self.assertEqual((19, 58), (self.roots[1010]['spawnTick'], self.roots[1010]['total']))
        self.assertEqual((17, 57), (self.roots[1060]['spawnTick'], self.roots[1060]['total']))

    def test_both_source_sounds_are_real_wav(self):
        for group, index in [(10, 20), (10, 40), (12, 2), (12, 3)]:
            self.assertTrue(sample(self.files['Terry.snd'], group, index).startswith(b'RIFF'))

    def test_fingerprint_mismatch_blocks_import(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / 'terry.zip'
            path.write_bytes(b'unreviewed source')
            with self.assertRaisesRegex(ValueError, 'fingerprint'):
                inspect(path)

    def test_reimport_is_idempotent_and_preserves_input_documents(self):
        for mode in ['default', 'mode2']:
            d = ROOT / f'data/characters/terry98-mvp-d-{mode}'
            f, b = read_json(d / f'{mode}.fighter.json'), read_json(d / 'binding.json')
            original = deepcopy((f, b))
            first = build(f, b, mode, self.actions, self.roots)
            second = build(*first, mode, self.actions, self.roots)
            self.assertEqual(first, second)
            self.assertEqual(original, (f, b))

    def test_old_moves_only_gain_parallel_cancel_destinations(self):
        for mode, number in [('default', 1010), ('mode2', 1060)]:
            d = ROOT / f'data/characters/terry98-mvp-d-{mode}'
            f, b = read_json(d / f'{mode}.fighter.json'), read_json(d / 'binding.json')
            strong = f'TerryPowerWave{number}'
            f['moves'] = [m for m in f['moves'] if m['moveId'] != strong]
            for move in f['moves']:
                move['cancels'] = [r for r in move.get('cancels', []) if r['targetMoveId'] != strong]
                if move.get('reservedCancels') is not None:
                    move['reservedCancels'] = [r for r in move['reservedCancels'] if r['commandId'] != strong]
            result, _ = build(f, b, mode, self.actions, self.roots)
            for old, new in zip(f['moves'], result['moves']):
                new = deepcopy(new)
                new['cancels'] = [r for r in new['cancels'] if r['targetMoveId'] != strong]
                if new.get('reservedCancels') is not None:
                    new['reservedCancels'] = [r for r in new['reservedCancels'] if r['commandId'] != strong]
                self.assertEqual(old, new)

    def test_resources_and_two_manifests_are_required(self):
        report = migrate(write=False)
        self.assertEqual(4, len(report['profiles']))
        self.assertEqual(4, len(report['assets']))

    def test_mode2_strong_keeps_spawn_only_close_contact_and_native_clash_box(self):
        d = ROOT / 'data/characters/terry98-mvp-d-mode2'
        fighter, _ = build(read_json(d / 'mode2.fighter.json'), read_json(d / 'binding.json'),
                           'mode2', self.actions, self.roots)
        strong = next(m for m in fighter['moves'] if m['moveId'] == 'TerryPowerWave1060')
        spans = strong['projectiles'][0]['timeline']['hitSpans']
        self.assertEqual(2, len(spans))
        first, rest = spans
        self.assertEqual((1, 1), (first['firstFrame'], first['lastFrame']))
        self.assertTrue(first['requiresTargetAheadOfOwner'])
        self.assertEqual(-76, first['localHitbox']['minX']['numerator'])
        self.assertEqual(-12, first['clashHitbox']['minX']['numerator'])
        self.assertEqual((2, 300), (rest['firstFrame'], rest['lastFrame']))
        self.assertEqual(-12, rest['localHitbox']['minX']['numerator'])
        self.assertNotIn('requiresTargetAheadOfOwner', rest)


if __name__ == '__main__':
    unittest.main()
