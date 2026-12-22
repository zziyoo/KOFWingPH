"""Tests for the reproducible historical-outcome environment check."""
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import check_environment as check  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]


def write_minimal_receipts(root: Path):
    (root / check.RECEIPTS).mkdir(parents=True, exist_ok=True)
    core = {
        'candidateCommit': 'c', 'platform': 'Windows', 'sdk': 'x',
        'passed': 1, 'failed': 2, 'total': 3, 'sameNamesMessagesAndNormalizedStacks': True,
        'failures': {
            'A.B.C.first': {'message': "System.IO.FileNotFoundException : Could not find file 'X\\data\\characters\\case-one\\manifest.json'."},
            'A.B.C.second': {'message': "System.IO.DirectoryNotFoundException : Could not find a part of the path 'X\\data\\imported-characters\\case-two\\default.fighter.json'."},
        },
    }
    py = {
        'candidateCommit': 'c',
        'linux': {'passed': 1, 'skipped': 1, 'failed': 1, 'total': 3},
        'windows': {'passed': 2, 'skipped': 1, 'failed': 0, 'total': 3},
        'skips': {'test_state_sweep_wave.SomeClass.test_x': 'requires the local original Terry archive and manifest'},
        'historicalLinuxFailure': {
            'test': 'test_action_audit.AuditTests.test_preview_contains_frames_and_uses_manifest_atlas',
            'type': 'AssertionError',
            'reason': 'Expected Windows file:///C:/assets/ URI; Linux Path resolution treats C: as a relative path.'},
    }
    (root / check.RECEIPTS / 'core-historical-failures.json').write_text(json.dumps(core), encoding='utf-8')
    (root / check.RECEIPTS / 'python-historical-outcomes.json').write_text(json.dumps(py), encoding='utf-8')
    (root / 'tools/MugenImporter/tests').mkdir(parents=True)
    (root / 'tools/MugenImporter/tests/test_state_sweep_wave.py').write_text(
        "@unittest.skipUnless(os.environ.get('NEWKOF_TERRY_AUDIT'), 'x')\n", encoding='utf-8')


