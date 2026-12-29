"""Test both historical verifier pin boundaries and each newly admitted module."""
from pathlib import Path
import sys
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Q6/Matrix'))
import replay


class PinTests(unittest.TestCase):
    def test_no_admitted_module_can_drift(self):
        read = Path.read_bytes
        for module in ('act_selection', 'combat', 'common_states', 'component_assets',
                       'palette_birth', 'source_objects', 'whole_registry'):
            def changed(path):
                return read(path) + (b'# drift' if path.name == module + '.py' else b'')
            with self.subTest(module=module), patch.object(Path, 'read_bytes', changed):
                with self.assertRaisesRegex(ValueError, 'compiler differs from Q integration'):
                    replay.d.verify_compilers()

    def test_q6_scripts_and_references_are_still_frozen(self):
        read = Path.read_bytes
        for path in ('tools/R19E/batch_blocker_matrix.py', 'tools/R19E/global_literal_audit.py',
                     'docs/r19-batch-blocker-matrix/matrix.csv', 'docs/r19-global-literal-changestate/sites.csv'):
            replay.frozen(path)
            with self.subTest(path=path), patch.object(Path, 'read_bytes', lambda p: read(p) + b'# drift'):
                with self.assertRaises(ValueError):
                    replay.frozen(path)


if __name__ == '__main__':
    unittest.main()
