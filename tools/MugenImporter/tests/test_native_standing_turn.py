import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_standing_turn_acceptance import generate

def read(out,name):return json.loads((out/name).read_text())

class NativeStandingTurnSourceTests(unittest.TestCase):
    def test_exact_root_turn_is_lowered_with_its_actual_slot_and_explicit_host(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('amber','cobalt','single-only','turns-only','same-trigger'):
                out=generate(Path(tmp)/case,case)
                report=read(out,'import-report.json');self.assertFalse(report['gaps'],report['gaps'])
                turn=read(out,'fighter.json')['sourceNeutral']['nativeStandingTurn']
                self.assertEqual({'slot':31,'equals':1,'teamModes':['single'] if case=='single-only' else ['turns'] if case=='turns-only' else ['single','turns'],'requiresCtrlFalse':True},turn)
                self.assertTrue(read(out,'source-object-plan.json')['nativeRoundEntry']['openingHost'])
                self.assertFalse(report['releaseAccepted'])
    def test_unproved_control_mode_slot_order_or_redirect_does_not_lower(self):
        with tempfile.TemporaryDirectory() as tmp:
            for case in ('unmarked','ctrl-one','missing-mode','wrong-mode','redirect','late-row','unknown-slot','physics-n'):
                out=generate(Path(tmp)/case,case)
                report=read(out,'import-report.json');self.assertTrue(report['gaps'],case)
                self.assertFalse((out/'source-object-plan.json').exists(),case)
if __name__=='__main__':unittest.main()
