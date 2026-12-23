import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_state_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeOpeningStateTests(unittest.TestCase):
    def test_owned_nonzero_opening_program_and_actual_state_zero_are_distinct(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case,n in (('amber',1701),('cobalt',1719),('explicit-standing',1719)):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                f=read(out,'fighter.json');p=read(out,'source-object-plan.json')['nativeRoundEntry']
                self.assertEqual(0,f['sourceNeutral']['state']);self.assertEqual(n,p['target'])
                self.assertEqual(case!='explicit-standing',f['sourceNeutral']['inheritAnimation']);self.assertEqual(n,p['openingNeutral']['state']);self.assertEqual(9901,p['openingNeutral']['initialAnimation'])
                self.assertTrue({9900,9901,9902}.issubset({a['animation'] for a in f['sourceNeutral']['animations']}))
                self.assertEqual([n],r['nativeOpeningStateCoverage']['locallyGenerated'])
                self.assertFalse(r['nativeOpeningStateCoverage']['finalLinked']);self.assertFalse(r['releaseAccepted'])
                self.assertEqual('afterimage-time-one-default-zero-draw',r['rootNeutralCoverage']['provedPresentationNoOp'][0]['kind'])
    def test_wrong_target_motion_ctrl_and_early_transfer_are_not_silent_neutral(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('wrong-target','motion','ctrl','early-transfer','missing','helper-alias'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertTrue(r['gaps'],case)
                self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
