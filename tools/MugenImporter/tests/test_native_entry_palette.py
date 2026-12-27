import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_entry_palette_acceptance import generate
def read(out,name):return json.loads((out/name).read_text())
class NativeEntryPaletteTests(unittest.TestCase):
    def test_actual_native_entry_local_color_and_independent_screen_effect_link(self):
        with tempfile.TemporaryDirectory() as t:
            for case in ('amber','cobalt'):
                out=generate(Path(t)/case,case);r=read(out,'import-report.json')
                self.assertFalse(r['gaps'],r['gaps']);plan=read(out,'source-object-plan.json')
                rows=plan['rootPaletteControllers'];self.assertEqual(2,len(rows))
                self.assertIn('"sourcegametime"',json.dumps(rows));self.assertIn('"fvar"',json.dumps(rows))
                self.assertGreater(min(x['order'] for x in rows),max(x['order'] for x in plan['globalControllers']))
                self.assertEqual(2,len(plan['nativeRoundEntry']['effectSteps']))
                self.assertEqual(3,len(plan['spawnRules']))
                self.assertTrue(all(s.get('paletteOwnership')=='independent' for s in plan['spawnRules']))
                self.assertFalse(r['releaseAccepted'])
    def test_unproved_native_palette_owners_scope_and_parameters_remain_blocked(self):
        for case in ('shared-effect','implicit-helper','identity-guard','wrong-scope','unsafe-bank','dynamic-color','global-color','blend'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists())
                self.assertFalse(read(out,'fighter.json')['moves'])
if __name__=='__main__':unittest.main()
