import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from native_neutral_afterimage_acceptance import generate

def read(p,f):return json.loads((p/f).read_text())
class NativeNeutralAfterImageTests(unittest.TestCase):
    def test_actual_source_time_one_default_is_proved_reached_nonvisible_not_unreachable(self):
        with tempfile.TemporaryDirectory() as tmp:
            control=generate(Path(tmp)/'control','control');actual=generate(Path(tmp)/'actual','valid')
            report=read(actual,'import-report.json');self.assertFalse(report['gaps'],report['gaps'])
            c=read(control,'fighter.json');a=read(actual,'fighter.json');self.assertEqual(c['sourceNeutral'],a['sourceNeutral'])
            self.assertEqual(c,a);self.assertEqual(read(control,'visual/binding.json'),read(actual,'visual/binding.json'))
            self.assertEqual(read(control,'source-object-plan.json'),read(actual,'source-object-plan.json'))
            proof=report['rootNeutralCoverage']['provedPresentationNoOp'];self.assertEqual(1,len(proof));self.assertEqual('afterimage-time-one-default-zero-draw',proof[0]['kind'])
            self.assertEqual('5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0',proof[0]['reference'])
            self.assertEqual('fixed-default-reference-no-other-trail-source',proof[0]['commonHost']);self.assertFalse(proof[0]['customCommonHostVerified'])
            self.assertFalse(any(x['line']==proof[0]['line'] for x in report['rootNeutralCoverage']['unreachableControllers']))
            self.assertFalse(report['releaseAccepted'])
    def test_raw_alternate_definition_history_cannot_borrow_selected_single_site_certificate(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/'shadow','shadowed-history');r=read(out,'import-report.json')
            self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists())
            self.assertTrue(any('raw executable' in g.get('reason','') for g in r['gaps']),r['gaps'])
    def test_late_resource_failure_cannot_leave_a_complete_corpus_certificate(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/'bad-resource','resource-gap');r=read(out,'import-report.json')
            self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists())
            self.assertFalse(r['rootNeutralCoverage'].get('provedPresentationNoOp',[]),r['rootNeutralCoverage'])
    def test_explicit_modifiers_prior_or_other_history_and_retime_remain_blocked(self):
        for case in ('duration2','timegap','framegap','redirect','pause','late','implicit-time','duplicate','another-root','retime','prior-trail','object-trail'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/case,case);r=read(out,'import-report.json')
                self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists());self.assertFalse(read(out,'fighter.json')['moves'])
                self.assertFalse(r.get('rootNeutralCoverage',{}).get('provedPresentationNoOp',[]),r)
if __name__=='__main__':unittest.main()
