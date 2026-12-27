import copy
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

from mugen_importer.root_throw_normal import compile_throw, lower_normal


class NormalTests(unittest.TestCase):
    def test_hidden_pair_required(self):
        for hidden, opt in ((False, False), (True, False), (False, True)):
            with self.assertRaisesRegex(ValueError, "opt-in"):
                compile_throw(None, hidden=hidden, root_throw_800=opt)

    def test_cli_refuses_implicit_or_ambiguous_image(self):
        with tempfile.TemporaryDirectory() as work:
            target = Path(work) / "tmp"
            for extra in ([], ["--hidden", "--root-throw-1500"]):
                p = subprocess.run([sys.executable, "-m", "mugen_importer", "missing", str(target),
                                    "--root-throw-800", *extra], capture_output=True)
                self.assertEqual(p.returncode, 2)
                self.assertFalse(target.exists())


@unittest.skipUnless(os.getenv("R19_ROOT_THROW_ARCHIVE"), "requires authorized private archive")
class PrivateNormalTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        from mugen_importer.combat import archive_inputs
        from mugen_importer.source_ir import build_ir
        cls.source = Path(os.environ["R19_ROOT_THROW_ARCHIVE"])
        cns, air, missing, cls.meta = archive_inputs(cls.source)
        assert not missing
        cls.ir = build_ir(cns, air)

    def test_real_graph(self):
        graph = compile_throw(self.source, hidden=True, root_throw_800=True)
        self.assertEqual(graph, lower_normal(self.ir, self.meta))
        self.assertTrue(graph["Hidden"])
        self.assertEqual(graph["Hit"]["Attr"], 129)
        self.assertEqual(graph["Hit"]["Flag"], "M-")
        self.assertEqual(graph["Hit"]["Id"], 0)
        self.assertEqual(graph["Hit"]["Distance"], 24)
        self.assertEqual(graph["Payment"]["Base"], 27)
        self.assertEqual(graph["DebitAt"], 49)
        self.assertEqual(graph["TurnAt"], 47)
        self.assertEqual(graph["Landing"], 5100)
        self.assertEqual(graph["Next"], 822)
        self.assertEqual(graph["Width"], 60)
        self.assertEqual(sum(w["End"] - w["Start"] for w in json.loads(graph["Schedule"])["Windows"]), 35)

    def test_mutations_closed(self):
        from mugen_importer.source_ir import selected_state
        for state, ordinal, key, v in ((800, 2, "attr", "S,HT"), (800, 2, "hitflag", "M"),
                                       (800, 2, "p2stateno", "821"), (800, 2, "triggerall", "1"),
                                       (810, 5, "absolute", "1"), (820, 2, "movecamera", "0,0"),
                                       (822, 2, "value", "5110"), (810, 4, "edge", "1,2")):
            ir = copy.copy(self.ir)
            original = selected_state(ir, state)["controllers"][ordinal]
            old = original["entries"]
            try:
                original["entries"] = [(k, x) for k, x in old if k != key] + [(key, v)]
                with self.subTest(state=state, op=ordinal, key=key), self.assertRaises(ValueError):
                    lower_normal(ir, self.meta)
            finally:
                original["entries"] = old
