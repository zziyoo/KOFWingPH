import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_palette_source_acceptance import generate
def read(out,name):return json.loads((out/name).read_text())
class RootPaletteSourceTests(unittest.TestCase):
    def test_real_source_generates_ordered_literal_replacement_and_preserves_peer_gate(self):
        with tempfile.TemporaryDirectory() as t:
            for case in ('amber','cobalt'):
                out=generate(Path(t)/case,case);report=read(out,'import-report.json')
                self.assertFalse(report['gaps'],report['gaps'])
                plan=read(out,'source-object-plan.json');rows=plan['rootPaletteControllers']
                self.assertEqual([2,1],[x['time'] for x in rows])
                self.assertIn('"sourcegametime"',json.dumps(rows))
                self.assertNotIn('"gametime"',json.dumps(plan))
                self.assertIn('"sourcegametime"',json.dumps(plan["globalControllers"]))
                self.assertEqual([0,40,0],rows[1]['add'])
                self.assertEqual([256,256,256],rows[1]['mul'])
                self.assertTrue(all(x['order']>max(c['order'] for c in plan['globalControllers']) for x in rows))
                self.assertFalse(any(d.get('presentation') or d.get('combat') for d in plan['definitions']))
                self.assertTrue(report['resourceDelivery']['decodedPages'])
                self.assertFalse(report['releaseAccepted'])
                self.assertEqual('required-at-roster-load',report['rootIdentityPairing'])
                self.assertEqual({'root':[],'object':[]},report['phaseCoverage']['finalLinked'])
                self.assertEqual(2,report['rootPaletteCoverage']['locallyGenerated'])
                self.assertFalse(report['rootPaletteCoverage']['finalLinked'])
    def test_excessive_palette_rows_cannot_claim_runnable_sidecar(self):
        with tempfile.TemporaryDirectory() as t:
            out=generate(Path(t)/'over-budget','over-budget');r=read(out,'import-report.json')
            self.assertTrue(r['gaps'],r)
            self.assertFalse((out/'source-object-plan.json').exists())
            self.assertFalse(read(out,'fighter.json')['moves'])
            self.assertTrue(any('controller budget' in g.get('reason','') for g in r['gaps']))
    def test_unsupported_operators_and_ownership_stay_blocked(self):
        for case in ('disabled','visible','global','redirect','sin','float','negative','mul','dynamic','duplicate','unknown-guard','wrong-scope','effect','blend','resource-gap','mugen11'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps'])
                self.assertFalse((out/'source-object-plan.json').exists())
                self.assertFalse(read(out,'fighter.json')['moves'])
                self.assertFalse(r.get('rootPaletteCoverage',{}).get('finalLinked',False))
                if case=='resource-gap':
                    self.assertFalse(r.get('rootPaletteCoverage',{}).get('intraArchiveDependencyClosed',False))
                if case=='blend':
                    self.assertTrue(any('normal-color AIR' in g.get('reason','') for g in r['gaps']))
if __name__=='__main__':unittest.main()
