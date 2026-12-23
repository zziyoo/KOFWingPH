import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_branches_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeOpeningBranchesTests(unittest.TestCase):
    def test_all_ordered_authored_alternatives_generate_independent_bodies(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case,initial,targets,tick in [('amber',1701,[1733,1751],0),('cobalt',1719,[1747,1767],1),('no-match',1701,[1733,1751],0)]:
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                entry=read(out,'source-object-plan.json')['nativeRoundEntry'];self.assertNotIn('openingExitTick',entry)
                branches=entry['openingBranches'];self.assertEqual(tick,branches['tick'])
                self.assertEqual(targets,[b['target'] for b in branches['rows']])
                self.assertEqual(targets,[p['state'] for p in branches['states']])
                self.assertEqual([initial,*targets],r['nativeOpeningStateCoverage']['locallyGenerated'])
                self.assertFalse(r['nativeOpeningStateCoverage']['finalLinked']);self.assertFalse(r['releaseAccepted'])
    def test_unclosed_or_non_stopping_branch_domains_do_not_link(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('unasserted','different-ticks','dynamic-target','trailing-control','ctrl-one','missing','extra-incoming'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps'],case);self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
