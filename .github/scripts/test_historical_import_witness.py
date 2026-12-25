import tempfile
import unittest
from pathlib import Path
import historical_import_witness as witness


class HistoricalImportWitnessTests(unittest.TestCase):
    def test_random_case_ids_are_not_evidence_but_counts_bytes_and_layout_are(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            a = root/"f49"/("a"*32)/"generated"/"atlas-000.png"
            a.parent.mkdir(parents=True)
            a.write_bytes(b"example")
            first = witness.inventory(root)
            b = root/"f49"/("b"*32)/"generated"/"atlas-000.png"
            b.parent.mkdir(parents=True)
            a.rename(b)
            self.assertEqual(first, witness.inventory(root))
            a.write_bytes(b"example")
            double = witness.inventory(root)
            self.assertEqual(double[0], 2)
            self.assertNotEqual(first[1], double[1])
            a.unlink()
            b.write_bytes(b"changed")
            self.assertNotEqual(first[1], witness.inventory(root)[1])
            c = b.parent.parent/"other"/"atlas-000.png"
            c.parent.mkdir()
            b.rename(c)
            c.write_bytes(b"example")
            self.assertNotEqual(first[1], witness.inventory(root)[1])

    def test_f45_normalizes_only_its_random_suffix_not_the_scenario(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            def make(label):
                p = root/"f45"/label/"atlas-000.png"
                p.parent.mkdir(parents=True); p.write_bytes(b"same")
                return p
            a = make("original-True-1-" + "a"*32); one = witness.inventory(root); a.unlink()
            b = make("original-True-1-" + "b"*32)
            self.assertEqual(one, witness.inventory(root)); b.unlink()
            make("original-True-2-" + "b"*32)
            self.assertNotEqual(one, witness.inventory(root))

    def test_uses_real_count_and_completion_marker(self):
        good = "[   0% ] reimport | Started (Re)Importing Assets (474 steps)\n[ DONE ] reimport\n[ DONE ] loading_editor_layout\n"
        self.assertTrue(witness.completed_import(good))
        for bad in (good.replace("474","473"), good.replace("[ DONE ] reimport",""), good.replace("[ DONE ] loading_editor_layout",""), ""):
            self.assertFalse(witness.completed_import(bad))
