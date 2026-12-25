import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_entry_palette_scope_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeEntryPaletteScope(unittest.TestCase):
    def test_local_root_palfx_is_not_inherited_by_independent_opening_explod(self):
        with tempfile.TemporaryDirectory() as t:
            out=generate(Path(t)/'local');report=read(out,'import-report.json')
            self.assertTrue(report['nativePositiveEntryCoverage']['wholeLocalProgram'],report['gaps'])
            edges=[e for e in report['objectGraph']['edges'] if e['kind']=='creates-effect' and e['source']=='state:5900']
            self.assertEqual(2,len(edges))
            proofs=[n for n in report['objectGraph']['nodes'] if n['kind']=='independent-opening-explod-palette']
            self.assertEqual(2,len(proofs))
            self.assertTrue(all(n['localPalFxNotInherited'] and n['parentRemapStillRequired'] and n['globalColorStillRequired'] for n in proofs))
            self.assertTrue(any('palfx' in str(g.get('reason','')).lower() or g.get('field')=='palfx' for g in report['gaps']))
            self.assertFalse(report['nativePositiveEntryCoverage']['finalLinked'])
            self.assertFalse(report['releaseAccepted'])
            self.assertFalse((out/'source-object-plan.json').exists())
            self.assertFalse(read(out,'fighter.json')['moves'])
    def test_global_remap_shared_and_early_unknown_control_remain_blocked(self):
        for case in ('global','remap','shared','early'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps'])
                self.assertFalse(r['nativePositiveEntryCoverage']['wholeLocalProgram'])
                self.assertFalse((out/'source-object-plan.json').exists())
    def test_other_helper_ownership_gate_is_not_weakened(self):
        with tempfile.TemporaryDirectory() as t:
            out=generate(Path(t)/'helper','helper');r=read(out,'import-report.json')
            self.assertTrue(r['nativePositiveEntryCoverage']['wholeLocalProgram'])
            self.assertTrue(any(g.get('field')=='ownpal' and 'palfx' in g.get('reason','').lower() for g in r['gaps']))
            self.assertFalse((out/'source-object-plan.json').exists())
    def test_control_generates_the_previous_actual_native_effect(self):
        with tempfile.TemporaryDirectory() as t:
            out=generate(Path(t)/'control','control');r=read(out,'import-report.json')
            self.assertFalse(r['gaps'],r['gaps'])
            self.assertEqual(2,len(read(out,'source-object-plan.json')['nativeRoundEntry']['effectSteps']))
if __name__=='__main__':unittest.main()
