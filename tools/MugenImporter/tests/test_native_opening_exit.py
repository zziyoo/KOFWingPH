import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_exit_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeOpeningExitTests(unittest.TestCase):
    def test_actual_final_time_transfer_is_a_separate_ordered_own_source_instruction(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case,t in [('amber',2),('cobalt',0),('late',20),('explicit',2)]:
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                plan=read(out,'source-object-plan.json')['nativeRoundEntry']
                self.assertEqual(t,plan['openingExitTick'])
                self.assertTrue(plan['openingHost']);self.assertEqual(0,read(out,'fighter.json')['sourceNeutral']['state'])
                self.assertEqual(['velset','changeanim'],[row['kind'] for row in plan['openingNeutral']['program']['controllers']])
                self.assertEqual(t,r['nativeOpeningStateCoverage']['authoredExitTick'])
                self.assertFalse(r['nativeOpeningStateCoverage']['finalLinked']);self.assertFalse(r['releaseAccepted'])
    def test_unproved_or_missing_early_transfer_remains_a_link_failure(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ['no-exit','ctrl-one','dynamic-time','dynamic-target','not-last']:
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertTrue(r['gaps'],case)
                self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
