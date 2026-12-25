import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_anim_exit_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeOpeningAnimExitTests(unittest.TestCase):
    def test_actual_animation_time_zero_is_not_lowered_to_an_invented_fixed_tick(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('amber','cobalt','explicit'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                plan=read(out,'source-object-plan.json')['nativeRoundEntry']
                self.assertTrue(plan['openingExitOnAnimEnd']);self.assertNotIn('openingExitTick',plan)
                self.assertEqual('AnimTime=0',r['nativeOpeningStateCoverage']['authoredExitPredicate'])
                self.assertFalse(r['nativeOpeningStateCoverage']['finalLinked']);self.assertFalse(r['releaseAccepted'])
    def test_unproved_animation_end_predicates_remain_a_real_link_failure(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('nonzero','inequality','dynamic','other-guard'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertTrue(r['gaps'],case)
                self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
