import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_random_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeOpeningRandomTests(unittest.TestCase):
    def test_actual_initial_root_draws_are_ordered_not_compile_time_samples(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('amber','cobalt'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                entry=read(out,'source-object-plan.json')['nativeRoundEntry'];intro=entry['openingNeutral']
                self.assertTrue(intro['openingOwnRandom']);self.assertNotIn('openingOwnRandom',entry['openingSuccessor'])
                ops=intro['program']['controllers'];self.assertEqual(['velset','varset','varset','changeanim','changeanim','changeanim'],[c['kind'] for c in ops])
                for index,slot,ends in [(1,'var(17)',['0','2']),(2,'var(18)',['5','5'])]:
                    expr=ops[index]['values'][slot];self.assertEqual('randomrange',expr['kind'])
                    self.assertEqual(ends,[x['value'] for x in expr['args']])
                read17=ops[3]['condition']['args'][0]['args'][0]
                self.assertEqual('rootvar',read17['kind'])
                self.assertEqual(['17','0','2'],[n['value'] for n in read17['args']])
                self.assertFalse(r['releaseAccepted'])
    def test_unproved_opening_random_domains_remain_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('unasserted','dynamic-range','dynamic-slot','redirected','late-guard','ignored-pause'):
                out=generate(Path(tmp)/case,case)
                self.assertTrue(read(out,'import-report.json')['gaps'],case);self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
