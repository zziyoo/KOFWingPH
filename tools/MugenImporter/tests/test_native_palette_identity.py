import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_palette_identity_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativePaletteIdentityTests(unittest.TestCase):
    def test_actual_native_palette_root_identity_and_single_topology(self):
        with tempfile.TemporaryDirectory() as t:
            for case in ('amber','cobalt'):
                out=generate(Path(t)/case,case);r=read(out,'import-report.json')
                self.assertFalse(r['gaps'],r['gaps']);p=read(out,'source-object-plan.json')
                cond=json.dumps(p['rootPaletteControllers'][0]['condition'])
                for field in ('self.name','enemy.authorname','enemy.name','rootteammode','sourceenemycount'):
                    self.assertIn(field,cond)
                self.assertEqual('required-at-roster-load',r['rootIdentityPairing'])
                self.assertFalse(r['rootIdentityCoverage']['finalLinked']);self.assertFalse(r['releaseAccepted'])
    def test_unknown_selector_mode_syntax_and_native_bank_dont_inherit_palette_license(self):
        for case in ('disabled','p2','near','index','dynamic','unquoted','count-call','quoted-mode','mode-order','missing','global-bank'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists())
                self.assertFalse(read(out,'fighter.json')['moves'])
if __name__=='__main__':unittest.main()