class EnvironmentCheckTests(unittest.TestCase):
    def test_repository_receipts_classify_all_historical_issues(self):
        with mock.patch.dict(os.environ, {}, clear=False):
            os.environ.pop('NEWKOF_TERRY_AUDIT', None)
            report = check.check(ROOT)
        core = report['coreFailures']
        self.assertEqual(100, len(core['rows']))
        self.assertEqual(100, core['classification']['privateFixtureMissing'])
        self.assertEqual(0, core['classification']['realDefectInHistoricalSet'])
        self.assertEqual(0, core['classification']['unclassified'])
        # Eight distinct private fixture file targets (six directories), 100 failures total.
        self.assertEqual(8, len(core['targets']))
        self.assertEqual(100, sum(t['failures'] for t in core['targets']))
        for target in core['targets']:
            self.assertTrue(target['path'].startswith('data/'))
            self.assertEqual(['private-fixture-missing'], target['categories'])

        python = report['pythonSkips']
        self.assertEqual(47, len(python['rows']))
        self.assertEqual(47, python['classification']['privateFixtureMissing'])
        self.assertEqual(0, python['classification']['realDefectInHistoricalSet'])
        self.assertEqual(0, python['classification']['unclassified'])
        self.assertEqual(47, sum(1 for row in python['rows'] if row['envGateStillPresent']))
        self.assertFalse(python['environment']['gateSet'])
        self.assertFalse(python['environment']['gateDirectoryExists'])

        linux = report['linuxFailure']
        self.assertEqual('environment-limit', linux['category'])
        self.assertTrue(linux['assertionStillPresent'])
        self.assertEqual('test_action_audit.AuditTests.test_preview_contains_frames_and_uses_manifest_atlas',
                         linux['receipt']['test'])

        totals = report['totals']
        self.assertEqual({'historicalIssues': 148, 'privateFixtureMissing': 147,
                          'environmentLimit': 1, 'realDefectInHistoricalSet': 0,
                          'unclassified': 0},
                         {k: totals[k] for k in ('historicalIssues', 'privateFixtureMissing',
                                                 'environmentLimit', 'realDefectInHistoricalSet',
                                                 'unclassified')})
        self.assertIn('only', totals['scope'].lower())
        self.assertIn('not an overall', totals['scope'].lower())

    def test_every_skip_module_has_a_known_input_map(self):
        with mock.patch.dict(os.environ, {}, clear=False):
            os.environ.pop('NEWKOF_TERRY_AUDIT', None)
            report = check.check(ROOT)
        modules = set(report['pythonSkips']['modules'])
        self.assertEqual(set(check.MODULE_INPUTS), modules)
        for row in report['pythonSkips']['rows']:
            self.assertTrue(row['requiredInputs'], row['module'])
            paths = [item['path'] for item in row['requiredInputs']]
            self.assertIn('local-mugen/terry.zip', paths)
            for item in row['requiredInputs']:
                self.assertIn(item['root'], ('gate-dir', 'checkout'))
                self.assertFalse(Path(item['path']).is_absolute())

    def test_clean_synthetic_checkout_reports_missing_fixtures(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            write_minimal_receipts(root)
            with mock.patch.dict(os.environ, {}, clear=False):
                os.environ.pop('NEWKOF_TERRY_AUDIT', None)
                report = check.check(root)
            labels = {r['test'].split('.')[-1]: r['category'] for r in report['coreFailures']['rows']}
            self.assertEqual({'first': 'private-fixture-missing', 'second': 'private-fixture-missing'}, labels)
            self.assertTrue(all(not t['exists'] for t in report['coreFailures']['targets']))
            # Fixture appears: presence is detected, classification remains the historical category.
            target = root / report['coreFailures']['targets'][0]['path']
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text('{}', encoding='utf-8')
            again = check.check(root)
            self.assertTrue(any(t['exists'] for t in again['coreFailures']['targets']))
            self.assertEqual('private-fixture-gated', report['pythonSkips']['rows'][0]['category'])
            self.assertEqual('environment-limit', report['linuxFailure']['category'])
            self.assertFalse(report['pythonSkips']['rows'][0]['runnableNow'])

    def test_env_pointer_to_missing_directory_is_never_runnable(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            write_minimal_receipts(root)
            nonexistent = root / 'does-not-exist'
            self.assertFalse(nonexistent.exists())
            with mock.patch.dict(os.environ, {'NEWKOF_TERRY_AUDIT': str(nonexistent)}):
                report = check.check(root)
            gate = report['pythonSkips']['environment']
            self.assertTrue(gate['gateSet'])
            self.assertFalse(gate['gateDirectoryExists'])
            self.assertFalse(gate['gatePointsInsideCheckout'])
            row = report['pythonSkips']['rows'][0]
            self.assertFalse(row['runnableNow'])
            missing_paths = [item['path'] for item in row['missingInputs']]
            self.assertIn('local-mugen/terry.zip', missing_paths)
            self.assertEqual(sorted(item['path'] for item in row['requiredInputs']),
                             sorted(missing_paths))
            self.assertTrue(all(item['root'] == 'gate-dir' for item in row['missingInputs']))

            # Real inputs only make the gate runnable when they exist under the configured directory.
            (root / 'local-mugen').mkdir()
            (root / 'local-mugen/terry.zip').write_bytes(b'x')
            (root / 'data/imported-characters/terry98').mkdir(parents=True)
            (root / 'data/imported-characters/terry98/manifest.json').write_text('{}', encoding='utf-8')
            with mock.patch.dict(os.environ, {'NEWKOF_TERRY_AUDIT': str(root)}):
                ready = check.check(root)
            ready_gate = ready['pythonSkips']['environment']
            self.assertTrue(ready_gate['gateDirectoryExists'])
            self.assertTrue(ready_gate['gatePointsInsideCheckout'])
            ready_row = ready['pythonSkips']['rows'][0]
            self.assertTrue(ready_row['runnableNow'])
            self.assertEqual([], ready_row['missingInputs'])
            # Pointing back at a missing directory must flip runnableNow off again.
            with mock.patch.dict(os.environ, {'NEWKOF_TERRY_AUDIT': str(nonexistent)}):
                blocked = check.check(root)
            self.assertFalse(blocked['pythonSkips']['rows'][0]['runnableNow'])

    def test_mixed_root_module_checks_checkout_inputs_where_tests_read_them(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / 'checkout'
            gate = Path(tmp) / 'gate'
            (root / check.RECEIPTS).mkdir(parents=True)
            (gate / 'local-mugen').mkdir(parents=True)
            (gate / 'tests/fixtures/real-action/generated').mkdir(parents=True)
            (gate / 'data/characters/terry98-mvp-d-mode2').mkdir(parents=True)
            (gate / 'local-mugen/terry.zip').write_bytes(b'x')
            py = {
                'skips': {
                    'test_action_assets.RealActionAssetsTests.test_real_air_sprite_indexes_textures_and_original_sound_resolve':
                        'requires authorized real resources',
                },
            }
            (root / check.RECEIPTS / 'python-historical-outcomes.json').write_text(
                json.dumps(py), encoding='utf-8')
            (root / check.RECEIPTS / 'core-historical-failures.json').write_text(
                json.dumps({'failures': {}}), encoding='utf-8')
            tests = root / 'tools/MugenImporter/tests'
            tests.mkdir(parents=True)
            (tests / 'test_action_assets.py').write_text(
                "@unittest.skipUnless(os.environ.get('NEWKOF_TERRY_AUDIT'), 'x')\n", encoding='utf-8')
            # Gate directory owns every path, but checkout lacks both checkout-rooted inputs.
            with mock.patch.dict(os.environ, {'NEWKOF_TERRY_AUDIT': str(gate)}):
                report = check.check(root)
            row = report['pythonSkips']['rows'][0]
            self.assertFalse(row['runnableNow'])
            self.assertEqual(
                [('checkout', 'tests/fixtures/real-action/generated'),
                 ('checkout', 'data/characters/terry98-mvp-d-mode2')],
                [(item['root'], item['path']) for item in row['missingInputs']])
            by_path = {item['path']: item for item in row['resolvedInputs']}
            self.assertTrue(by_path['local-mugen/terry.zip']['presentInGateDir'])
            self.assertFalse(by_path['local-mugen/terry.zip']['presentAtCheckout'])
            # Creating only the checkout-rooted inputs makes it runnable; gate archive still required.
            (root / 'tests/fixtures/real-action/generated').mkdir(parents=True)
            (root / 'data/characters/terry98-mvp-d-mode2').mkdir(parents=True)
            with mock.patch.dict(os.environ, {'NEWKOF_TERRY_AUDIT': str(gate)}):
                ready = check.check(root)
            self.assertTrue(ready['pythonSkips']['rows'][0]['runnableNow'])
            self.assertEqual([], ready['pythonSkips']['rows'][0]['missingInputs'])
            (gate / 'local-mugen/terry.zip').unlink()
            with mock.patch.dict(os.environ, {'NEWKOF_TERRY_AUDIT': str(gate)}):
                missing_archive = check.check(root)
            blocked = missing_archive['pythonSkips']['rows'][0]
            self.assertFalse(blocked['runnableNow'])
            self.assertEqual([('gate-dir', 'local-mugen/terry.zip')],
                             [(item['root'], item['path']) for item in blocked['missingInputs']])

    def test_report_serialization_redacts_local_absolute_paths(self):
        with tempfile.TemporaryDirectory() as tmp:
            secret_dir = str(Path(tmp) / 'private-root')
            with mock.patch.dict(os.environ, {'NEWKOF_TERRY_AUDIT': secret_dir}):
                report = check.check(ROOT)
            serialized = json.dumps(report, ensure_ascii=False)
            self.assertNotIn(str(ROOT), serialized)
            self.assertNotIn(str(ROOT).replace('\\', '\\\\'), serialized)
            self.assertNotIn(secret_dir, serialized)
            self.assertNotIn(secret_dir.replace('\\', '\\\\'), serialized)
            env = report['environment']
            self.assertNotIn('cwd', env)
            self.assertNotIn('root', env)
            self.assertNotIn('NEWKOF_TERRY_AUDIT', report['pythonSkips']['environment'])
            for row in report['pythonSkips']['rows']:
                self.assertFalse(Path(row['sourceFile']).is_absolute())
            for target in report['coreFailures']['targets']:
                self.assertFalse(Path(target['path']).is_absolute())

    def test_unrecognized_failure_is_not_labeled_a_real_defect(self):
        category, target, _ = check.classify_core_failure('AssertionError : Expected 3 but was 4')
        self.assertEqual(('unclassified-exception', None), (category, target))

    def test_cli_summary_is_deterministic(self):
        with tempfile.TemporaryDirectory() as tmp:
            one, two = Path(tmp) / 'one.json', Path(tmp) / 'two.json'
            with mock.patch.dict(os.environ, {}, clear=False):
                os.environ.pop('NEWKOF_TERRY_AUDIT', None)
                self.assertEqual(0, check.main(['--root', str(ROOT), '--out', str(one)]))
                self.assertEqual(0, check.main(['--root', str(ROOT), '--out', str(two)]))
            self.assertEqual(one.read_bytes(), two.read_bytes())
            data = json.loads(one.read_text(encoding='utf-8'))
            self.assertEqual(1, data['schemaVersion'])
            self.assertEqual(100, len(data['coreFailures']['rows']))
            self.assertEqual(47, len(data['pythonSkips']['rows']))
            self.assertNotIn(str(ROOT), one.read_text(encoding='utf-8'))


if __name__ == '__main__':
    unittest.main()
