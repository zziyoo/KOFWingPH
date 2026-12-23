import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_opening_host_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())
class NativeOpeningHostSourceTests(unittest.TestCase):
    def test_original_state_zero_ctrl_zero_source_requires_real_opening_host(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('amber','cobalt'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertFalse(r['gaps'],r['gaps'])
                p=read(out,'source-object-plan.json');self.assertEqual(0,p['nativeRoundEntry']['target']);self.assertTrue(p['nativeRoundEntry']['openingHost'])
                self.assertEqual(0,read(out,'fighter.json')['sourceNeutral']['state']);self.assertFalse(r['releaseAccepted'])
                self.assertEqual('required-at-roster-load',r['rootIdentityPairing'])
                coverage=r['nativePositiveEntryCoverage'];self.assertTrue(coverage['requiresOpeningHost']);self.assertTrue(coverage['intraArchiveDependencyClosed']);self.assertFalse(coverage['finalLinked']);self.assertFalse(coverage['coreVerified'])
                self.assertEqual('afterimage-time-one-default-zero-draw',r['rootNeutralCoverage']['provedPresentationNoOp'][0]['kind'])
    def test_unproved_ctrl_zero_or_host_with_ctrl_one_and_nonzero_terminal_are_refused(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('marked-ctrl1','unmarked-ctrl0'):
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json');self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists())
            with self.assertRaises(ValueError):generate(Path(tmp)/'nonzero','nonzero')
            old=generate(Path(tmp)/'legacy','legacy-amber');r=read(old,'import-report.json');self.assertFalse(r['gaps'])
            self.assertNotIn('openingHost',read(old,'source-object-plan.json')['nativeRoundEntry'])
if __name__=='__main__':unittest.main()
