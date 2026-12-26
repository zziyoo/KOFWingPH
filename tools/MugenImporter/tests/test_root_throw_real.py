"""Integration with the existing importer CLI. The authorized archive stays private."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

from mugen_importer.combat import archive_inputs
from mugen_importer.root_throw_site import compile_site
from mugen_importer.source_ir import build_ir, selected_state


ROOT = Path(__file__).resolve().parents[3]
PRIVATE_ZIP = os.environ.get("R19_ROOT_THROW_ARCHIVE")


@unittest.skipUnless(PRIVATE_ZIP, "requires an authorized local root-throw archive")
class RealArchiveThrowTests(unittest.TestCase):
    def test_import_actual_source_beyond_one_bind_site(self):
        archive = Path(PRIVATE_ZIP)
        inputs, air, gaps, meta = archive_inputs(archive)
        self.assertFalse(gaps)
        ir = build_ir(inputs, air)
        for state in (1500, 1501, 1502, 1406, 5100, 5101, 5110, 5120, 5150):
            selected_state(ir, state)
        witness = compile_site(archive, ROOT / "docs/r19-root-throw-contracts/native")
        self.assertEqual(58, witness["evidence"]["observations"])
        self.assertFalse(witness["runtimeComplete"])
        with tempfile.TemporaryDirectory() as temp:
            output = Path(temp) / "route.json"
            proc = subprocess.run([sys.executable, "-m", "mugen_importer.root_throw",
                                   str(archive), str(output), "--root-throw-1500", "--hidden"],
                                  capture_output=True, text=True)
            self.assertEqual(0, proc.returncode, proc.stderr)
            result = json.loads(output.read_bytes())
        self.assertIs(result["Hidden"], True)
        self.assertEqual(meta["zipSha256"], result["Source"]["ArchiveSha256"])
        self.assertEqual(witness["siteSha256"], result["Source"]["SiteSha256"])
        route = result["Route"]
        self.assertEqual([1500, 1501, 1502, 1406, 5100],
                         [route[k] for k in ("Hit", "Action", "Borrowed", "Transfer", "Own")])
        self.assertEqual([40, 90, 85, 101, 151, 185], [route[k] for k in (
            "Startup", "Width", "Offset", "PaymentTick", "TransferTick", "EndTick")])
