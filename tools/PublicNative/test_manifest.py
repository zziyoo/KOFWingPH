"""Run with unittest discovery here. Set PUBLIC_NATIVE_ENGINE for the Git checks."""
import ast
from hashlib import sha256
import os
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import manifest


class InventoryTests(unittest.TestCase):
    def test_historical_pin_without_importing_collector(self):
        check = Path(__file__).resolve().parents[1] / 'Q74/native/check.py'
        tree = ast.parse(check.read_text(encoding='utf8'))
        pins = [ast.literal_eval(n.value) for n in tree.body if isinstance(n, ast.Assign)
                and any(isinstance(t, ast.Name) and t.id == 'PIN' for t in n.targets)]
        self.assertEqual(['a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb'], pins)
        self.assertEqual(pins[0], manifest.PIN)
        self.assertEqual('5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0', manifest.REVISION)

    def test_sorted_raw_bytes_including_line_endings(self):
        files = {'z/a.cmd': b'x\n', 'a.zss': b'x\r\n'}
        lines = (sha256(b'x\r\n').hexdigest() + '  a.zss\n' +
                 sha256(b'x\n').hexdigest() + '  z/a.cmd\n')
        self.assertEqual(sha256(lines.encode()).hexdigest(), manifest.inventory(files))
        with self.assertRaises(ValueError):
            manifest.verify(files)


@unittest.skipUnless(os.environ.get('PUBLIC_NATIVE_ENGINE'), 'set PUBLIC_NATIVE_ENGINE to pinned Ikemen Git checkout')
class GitManifestTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.engine = Path(os.environ['PUBLIC_NATIVE_ENGINE']).resolve()
        cls.files, cls.report = manifest.snapshot(cls.engine)

    def test_exact_git_bytes(self):
        self.assertIsInstance(self.report, dict)
        self.assertEqual(98, len(self.files))
        self.assertEqual(manifest.PIN, manifest.inventory(self.files))
        self.assertIsNone(manifest.verify(self.files))
        cmd = self.files['data/common.cmd']
        self.assertEqual((2359, 151, 0), (len(cmd), cmd.count(b'\n'), cmd.count(b'\r')))
        self.assertEqual(105, self.files['data/action.zss'].count(b'\r\n'))
        crlf = {**self.files, 'data/common.cmd': cmd.replace(b'\n', b'\r\n')}
        self.assertEqual('6c8a3a28a73f1b2fc3c936e6c830cb4540df8ba1716b71b4de92da38a8753ffa',
                         manifest.inventory(crlf))
        with self.assertRaises(ValueError):
            manifest.verify(crlf)

    def test_other_checkout_changes_are_not_normalized(self):
        read = Path.read_bytes

        def convert_zss(path):
            data = read(path)
            if path == self.engine / 'data/action.zss':
                return data.replace(b'\r\n', b'\n')
            return data

        with patch.object(Path, 'read_bytes', convert_zss):
            with self.assertRaisesRegex(ValueError, 'action.zss'):
                manifest.snapshot(self.engine)

    def test_reject_name_bytes_missing_and_extra(self):
        missing = self.files.copy()
        content = missing.pop('src/char.go')
        for case, altered in (
            ('renamed', {**missing, 'src/renamed.go': content}),
            ('changed', {**missing, 'src/char.go': content + b' '}),
            ('missing', missing), ('extra', {**self.files, 'src/extra.go': b''}),
        ):
            with self.subTest(case=case), self.assertRaises(ValueError):
                manifest.verify(altered)

    def test_fresh_export_only(self):
        with TemporaryDirectory() as tmp:
            out = Path(tmp) / 'clean'
            self.assertIsInstance(manifest.export(self.engine, out), dict)
            actual = {p.relative_to(out).as_posix(): p.read_bytes()
                      for p in out.rglob('*') if p.is_file()}
            self.assertEqual(self.files, actual)
            self.assertFalse(any((out / k).stat().st_mode & 0o222 for k in actual))
            with self.assertRaises((FileExistsError, ValueError)):
                manifest.export(self.engine, out)
        with patch.object(Path, 'mkdir', side_effect=AssertionError('attempted write inside engine')):
            with self.assertRaises(ValueError):
                manifest.export(self.engine, self.engine / 'forbidden-public-native-output')
