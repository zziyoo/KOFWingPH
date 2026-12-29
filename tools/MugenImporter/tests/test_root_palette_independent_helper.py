import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_palette_independent_helper_acceptance import generate
def read(out,name):return json.loads((out/name).read_text())
class RootPaletteIndependentHelperTests(unittest.TestCase):
    def test_each_actual_visible_creator_carries_independent_palette_proof(self):
        with tempfile.TemporaryDirectory() as t:
            for case in ('amber','cobalt'):
                out=generate(Path(t)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                plan=read(out,'source-object-plan.json');self.assertEqual(3,len(plan['spawnRules']))
                self.assertTrue(all(s.get('paletteOwnership')=='independent' for s in plan['spawnRules']))
                self.assertTrue(all(d.get('presentation') and not d.get('combat') for d in plan['definitions']))
                self.assertFalse(r['rootPaletteCoverage']['finalLinked'])
                self.assertFalse(r['releaseAccepted'])
    def test_unused_opt_in_does_not_change_existing_static_creator_semantics(self):
        with tempfile.TemporaryDirectory() as t:
            out=generate(Path(t)/'unused-opt-in','unused-opt-in');r=read(out,'import-report.json')
            self.assertFalse(r['gaps'],r['gaps'])
            plan=read(out,'source-object-plan.json')
            self.assertNotIn('rootPaletteControllers',plan)
            self.assertTrue(all('paletteOwnership' not in s for s in plan['spawnRules']))
            self.assertTrue(all(d.get('presentation') for d in plan['definitions']))
    def test_mixed_missing_dynamic_or_object_writer_refuses_actual_link(self):
        for case in ('shared-birth','implicit-birth','dynamic-birth','local-writer'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists())
                self.assertFalse(read(out,'fighter.json')['moves'])
if __name__=='__main__':unittest.main()
