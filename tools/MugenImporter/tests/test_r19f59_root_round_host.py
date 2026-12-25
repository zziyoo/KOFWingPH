import json,sys,tempfile,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3];sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_round_host_acceptance import generate

class RootRoundHostTests(unittest.TestCase):
    def test_def_cns_owns_distinct_float_bounds(self):
        for case,raw,bounded in [('persistent',19,19),('default',2147483647,40),('zero',0,0),('empty',0,0),('max',2147483647,40)]:
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/'p',case);r=json.loads((out/'import-report.json').read_text())
                self.assertFalse(r['gaps']);p=json.loads((out/'source-object-plan.json').read_text())['rootNativeIntegers']
                self.assertEqual((31,bounded,[18,19]),(p['persistFrom'],p['floatPersistFrom'],p['floatSlots']))
                self.assertEqual(raw,r['rootNativeIntegerCoverage']['sourceFloatPersistIndex'])
    def test_ambiguous_or_unsupported_does_not_certify_scope(self):
        for case in ('unused','duplicate','invalid','negative','alias'):
            with self.subTest(case=case),tempfile.TemporaryDirectory() as t:
                out=generate(Path(t)/'p',case);r=json.loads((out/'import-report.json').read_text())
                self.assertTrue(r['gaps']);self.assertFalse((out/'source-object-plan.json').exists())

    def test_native_entry_inventory_does_not_promote_an_unsupported_body(self):
        from mugen_importer.source_ir import build_ir
        from mugen_importer.native_round_host import round_host_audit
        src='[Data]\nintpersistindex=9\nfloatpersistindex=30\n[Statedef 5900]\ntype=S\n[State 5900,x]\ntype=LifeSet\ntrigger1=Time=0\nvalue=100\n[State 5900,finish]\ntype=ChangeState\ntrigger1=1\nvalue=190\n'
        ir=build_ir({'own.cns':src},'');ir['sourceInfo']={'mugenversion':'1.0','localcoord':'320,240','characterCnsMember':'own.cns'}
        got=round_host_audit(ir)
        self.assertEqual([9,30],[x['thresholdExclusive'] for x in got['persistence'].values()])
        self.assertEqual(['lifeset','changestate'],[x['type'] for x in got['heads'][0]['controllers']])
        self.assertEqual([190],got['heads'][0]['controllers'][-1]['staticTargets'])
        self.assertFalse(got['releaseEligible'] or got['bodyExecuted'])
