import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_branch_return_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeOpeningBranchReturnTests(unittest.TestCase):
    def test_real_owned_destinations_retain_distinct_terminal_predicates(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case,expected in [('amber',{1733:{'tick':3},1751:{'tick':0}}),
                ('cobalt',{1747:{'animationEnd':True},1767:{'tick':2}})]:
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                table=read(out,'source-object-plan.json')['nativeRoundEntry']['openingBranches']
                self.assertTrue(table['identity'])
                self.assertEqual(expected,{x['state']:{k:v for k,v in x.items() if k!='state'} for x in table['returns']})
                self.assertEqual(set(expected),{x['state'] for x in table['states']})
                self.assertFalse(r['nativeOpeningStateCoverage']['finalLinked']);self.assertFalse(r['releaseAccepted'])
    def test_partial_nonliteral_ctrl_one_or_nonterminal_rows_are_not_silently_removed(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('unasserted','missing','nonzero','ctrl-one','bad-predicate','extra-trigger','trailing'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps'],case);self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
