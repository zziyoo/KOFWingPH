import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_branch_identity_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
def walk(expr):
    yield expr
    for a in expr.get('args',[]):yield from walk(a)
class NativeOpeningBranchIdentityTests(unittest.TestCase):
    def test_actual_distinct_p2_and_enemy_identity_selectors_are_kept_in_ordered_branches(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case,selector,literal in [('amber','p2.name','cObAlT pRiSm'),('cobalt','enemy.authorname','bLuE wOrKsHoP'),('mismatch','p2.name','Another Original Peer')]:
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                table=read(out,'source-object-plan.json')['nativeRoundEntry']['openingBranches'];self.assertTrue(table['identity'])
                first=[n for n in walk(table['rows'][0]['condition']) if n['kind']=='identityeq']
                second=[n for n in walk(table['rows'][1]['condition']) if n['kind']=='identityeq']
                self.assertEqual([(selector,literal)],[(n['value'],n['args'][0]['value']) for n in first])
                self.assertEqual(['enemy.name'],[n['value'] for n in second])
                self.assertTrue(any(n['kind']=='unary' and n['value']=='!' and n['args'][0]['kind']=='identityeq' for n in walk(table['rows'][1]['condition'])))
                self.assertFalse(r['nativeOpeningStateCoverage']['finalLinked']);self.assertFalse(r['releaseAccepted'])
    def test_unproved_actor_selector_literal_and_provider_remain_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('unasserted','missing-provider','other-index','enemynear','unquoted','wrong-selector'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps'],case);self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
