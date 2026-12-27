import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_entry_acceptance import generate
class NativeRoundEntryTests(unittest.TestCase):
    def test_entry_is_host_selected_and_whole(self):
        with tempfile.TemporaryDirectory() as t:
            p=generate(Path(t)/'owned');r=json.loads((p/'import-report.json').read_text())
            self.assertFalse(r['gaps']);plan=json.loads((p/'source-object-plan.json').read_text())
            self.assertEqual((0,17,3),(plan['nativeRoundEntry']['firstAnimation'],plan['nativeRoundEntry']['target'],len(plan['nativeRoundEntry']['writes'])))
            c=r['nativePositiveEntryCoverage'];self.assertTrue(c['wholeLocalProgram'] and c['finalLinked']);self.assertFalse(c['coreVerified'] or c['windowsVerified'])
            from mugen_importer.combat import apply_archive_gaps
            f=json.loads((p/'fighter.json').read_text());binding={'clips':{}}
            apply_archive_gaps(f,binding,r,[{'file':'missing.cns','line':0,'field':'dependency','reason':'unseen dependency'}])
            self.assertTrue(c['wholeLocalProgram']);self.assertFalse(c['finalLinked'] or c['dependencyClosed'])
            self.assertNotIn(5900,r['phaseCoverage']['finalLinked']['root']) # not a move
    def test_unproven_prelude_leaves_no_runnable_character(self):
        for case in ('effect','bad-target','unbound-slot','tail','wrong-fallback','ungated','negative-fallback','copy-air','copy-body-missing','copy-body-self','copy-body-known','match-clock'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                p=generate(Path(t)/'owned',case);self.assertFalse((p/'source-object-plan.json').exists());self.assertTrue(json.loads((p/'import-report.json').read_text())['gaps'])
