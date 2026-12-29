import tempfile,sys,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from winner_clock_writes_acceptance import build
from root_palette_bootstrap_acceptance import generate
class WinnerClock(unittest.TestCase):
    def test_real_source_returns_and_timed_root_writes_have_complete_distinct_proofs(self):
        with tempfile.TemporaryDirectory() as tmp:
            b=Path(tmp)/'base';generate(b,'input-preintro-config-global-bars-retained-count-screen-wide')
            for name in ('control','active','renumbered','multi','postsite','cross-seat','long','short-effect','misplaced','missing-return','extra-return','shadow','wrong-clock','wrong-test','wrong-slot','wrong-range','unbound','unsupported-clock'):
                with self.subTest(name=name):
                    d,r=build(Path(tmp)/name,name,b)
                    if name in ('control','active','renumbered','multi','postsite','cross-seat','long','short-effect'):
                        self.assertEqual([],r['gaps']);self.assertTrue(r['winnerOutroLifecycle']['finalLinked'])
                        roots=r['sourceObjectPlan']['winnerRootBranches']
                        rows=[(p['sourceState'],w) for p in roots for w in p.get('timeWinIntegerWrites',[])]
                        n=753 if name=='renumbered' else 17 if name=='cross-seat' else 740;slot=26 if name=='renumbered' else 25
                        expected=[] if name=='control' else [(n,dict(slot=slot,first=100 if name=='long' else 2,last=189 if name=='long' else 4,value=1,controller=1 if name=='postsite' else 0))]
                        if name=='multi':expected.append((n,dict(slot=slot,first=6,last=7,value=1,controller=1)))
                        self.assertEqual(expected,rows)
                    else:self.assertTrue(r['gaps']);self.assertFalse((d/'source-object-plan.json').exists())
