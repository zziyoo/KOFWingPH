import contextlib
import io
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest import mock

import godot_ci_import as ci


class SerialImportTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.project = self.root / "project.godot"
        self.original = b"config_version=5\r\n[application]\r\nconfig/name=\"test\"\r\n"
        self.project.write_bytes(self.original)

    def check(self, effect, expected):
        def run(command, **kwargs):
            self.assertEqual(command, ["godot", "--headless", "--editor", "--import", "--path", str(self.root)])
            self.assertTrue(self.project.read_bytes().endswith(b"\n[editor]\nimport/use_multiple_threads=false\n"))
            self.assertIs(kwargs["stderr"], subprocess.STDOUT)
            if isinstance(effect, BaseException):
                raise effect
            return subprocess.CompletedProcess(command, effect)
        with mock.patch.object(subprocess, "run", side_effect=run) as child, contextlib.redirect_stdout(io.StringIO()):
            if isinstance(effect, BaseException):
                with self.assertRaises(type(effect)):
                    ci.run("godot", self.root, self.root / "import.log")
            else:
                self.assertEqual(ci.run("godot", self.root, self.root / "import.log"), expected)
        self.assertEqual(child.call_count, 1)
        self.assertEqual(self.project.read_bytes(), self.original)

    def test_all_assets_imported_once_and_settings_restored(self): self.check(0, 0)
    def test_native_signal_is_not_retried_or_hidden(self): self.check(-11, 139)
    def test_nonzero_exit_is_preserved(self): self.check(7, 7)
    def test_launch_error_still_restores(self): self.check(OSError("no executable"), None)
    def test_interrupt_still_restores(self): self.check(KeyboardInterrupt(), None)
