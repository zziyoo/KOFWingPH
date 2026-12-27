import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_successor_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeOpeningSuccessorTests(unittest.TestCase):
    def test_literal_positive_successor_is_a_second_actual_owned_program(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case,initial,target in [('amber',1701,1733),('cobalt',1719,1747)]:
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json')
                self.assertFalse(r['gaps'],r['gaps'])
                plan=read(out,'source-object-plan.json')['nativeRoundEntry']
                self.assertEqual(initial,plan['openingNeutral']['state'])
                self.assertEqual(target,plan['openingSuccessor']['state'])
                self.assertEqual(case=='amber',plan['openingSuccessor']['inheritAnimation'])
                self.assertEqual([initial,target],r['nativeOpeningStateCoverage']['locallyGenerated'])
                self.assertFalse(r['nativeOpeningStateCoverage']['finalLinked']);self.assertFalse(r['releaseAccepted'])
    def test_unowned_or_unproved_positive_successors_do_not_link(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('unasserted','missing','cycle','extra-incoming','motion','ctrl'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps'],case);self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
